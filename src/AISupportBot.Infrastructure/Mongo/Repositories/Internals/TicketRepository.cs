using AISupportBot.Infrastructure.Mongo.Documents;
using MongoDB.Driver;

namespace AISupportBot.Infrastructure.Mongo.Repositories.Internals;

internal sealed class TicketRepository(IMongoClient client) : ITicketRepository
{
    private readonly IMongoCollection<TicketDocument> _collection = client.GetCollection<TicketDocument>();

    public Task<TicketDocument?> GetByGmailThreadIdAsync(string gmailThreadId, CancellationToken ct = default)
        => _collection.Find(x => x.GmailThreadId == gmailThreadId).FirstOrDefaultAsync(ct)!;

    public Task<TicketDocument> UpsertByThreadAsync(
        string gmailThreadId,
        string customerEmail,
        string subject,
        DateTimeOffset createdAt,
        CancellationToken ct = default)
        => _collection.FindOneAndUpdateAsync(
            filter: x => x.GmailThreadId == gmailThreadId,
            update: Builders<TicketDocument>.Update
                .SetOnInsert(x => x.GmailThreadId, gmailThreadId)
                .SetOnInsert(x => x.CustomerEmail, customerEmail)
                .SetOnInsert(x => x.Subject, subject)
                .SetOnInsert(x => x.Status, TicketStatus.Open)
                .SetOnInsert(x => x.CreatedAt, createdAt)
                .Set(x => x.UpdatedAt, DateTimeOffset.UtcNow),
            options: new FindOneAndUpdateOptions<TicketDocument>
            {
                IsUpsert = true,
                ReturnDocument = ReturnDocument.After
            },
            cancellationToken: ct);

    public Task UpdateStatusAsync(string ticketId, TicketStatus status, string? proposedAction = null, CancellationToken ct = default)
        => _collection.UpdateOneAsync(
            filter: x => x.Id == ticketId,
            update: Builders<TicketDocument>.Update
                .Set(x => x.Status, status)
                .Set(x => x.ProposedAction, proposedAction)
                .Set(x => x.UpdatedAt, DateTimeOffset.UtcNow),
            cancellationToken: ct);
}
