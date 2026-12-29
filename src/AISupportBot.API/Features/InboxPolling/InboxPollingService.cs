using AISupportBot.Application.Common.Interfaces;
using Google.Apis.Gmail.v1.Data;

namespace AISupportBot.API.Features.InboxPolling;

public sealed class InboxPollingService(
    IServiceScopeFactory scopeFactory,
    IInboxMessageRepository inboxMessageRepository,
    ISettingsHandler settingsHandler,
    ILogger<InboxPollingService> logger) : BackgroundService
{
    private const string ProcessedLabelKey = "InboxPolling:ProcessedLabel";
    private const string PollIntervalSecondsKey = "InboxPolling:PollIntervalSeconds";
    private const string MaxResultsKey = "InboxPolling:MaxResults";
    private const string SpamLabelIdKey = "InboxPolling:SpamLabelId";
    private const string UnprocessedQueryTemplateKey = "InboxPolling:UnprocessedQueryTemplate";
    private const string NoReplyTokensKey = "InboxPolling:NoReplyTokens";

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
            var spamLabelId = await settingsHandler.GetAsync<string>(SpamLabelIdKey, ct);
            var queryTemplate = await settingsHandler.GetAsync<string>(UnprocessedQueryTemplateKey, ct);
            var noReplyTokens = await settingsHandler.GetAsync<List<string>>(NoReplyTokensKey, ct);

            var query = string.Format(queryTemplate, processedLabel);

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

            var processedCount = 0;
            foreach (var messageId in messageIds)
            {
                if (await HandleMessageAsync(gmailClient, messageId, processedLabel, spamLabelId, noReplyTokens, ct))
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
        string processedLabel,
        string spamLabelId,
        IReadOnlyList<string> noReplyTokens,
        CancellationToken ct)
    {
        try
        {
            var message = await gmailClient.GetMessageAsync(messageId, ct);

            if (message.LabelIds?.Contains(spamLabelId, StringComparer.OrdinalIgnoreCase) == true)
            {
                logger.LogInformation("Skipping spam message {MessageId}.", messageId);
                return false;
            }

            var headers = message.Payload?.Headers;
            var from = GetHeader(headers, "From") ?? "unknown";
            var replyTo = GetHeader(headers, "Reply-To");
            var subject = GetHeader(headers, "Subject") ?? "(no subject)";
            var canReply = !IsNoReplySender(replyTo ?? from, noReplyTokens);

            var receivedAtUtc = message.InternalDate.HasValue
                ? DateTimeOffset.FromUnixTimeMilliseconds(message.InternalDate.Value)
                : DateTimeOffset.UtcNow;

            var document = new InboxMessageDocument(
                Id: message.Id,
                ThreadId: message.ThreadId ?? message.Id,
                From: from,
                ReplyTo: replyTo,
                Subject: subject,
                Snippet: message.Snippet ?? string.Empty,
                CanReply: canReply,
                ReceivedAtUtc: receivedAtUtc,
                SavedAtUtc: DateTimeOffset.UtcNow);

            await inboxMessageRepository.UpsertAsync(document, ct);
            await gmailClient.AddLabelAsync(messageId, processedLabel, ct);

            logger.LogInformation(
                "Saved message {MessageId} from {From} (CanReply: {CanReply}) and labeled as '{Label}'.",
                messageId,
                from,
                canReply,
                processedLabel);

            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to handle message {MessageId}. It will be retried on the next poll.", messageId);
            return false;
        }
    }

    private static string? GetHeader(IList<MessagePartHeader>? headers, string name)
        => headers?.FirstOrDefault(h => string.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase))?.Value;

    public static bool IsNoReplySender(string sender, IReadOnlyList<string> noReplyTokens)
        => noReplyTokens.Any(token => sender.Contains(token, StringComparison.OrdinalIgnoreCase));
}
