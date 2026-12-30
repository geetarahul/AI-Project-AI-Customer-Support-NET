using Google.Apis.Gmail.v1.Data;

namespace AISupportBot.Application.Common.Interfaces;

public interface IGmailClient
{
    Task<IReadOnlyList<Label>> GetLabelsAsync(CancellationToken ct = default);
    Task<string> GetOwnEmailAddressAsync(CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetNewMessageIdsAsync(string query = "is:unread", int maxResults = 20, CancellationToken ct = default);
    Task<Message> GetMessageAsync(string messageId, CancellationToken ct = default);
    Task<Google.Apis.Gmail.v1.Data.Thread> GetThreadAsync(string threadId, CancellationToken ct = default);
    Task AddLabelAsync(string messageId, string labelName, CancellationToken ct = default);
    Task<bool> IsEscalatedAsync(string messageId, string escalatedLabelName = "Escalated", CancellationToken ct = default);
    Task<Message> SendReplyAsync(string threadId, string to, string subject, string body, string? inReplyToMessageId = null, CancellationToken ct = default);
}
