using AISupportBot.Infrastructure.Mongo.Documents;
using MongoDB.Driver;

namespace AISupportBot.Infrastructure.Mongo.Repositories.Internals;

internal sealed class MessageRepository(IMongoClient client) : IMessageRepository
{
    private readonly IMongoCollection<MessageDocument> _collection = client.GetCollection<MessageDocument>();

    public Task<List<MessageDocument>> GetByTicketIdAsync(string ticketId, CancellationToken ct = default)
        => _collection
            .Find(x => x.TicketId == ticketId)
            .SortBy(x => x.CreatedAt)
            .ToListAsync(ct);

    public Task UpsertAsync(MessageDocument message, CancellationToken ct = default)
        => _collection.UpdateOneAsync(
            filter: x => x.GmailMessageId == message.GmailMessageId,
            update: Builders<MessageDocument>.Update
                .SetOnInsert(x => x.TicketId, message.TicketId)
                .SetOnInsert(x => x.GmailMessageId, message.GmailMessageId)
                .SetOnInsert(x => x.Direction, message.Direction)
                .SetOnInsert(x => x.FromAddress, message.FromAddress)
                .SetOnInsert(x => x.Body, message.Body)
                .SetOnInsert(x => x.CreatedAt, message.CreatedAt),
            options: new UpdateOptions { IsUpsert = true },
            cancellationToken: ct);
}
