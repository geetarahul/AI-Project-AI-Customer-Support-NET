using AISupportBot.Infrastructure.Mongo.Documents;

namespace AISupportBot.Infrastructure.Mongo.Repositories;

public interface ITicketRepository
{
    Task<TicketDocument?> GetByGmailThreadIdAsync(string gmailThreadId, CancellationToken ct = default);
    Task<TicketDocument> UpsertByThreadAsync(
        string gmailThreadId,
        string customerEmail,
        string subject,
        DateTimeOffset createdAt,
        CancellationToken ct = default);
    Task UpdateStatusAsync(string ticketId, TicketStatus status, string? proposedAction = null, CancellationToken ct = default);
}
