using AISupportBot.Application.Common.Guards;
using AISupportBot.Application.Common.Interfaces;
using AISupportBot.Infrastructure.Mongo.Documents;
using AISupportBot.Infrastructure.Mongo.Repositories;
using Google.Apis.Gmail.v1.Data;

namespace AISupportBot.API.Features.InboxPolling;

public sealed class InboxPollingService(
    IServiceScopeFactory scopeFactory,
    IEventRepository eventRepository,
    ITicketRepository ticketRepository,
    IMessageRepository messageRepository,
    ISettingsHandler settingsHandler,
    ILogger<InboxPollingService> logger) : BackgroundService
{
    private const string ProcessedLabelKey = "InboxPolling:ProcessedLabel";
    private const string PollIntervalSecondsKey = "InboxPolling:PollIntervalSeconds";
    private const string MaxResultsKey = "InboxPolling:MaxResults";
    private const string MaxAgeDaysKey = "InboxPolling:MaxAgeDays";
    private const string SpamLabelIdKey = "InboxPolling:SpamLabelId";
    private const string UnprocessedQueryTemplateKey = "InboxPolling:UnprocessedQueryTemplate";
    private const string NoReplyTokensKey = "InboxPolling:NoReplyTokens";
    private const string AcknowledgementBody =
        "Thank you for contacting support. We have received your message and will get back to you shortly.";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var pollIntervalSeconds = await settingsHandler.GetAsync<int>(PollIntervalSecondsKey, stoppingToken);
        var pollInterval = TimeSpan.FromSeconds(pollIntervalSeconds);

        logger.LogInformation(
            "Inbox polling started (interval: {IntervalSeconds}s).",
            pollInterval.TotalSeconds);

        await PollInboxAsync(stoppingToken);

        using var timer = new PeriodicTimer(pollInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await PollInboxAsync(stoppingToken);
        }
    }

    public async Task<int> PollInboxAsync(CancellationToken ct)
    {
        try
        {
            var processedLabel = await settingsHandler.GetAsync<string>(ProcessedLabelKey, ct);
            var maxResults = await settingsHandler.GetAsync<int>(MaxResultsKey, ct);
            var maxAgeDays = await settingsHandler.GetAsync<int>(MaxAgeDaysKey, ct);
            var spamLabelId = await settingsHandler.GetAsync<string>(SpamLabelIdKey, ct);
            var queryTemplate = await settingsHandler.GetAsync<string>(UnprocessedQueryTemplateKey, ct);
            var noReplyTokens = await settingsHandler.GetAsync<List<string>>(NoReplyTokensKey, ct);

            var query = string.Format(queryTemplate, processedLabel);
            if (maxAgeDays >= 0)
            {
                var afterDate = DateTimeOffset.UtcNow.Date.AddDays(-maxAgeDays).ToString("yyyy/MM/dd");
                query = $"{query} after:{afterDate}";
            }

            await using var scope = scopeFactory.CreateAsyncScope();
            var gmailClient = scope.ServiceProvider.GetRequiredService<IGmailClient>();

            var messageIds = await gmailClient.GetNewMessageIdsAsync(
                query: query,
                maxResults: maxResults,
                ct: ct);

            if (messageIds.Count == 0)
            {
                return 0;
            }

            logger.LogInformation("Found {Count} new message(s) to process.", messageIds.Count);

            var ownAddress = await gmailClient.GetOwnEmailAddressAsync(ct);

            var processedCount = 0;
            foreach (var messageId in messageIds)
            {
                if (await HandleMessageAsync(gmailClient, messageId, ownAddress, processedLabel, spamLabelId, noReplyTokens, ct))
                {
                    processedCount++;
                }
            }

            return processedCount;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return 0;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error while polling Gmail inbox.");
            return 0;
        }
    }

    private async Task<bool> HandleMessageAsync(
        IGmailClient gmailClient,
        string messageId,
        string ownAddress,
        string processedLabel,
        string spamLabelId,
        IReadOnlyList<string> noReplyTokens,
        CancellationToken ct)
    {
        try
        {
            var existingEvent = await eventRepository.GetByGmailMessageIdAsync(messageId, ct);

            if (existingEvent is { Status: EventStatus.Processed or EventStatus.Skipped })
            {
                logger.LogInformation(
                    "Skipping already handled message {MessageId} (Status: {Status}).",
                    messageId,
                    existingEvent.Status);
                return false;
            }

            await eventRepository.BeginProcessingAsync(messageId, ct);

            var message = await gmailClient.GetMessageAsync(messageId, ct);

            if (message.LabelIds?.Contains(spamLabelId, StringComparer.OrdinalIgnoreCase) == true)
            {
                await eventRepository.MarkStatusAsync(messageId, EventStatus.Skipped, error: "spam", ct);
                await gmailClient.AddLabelAsync(messageId, processedLabel, ct);
                logger.LogInformation("Skipping spam message {MessageId}.", messageId);
                return false;
            }

            var skipReason = ReplyGuard.GetSkipReason(message, ownAddress);
            if (skipReason is not null)
            {
                await eventRepository.MarkStatusAsync(messageId, EventStatus.Skipped, error: skipReason, ct);
                await gmailClient.AddLabelAsync(messageId, processedLabel, ct);
                logger.LogInformation("Skipping message {MessageId}: {Reason}.", messageId, skipReason);
                return false;
            }

            var headers = message.Payload?.Headers;
            var from = GetHeader(headers, "From") ?? "unknown";
            var replyTo = GetHeader(headers, "Reply-To");
            var subject = GetHeader(headers, "Subject") ?? "(no subject)";
            var rfcMessageId = GetHeader(headers, "Message-ID");
            var canReply = !IsNoReplySender(replyTo ?? from, noReplyTokens);

            if (!canReply)
            {
                await eventRepository.MarkStatusAsync(messageId, EventStatus.Skipped, error: "no-reply sender", ct);
                await gmailClient.AddLabelAsync(messageId, processedLabel, ct);
                logger.LogInformation("Skipping no-reply message {MessageId} from {From}.", messageId, from);
                return false;
            }

            var receivedAtUtc = message.InternalDate.HasValue
                ? DateTimeOffset.FromUnixTimeMilliseconds(message.InternalDate.Value)
                : DateTimeOffset.UtcNow;

            var threadId = message.ThreadId ?? message.Id;

            var ticket = await ticketRepository.UpsertByThreadAsync(
                gmailThreadId: threadId,
                customerEmail: from,
                subject: subject,
                createdAt: receivedAtUtc,
                ct: ct);

            await messageRepository.UpsertAsync(
                new MessageDocument
                {
                    TicketId = ticket.Id!,
                    GmailMessageId = message.Id,
                    Direction = MessageDirection.In,
                    FromAddress = from,
                    Body = message.Snippet ?? string.Empty,
                    CreatedAt = receivedAtUtc
                },
                ct);

            var replySubject = subject.StartsWith("Re:", StringComparison.OrdinalIgnoreCase)
                ? subject
                : $"Re: {subject}";

            var sentMessage = await gmailClient.SendReplyAsync(
                threadId: threadId,
                to: replyTo ?? from,
                subject: replySubject,
                body: AcknowledgementBody,
                inReplyToMessageId: rfcMessageId,
                ct: ct);

            await messageRepository.UpsertAsync(
                new MessageDocument
                {
                    TicketId = ticket.Id!,
                    GmailMessageId = sentMessage.Id,
                    Direction = MessageDirection.Out,
                    FromAddress = ownAddress,
                    Body = AcknowledgementBody,
                    CreatedAt = DateTimeOffset.UtcNow
                },
                ct);

            await eventRepository.MarkStatusAsync(messageId, EventStatus.Processed, error: null, ct);
            await gmailClient.AddLabelAsync(messageId, processedLabel, ct);

            logger.LogInformation(
                "Processed message {MessageId} into ticket {TicketId} from {From} and labeled as '{Label}'.",
                messageId,
                ticket.Id,
                from,
                processedLabel);

            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await TryMarkEventFailedAsync(messageId, ex.Message, ct);
            logger.LogError(ex, "Failed to handle message {MessageId}. It will be retried on the next poll.", messageId);
            return false;
        }
    }

    private async Task TryMarkEventFailedAsync(string messageId, string error, CancellationToken ct)
    {
        try
        {
            await eventRepository.MarkStatusAsync(messageId, EventStatus.Failed, error, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to record error status for event {MessageId}.", messageId);
        }
    }

    private static string? GetHeader(IList<MessagePartHeader>? headers, string name)
        => headers?.FirstOrDefault(h => string.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase))?.Value;

    public static bool IsNoReplySender(string sender, IReadOnlyList<string> noReplyTokens)
        => noReplyTokens.Any(token => sender.Contains(token, StringComparison.OrdinalIgnoreCase));
}
