using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AISupportBot.Infrastructure.Mongo.Documents;

[MongoCollection("AISupportBot", "KnowledgeBase")]
[BsonIgnoreExtraElements]
public sealed class KnowledgeBaseDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; init; }

    public required string Section { get; init; }
    public required string Title { get; init; }
    public required string Content { get; init; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
