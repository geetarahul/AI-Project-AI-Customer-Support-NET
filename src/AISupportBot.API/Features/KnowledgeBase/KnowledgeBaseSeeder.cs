using AISupportBot.Infrastructure.Mongo.Repositories;

namespace AISupportBot.API.Features.KnowledgeBase;

public static class KnowledgeBaseSeeder
{
    public static async Task<int> SeedAsync(
        IKnowledgeBaseRepository repository,
        string directoryPath,
        ILogger logger,
        CancellationToken ct = default)
    {
        if (!Directory.Exists(directoryPath))
        {
            logger.LogWarning("Knowledge base directory not found at '{Path}'. Skipping seed.", directoryPath);
            return 0;
        }

        var files = Directory.EnumerateFiles(directoryPath, "*.md", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase);

        var count = 0;
        foreach (var file in files)
        {
            var section = Path.GetFileNameWithoutExtension(file);
            var content = (await File.ReadAllTextAsync(file, ct)).Trim();
            var title = ExtractTitle(content) ?? section;

            await repository.UpsertAsync(section, title, content, ct);
            count++;
        }

        logger.LogInformation("Seeded {Count} knowledge base document(s) from '{Path}'.", count, directoryPath);
        return count;
    }

    private static string? ExtractTitle(string markdown)
    {
        foreach (var line in markdown.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("# ", StringComparison.Ordinal))
            {
                return trimmed[2..].Trim();
            }
        }

        return null;
    }
}
