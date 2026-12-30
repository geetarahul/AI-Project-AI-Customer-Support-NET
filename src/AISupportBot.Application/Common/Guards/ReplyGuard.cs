using Google.Apis.Gmail.v1.Data;
using MimeKit;
using System.Collections.Frozen;

namespace AISupportBot.Application.Common.Guards;

public static class ReplyGuard
{
    private static readonly FrozenSet<string> BulkPrecedenceValues = new[] { "bulk", "list", "junk" }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static string? GetSkipReason(Message message, string ownAddress)
    {
        if(message.LabelIds is not null && message.LabelIds.Contains("SENT", StringComparer.Ordinal))
        {
            return "sent by us";
        }

        var headers = message.Payload?.Headers;
        if(headers is null || headers.Count == 0)
            return null;

        var fromHeader = GetHeader(headers, "From");
        if (fromHeader is not null && MailboxAddress.TryParse(fromHeader, out var sender) &&
            string.Equals(sender.Address, ownAddress, StringComparison.OrdinalIgnoreCase))
        {
            return "from our own address";
        }

        var autoSubmitted = GetHeader(headers, "Auto-Submitted")?.Trim();
        if (!string.IsNullOrEmpty(autoSubmitted) &&
            !string.Equals(autoSubmitted, "no", StringComparison.OrdinalIgnoreCase))
        {
            return $"auto-submitted: {autoSubmitted.ToLowerInvariant()}";
        }

        var precedence = GetHeader(headers, "Precedence")?.Trim();
        if (precedence is not null && BulkPrecedenceValues.Contains(precedence))
            return "bulk or list mail";

        return null;
    }

    private static string? GetHeader(IList<MessagePartHeader> headers, string name) =>
        headers.FirstOrDefault(h => string.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase))?.Value;
}