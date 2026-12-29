using AISupportBot.Application.Common.Interfaces;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace AISupportBot.Infrastructure.Mongo;

public sealed class MongoInboxMessageRepository(IMongoClient client) : IInboxMessageRepository
{
    private readonly IMongoCollection<InboxMessageBson> _collection = client.GetCollection<InboxMessageBson>();

    public async Task UpsertAsync(InboxMessageDocument message, CancellationToken ct = default)
    {
        var doc = new InboxMessageBson
        {
            Id = message.Id,
            ThreadId = message.ThreadId,
            From = message.From,
            ReplyTo = message.ReplyTo,
            Subject = message.Subject,
            Snippet = message.Snippet,
            CanReply = message.CanReply,
            ReceivedAtUtc = message.ReceivedAtUtc,
            SavedAtUtc = message.SavedAtUtc
        };

        await _collection.ReplaceOneAsync(
            filter: x => x.Id == message.Id,
            replacement: doc,
            options: new ReplaceOptions { IsUpsert = true },
            cancellationToken: ct);
    }

    [MongoCollection("AISupportBot", "InboxMessages")]
    private sealed class InboxMessageBson
    {
        [BsonId]
        public required string Id { get; init; }
        public required string ThreadId { get; init; }
        public required string From { get; init; }
        public string? ReplyTo { get; init; }
        public required string Subject { get; init; }
        public required string Snippet { get; init; }
        public bool CanReply { get; init; }
        public DateTimeOffset ReceivedAtUtc { get; init; }
        public DateTimeOffset SavedAtUtc { get; init; }
    }
}
