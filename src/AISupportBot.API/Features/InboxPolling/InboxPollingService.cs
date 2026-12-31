using AISupportBot.API.AI;
using AISupportBot.API.AI.Schema;
using AISupportBot.Application.Common.Guards;
using AISupportBot.Application.Common.Interfaces;
using AISupportBot.Infrastructure.Mongo.Documents;
using AISupportBot.Infrastructure.Mongo.Repositories;

namespace AISupportBot.API.Features.InboxPolling;

public sealed class InboxPollingService(
    IServiceScopeFactory scopeFactory,
    IEventRepository eventRepository,
    ITicketRepository ticketRepository,
    IMessageRepository messageRepository,
    ISettingsHandler settingsHandler,
    ISupportDecider supportDecider,
    ILogger<InboxPollingService> logger) : BackgroundService
{
    private const string ProcessedLabelKey = "InboxPolling:ProcessedLabel";
    private const string PollIntervalSecondsKey = "InboxPolling:PollIntervalSeconds";
    private const string MaxResultsKey = "InboxPolling:MaxResults";
    private const string MaxAgeDaysKey = "InboxPolling:MaxAgeDays";
    private const string SpamLabelIdKey = "InboxPolling:SpamLabelId";
    private const string UnprocessedQueryTemplateKey = "InboxPolling:UnprocessedQueryTemplate";
    private const string NoReplyTokensKey = "InboxPolling:NoReplyTokens";
    private const string EscalatedLabel = "Escalated";
    private const int MaxAttempts = 3;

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
        var attempts = 0;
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

            var currentEvent = await eventRepository.BeginProcessingAsync(messageId, ct);
            attempts = currentEvent.Attempts;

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
            var from = GmailMessageHelper.GetHeader(headers, "From") ?? "unknown";
            var replyTo = GmailMessageHelper.GetHeader(headers, "Reply-To");
            var subject = GmailMessageHelper.GetHeader(headers, "Subject") ?? "(no subject)";
            var rfcMessageId = GmailMessageHelper.GetHeader(headers, "Message-ID");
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
            var body = GmailMessageHelper.GetBody(message);
            var hasAttachments = GmailMessageHelper.HasAttachments(message);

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
                    Body = body,
                    CreatedAt = receivedAtUtc
                },
                ct);

            var thread = await gmailClient.GetThreadAsync(threadId, ct);
            if (await GmailMessageHelper.IsThreadEscalatedAsync(gmailClient, thread, EscalatedLabel, ct))
            {
                // A colleague owns this thread until they remove the Escalated label.
                await eventRepository.MarkStatusAsync(messageId, EventStatus.Skipped, error: "thread is escalated", ct);
                await gmailClient.AddLabelAsync(messageId, processedLabel, ct);
                logger.LogInformation("Skipping message {MessageId}: thread {ThreadId} is escalated.", messageId, threadId);
                return false;
            }

            var formattedThread = GmailMessageHelper.FormatThread(thread, ownAddress);
            var decision = await supportDecider.DecideAsync(formattedThread, hasAttachments, ct);

            var replySubject = subject.StartsWith("Re:", StringComparison.OrdinalIgnoreCase)
                ? subject
                : $"Re: {subject}";

            var sentMessage = await gmailClient.SendReplyAsync(
                threadId: threadId,
                to: replyTo ?? from,
                subject: replySubject,
                body: decision.Reply,
                inReplyToMessageId: rfcMessageId,
                ct: ct);

            await messageRepository.UpsertAsync(
                new MessageDocument
                {
                    TicketId = ticket.Id!,
                    GmailMessageId = sentMessage.Id,
                    Direction = MessageDirection.Out,
                    FromAddress = ownAddress,
                    Body = decision.Reply,
                    CreatedAt = DateTimeOffset.UtcNow
                },
                ct);

            if (decision.Action == AgentAction.Escalate)
            {
                await gmailClient.AddLabelAsync(messageId, EscalatedLabel, ct);
                await ticketRepository.UpdateStatusAsync(ticket.Id!, TicketStatus.Escalated, decision.ProposedAction, ct);
            }
            else
            {
                await ticketRepository.UpdateStatusAsync(ticket.Id!, TicketStatus.Answered, ct: ct);
            }

            await eventRepository.MarkStatusAsync(messageId, EventStatus.Processed, error: null, ct);
            await gmailClient.AddLabelAsync(messageId, processedLabel, ct);

            logger.LogInformation(
                "Processed message {MessageId} into ticket {TicketId} (Action: {Action}, Section: {Section}, Reason: {Reason}).",
                messageId,
                ticket.Id,
                decision.Action,
                decision.Section,
                decision.Reason);

            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await TryMarkEventFailedAsync(messageId, ex.Message, ct);

            if (attempts >= MaxAttempts)
            {
                await TryAddLabelAsync(gmailClient, messageId, processedLabel, ct);
                logger.LogError(
                    ex,
                    "Failed to handle message {MessageId} after {Attempts} attempts. Labeled as '{Label}' to stop retrying.",
                    messageId,
                    attempts,
                    processedLabel);
            }
            else
            {
                logger.LogError(
                    ex,
                    "Failed to handle message {MessageId} (attempt {Attempts}/{MaxAttempts}). It will be retried on the next poll.",
                    messageId,
                    attempts,
                    MaxAttempts);
            }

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

    private async Task TryAddLabelAsync(IGmailClient gmailClient, string messageId, string label, CancellationToken ct)
    {
        try
        {
            await gmailClient.AddLabelAsync(messageId, label, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to add label '{Label}' to message {MessageId}.", label, messageId);
        }
    }

    public static bool IsNoReplySender(string sender, IReadOnlyList<string> noReplyTokens)
        => noReplyTokens.Any(token => sender.Contains(token, StringComparison.OrdinalIgnoreCase));
}
