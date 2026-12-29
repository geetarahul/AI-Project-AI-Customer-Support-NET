using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AISupportBot.Infrastructure.Mongo.Documents;

[MongoCollection("AISupportBot", "Messages")]
[BsonIgnoreExtraElements]
public sealed class MessageDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; init; }

    [BsonRepresentation(BsonType.ObjectId)]
    public required string TicketId { get; init; }

    public required string GmailMessageId { get; init; }

    [BsonRepresentation(BsonType.String)]
    public required MessageDirection Direction { get; init; }

    public required string FromAddress { get; init; }
    public required string Body { get; init; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}

public enum MessageDirection
{
    In,
    Out
}
