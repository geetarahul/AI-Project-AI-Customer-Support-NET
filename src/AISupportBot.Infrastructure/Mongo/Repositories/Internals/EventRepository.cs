using AISupportBot.Infrastructure.Mongo.Documents;
using MongoDB.Driver;

namespace AISupportBot.Infrastructure.Mongo.Repositories.Internals;

internal sealed class EventRepository(IMongoClient client) : IEventRepository
{
    private readonly IMongoCollection<EventDocument> _collection = client.GetCollection<EventDocument>();

    public Task<EventDocument?> GetByGmailMessageIdAsync(string gmailMessageId, CancellationToken ct = default)
        => _collection.Find(x => x.GmailMessageId == gmailMessageId).FirstOrDefaultAsync(ct)!;

    public async Task<EventDocument> BeginProcessingAsync(string gmailMessageId, CancellationToken ct = default)
    {
        var existing = await GetByGmailMessageIdAsync(gmailMessageId, ct);
        if (existing is null)
        {
            var doc = new EventDocument
            {
                GmailMessageId = gmailMessageId,
                Status = EventStatus.Processing,
                Attempts = 1,
                CreatedAt = DateTimeOffset.UtcNow
            };
            await _collection.InsertOneAsync(doc, cancellationToken: ct);
            return doc;
        }

        return await _collection.FindOneAndUpdateAsync(
            filter: x => x.GmailMessageId == gmailMessageId,
            update: Builders<EventDocument>.Update
                .Set(x => x.Status, EventStatus.Processing)
                .Inc(x => x.Attempts, 1),
            options: new FindOneAndUpdateOptions<EventDocument>
            {
                ReturnDocument = ReturnDocument.After
            },
            cancellationToken: ct);
    }

    public Task MarkStatusAsync(string gmailMessageId, EventStatus status, string? error = null, CancellationToken ct = default)
        => _collection.UpdateOneAsync(
            filter: x => x.GmailMessageId == gmailMessageId,
            update: Builders<EventDocument>.Update
                .Set(x => x.Status, status)
                .Set(x => x.Error, error)
                .Set(x => x.ProcessedAt, DateTimeOffset.UtcNow),
            cancellationToken: ct);
}
