using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AISupportBot.Infrastructure.Mongo.Documents;

[MongoCollection("AISupportBot", "Events")]
[BsonIgnoreExtraElements]
public sealed class EventDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; init; }

    public required string GmailMessageId { get; init; }

    [BsonRepresentation(BsonType.String)]
    public EventStatus Status { get; set; } = EventStatus.Processing;

    public int Attempts { get; set; } = 1;
    public string? Error { get; set; }
    public BsonDocument? Result { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ProcessedAt { get; set; }
}

public enum EventStatus
{
    Processing,
    Processed,
    Skipped,
    Failed
}
