using AISupportBot.Infrastructure.Mongo.Documents;
using MongoDB.Driver;

namespace AISupportBot.Infrastructure.Mongo;

public sealed class MongoSchemaInitializer(IMongoClient client)
{
    public async Task EnsureIndexesAsync(CancellationToken ct = default)
    {
        var events = client.GetCollection<EventDocument>();
        await events.Indexes.CreateOneAsync(
            new CreateIndexModel<EventDocument>(
                Builders<EventDocument>.IndexKeys.Ascending(x => x.GmailMessageId),
                new CreateIndexOptions { Unique = true }),
            cancellationToken: ct);

        var tickets = client.GetCollection<TicketDocument>();
        await tickets.Indexes.CreateOneAsync(
            new CreateIndexModel<TicketDocument>(
                Builders<TicketDocument>.IndexKeys.Ascending(x => x.GmailThreadId),
                new CreateIndexOptions { Unique = true }),
            cancellationToken: ct);

        var messages = client.GetCollection<MessageDocument>();
        await messages.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<MessageDocument>(
                Builders<MessageDocument>.IndexKeys.Ascending(x => x.GmailMessageId),
                new CreateIndexOptions { Unique = true }),
            new CreateIndexModel<MessageDocument>(
                Builders<MessageDocument>.IndexKeys.Ascending(x => x.TicketId))
        ], cancellationToken: ct);

        var knowledgeBase = client.GetCollection<KnowledgeBaseDocument>();
        await knowledgeBase.Indexes.CreateOneAsync(
            new CreateIndexModel<KnowledgeBaseDocument>(
                Builders<KnowledgeBaseDocument>.IndexKeys
                    .Ascending(x => x.Section)
                    .Ascending(x => x.Title),
                new CreateIndexOptions { Unique = true }),
            cancellationToken: ct);
    }
}
