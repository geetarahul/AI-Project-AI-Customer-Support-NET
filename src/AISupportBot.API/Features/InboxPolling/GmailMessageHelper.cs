using System.Text;
using AISupportBot.Application.Common.Interfaces;
using Google.Apis.Gmail.v1.Data;

namespace AISupportBot.API.Features.InboxPolling;

public static class GmailMessageHelper
{
    public static string? GetHeader(IList<MessagePartHeader>? headers, string name)
        => headers?.FirstOrDefault(h => string.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase))?.Value;

    public static string GetBody(Message message)
    {
        if (message.Payload is null)
        {
            return message.Snippet ?? string.Empty;
        }

        var plainText = FindPlainTextBody(message.Payload);
        if (!string.IsNullOrWhiteSpace(plainText))
        {
            return plainText.Trim();
        }

        return message.Snippet ?? string.Empty;
    }

    public static bool HasAttachments(Message message)
        => message.Payload is not null && PartHasAttachments(message.Payload);

    public static string FormatThread(Google.Apis.Gmail.v1.Data.Thread thread, string ownAddress)
    {
        if (thread.Messages is null || thread.Messages.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        foreach (var msg in thread.Messages)
        {
            var from = GetHeader(msg.Payload?.Headers, "From") ?? "unknown";
            var subject = GetHeader(msg.Payload?.Headers, "Subject") ?? "(no subject)";
            var isOwn = !string.IsNullOrWhiteSpace(ownAddress)
                        && from.Contains(ownAddress, StringComparison.OrdinalIgnoreCase);

            var role = isOwn ? "Support" : "Customer";
            var body = GetBody(msg);

            if (sb.Length > 0)
            {
                sb.AppendLine();
                sb.AppendLine("---");
            }

            sb.AppendLine($"From: {role} ({from})");
            sb.AppendLine($"Subject: {subject}");
            sb.AppendLine();
            sb.AppendLine(body);
        }

        return sb.ToString().Trim();
    }

    public static async Task<bool> IsThreadEscalatedAsync(
        IGmailClient gmailClient,
        Google.Apis.Gmail.v1.Data.Thread thread,
        string escalatedLabelName,
        CancellationToken ct = default)
    {
        if (thread.Messages is null || thread.Messages.Count == 0)
        {
            return false;
        }

        var labels = await gmailClient.GetLabelsAsync(ct);
        var escalatedLabel = labels.FirstOrDefault(l =>
            string.Equals(l.Name, escalatedLabelName, StringComparison.OrdinalIgnoreCase));

        if (escalatedLabel is null)
        {
            return false;
        }

        return thread.Messages.Any(m => m.LabelIds?.Contains(escalatedLabel.Id) == true);
    }

    private static string? FindPlainTextBody(MessagePart part)
    {
        if (string.Equals(part.MimeType, "text/plain", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(part.Body?.Data))
        {
            return Base64UrlDecode(part.Body.Data);
        }

        if (part.Parts is null)
        {
            return null;
        }

        foreach (var child in part.Parts)
        {
            var result = FindPlainTextBody(child);
            if (!string.IsNullOrWhiteSpace(result))
            {
                return result;
            }
        }

        return null;
    }

    private static bool PartHasAttachments(MessagePart part)
    {
        if (!string.IsNullOrWhiteSpace(part.Filename) || !string.IsNullOrWhiteSpace(part.Body?.AttachmentId))
        {
            return true;
        }

        return part.Parts?.Any(PartHasAttachments) == true;
    }

    private static string Base64UrlDecode(string input)
    {
        var base64 = input.Replace('-', '+').Replace('_', '/');
        switch (base64.Length % 4)
        {
            case 2:
                base64 += "==";
                break;
            case 3:
                base64 += "=";
                break;
        }

        var bytes = Convert.FromBase64String(base64);
        return Encoding.UTF8.GetString(bytes);
    }
}
