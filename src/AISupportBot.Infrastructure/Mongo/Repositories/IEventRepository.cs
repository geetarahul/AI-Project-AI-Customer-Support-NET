using AISupportBot.Infrastructure.Mongo.Documents;

namespace AISupportBot.Infrastructure.Mongo.Repositories;

public interface IEventRepository
{
    Task<EventDocument?> GetByGmailMessageIdAsync(string gmailMessageId, CancellationToken ct = default);
    Task<EventDocument> BeginProcessingAsync(string gmailMessageId, CancellationToken ct = default);
    Task MarkStatusAsync(string gmailMessageId, EventStatus status, string? error = null, CancellationToken ct = default);
}
