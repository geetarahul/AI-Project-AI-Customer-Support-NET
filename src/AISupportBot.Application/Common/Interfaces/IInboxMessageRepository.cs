namespace AISupportBot.Application.Common.Interfaces;

public sealed record InboxMessageDocument(
    string Id,
    string ThreadId,
    string From,
    string? ReplyTo,
    string Subject,
    string Snippet,
    bool CanReply,
    DateTimeOffset ReceivedAtUtc,
    DateTimeOffset SavedAtUtc);

public interface IInboxMessageRepository
{
    Task UpsertAsync(InboxMessageDocument message, CancellationToken ct = default);
}
