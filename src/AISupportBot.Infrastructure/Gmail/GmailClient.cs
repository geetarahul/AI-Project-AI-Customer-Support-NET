using AISupportBot.Application.Common.Interfaces;
using Google.Apis.Gmail.v1;
using Google.Apis.Gmail.v1.Data;
using System.Text;

namespace AISupportBot.Infrastructure.Gmail;

public sealed class GmailClient(GmailService gmailService) : IGmailClient
{
    private const string UserId = "me";
    public async Task AddLabelAsync(string messageId, string labelName, CancellationToken ct = default)
    {
        var labelId = await GetOrCreateLabelIdAsync(labelName, ct);

        var modifyRequest = new ModifyMessageRequest
        {
            AddLabelIds = [labelId]
        };

        await gmailService.Users.Messages.Modify(modifyRequest, UserId, messageId).ExecuteAsync(ct);
    }

    public async Task<IReadOnlyList<Label>> GetLabelsAsync(CancellationToken ct = default)
    {
        var response = await gmailService.Users.Labels.List(UserId).ExecuteAsync(ct);
        return response.Labels?.ToList() ?? [];
    }

    public async Task<string> GetOwnEmailAddressAsync(CancellationToken ct = default)
    {
        var profile = await gmailService.Users.GetProfile(UserId).ExecuteAsync(ct);
        return profile.EmailAddress ?? string.Empty;
    }

    public async Task<Message> GetMessageAsync(string messageId, CancellationToken ct = default)
    {
        return await gmailService.Users.Messages.Get(UserId, messageId).ExecuteAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetNewMessageIdsAsync(string query = "is:unread", int maxResults = 20, CancellationToken ct = default)
    {
        var request = gmailService.Users.Messages.List(UserId);
        request.Q = query;
        request.MaxResults = maxResults;

        var response = await request.ExecuteAsync(ct);
        return response.Messages?.Select(m => m.Id).ToList() ?? [];
    }

    public Task<Google.Apis.Gmail.v1.Data.Thread> GetThreadAsync(string threadId, CancellationToken ct = default)
        => gmailService.Users.Threads.Get(UserId, threadId).ExecuteAsync(ct);

    public async Task<bool> IsEscalatedAsync(string messageId, string escalatedLabelName = "Escalated", CancellationToken ct = default)
    {
        var labels = await GetLabelsAsync(ct);
        var escalatedLabel = labels.FirstOrDefault(l =>
            string.Equals(l.Name, escalatedLabelName, StringComparison.OrdinalIgnoreCase));

        if (escalatedLabel is null)
        {
            return false;
        }

        var message = await GetMessageAsync(messageId, ct);
        return message.LabelIds?.Contains(escalatedLabel.Id) == true;
    }

    public async Task<Message> SendReplyAsync(string threadId, string to, string subject, string body, string? inReplyToMessageId = null, CancellationToken ct = default)
    {
        var sb = new StringBuilder();
        sb.Append($"To: {to}\r\n");
        sb.Append($"Subject: {subject}\r\n");
        sb.Append("Auto-Submitted: auto-replied\r\n");
        sb.Append("Content-Type: text/plain; charset=utf-8\r\n");

        if (!string.IsNullOrWhiteSpace(inReplyToMessageId))
        {
            sb.Append($"In-Reply-To: {inReplyToMessageId}\r\n");
            sb.Append($"References: {inReplyToMessageId}\r\n");
        }

        sb.Append("\r\n");
        sb.Append(body);

        var raw = Base64UrlEncode(sb.ToString());
        var message = new Message
        {
            Raw = raw,
            ThreadId = threadId
        };

        return await gmailService.Users.Messages.Send(message, UserId).ExecuteAsync(ct);
    }

    private async Task<string> GetOrCreateLabelIdAsync(string labelName, CancellationToken ct)
    {
        var labels = await GetLabelsAsync(ct);
        var existing = labels.FirstOrDefault(l =>
            string.Equals(l.Name, labelName, StringComparison.OrdinalIgnoreCase));

        if (existing is not null)
        {
            return existing.Id;
        }

        var created = await gmailService.Users.Labels.Create(new Label
        {
            Name = labelName,
            LabelListVisibility = "labelShow",
            MessageListVisibility = "show"
        }, UserId).ExecuteAsync(ct);

        return created.Id;
    }

    private static string Base64UrlEncode(string input)
    {
        var bytes = Encoding.UTF8.GetBytes(input);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }
}
