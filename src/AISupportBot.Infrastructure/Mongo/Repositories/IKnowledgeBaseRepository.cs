using AISupportBot.Infrastructure.Mongo.Documents;

namespace AISupportBot.Infrastructure.Mongo.Repositories;

public interface IKnowledgeBaseRepository
{
    Task<List<KnowledgeBaseDocument>> GetAllAsync(CancellationToken ct = default);
    Task<List<KnowledgeBaseDocument>> GetBySectionAsync(string section, CancellationToken ct = default);
    Task UpsertAsync(string section, string title, string content, CancellationToken ct = default);
}
