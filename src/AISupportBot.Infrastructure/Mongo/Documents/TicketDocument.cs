using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AISupportBot.Infrastructure.Mongo.Documents;

[MongoCollection("AISupportBot", "Tickets")]
[BsonIgnoreExtraElements]
public sealed class TicketDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; init; }

    public required string GmailThreadId { get; init; }
    public required string CustomerEmail { get; init; }
    public string Subject { get; set; } = string.Empty;
    public string? Category { get; set; }

    [BsonRepresentation(BsonType.String)]
    public TicketStatus Status { get; set; } = TicketStatus.Open;

    public string? ProposedAction { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public enum TicketStatus
{
    Open,
    Answered,
    Escalated
}
