using AISupportBot.Infrastructure.Mongo.Documents;
using MongoDB.Driver;

namespace AISupportBot.Infrastructure.Mongo.Repositories.Internals;

internal sealed class KnowledgeBaseRepository(IMongoClient client) : IKnowledgeBaseRepository
{
    private readonly IMongoCollection<KnowledgeBaseDocument> _collection = client.GetCollection<KnowledgeBaseDocument>();

    public Task<List<KnowledgeBaseDocument>> GetAllAsync(CancellationToken ct = default)
        => _collection.Find(FilterDefinition<KnowledgeBaseDocument>.Empty).ToListAsync(ct);

    public Task<List<KnowledgeBaseDocument>> GetBySectionAsync(string section, CancellationToken ct = default)
        => _collection.Find(x => x.Section == section).ToListAsync(ct);

    public Task UpsertAsync(string section, string title, string content, CancellationToken ct = default)
        => _collection.UpdateOneAsync(
            filter: x => x.Section == section && x.Title == title,
            update: Builders<KnowledgeBaseDocument>.Update
                .SetOnInsert(x => x.Section, section)
                .SetOnInsert(x => x.Title, title)
                .Set(x => x.Content, content)
                .Set(x => x.UpdatedAt, DateTimeOffset.UtcNow),
            options: new UpdateOptions { IsUpsert = true },
            cancellationToken: ct);
}
