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
            var title = Path.GetFileNameWithoutExtension(file);
            var markdown = await File.ReadAllTextAsync(file, ct);
            var sections = ParseSections(markdown);

            if (sections.Count == 0)
            {
                var content = NormalizeLineEndings(markdown).Trim();
                if (content.Length > 0)
                {
                    await repository.UpsertAsync(title, title, content, ct);
                    count++;
                }

                continue;
            }

            foreach (var (section, content) in sections)
            {
                await repository.UpsertAsync(section, title, content, ct);
                count++;
            }
        }

        logger.LogInformation("Seeded {Count} knowledge base section(s) from '{Path}'.", count, directoryPath);
        return count;
    }

    public static List<(string Section, string Content)> ParseSections(string markdown)
    {
        var result = new List<(string Section, string Content)>();
        var normalized = NormalizeLineEndings(markdown);

        string? currentSection = null;
        var currentLines = new List<string>();

        void Flush()
        {
            if (currentSection is null)
                return;

            var content = string.Join('\n', currentLines).Trim();
            if (content.Length > 0)
            {
                result.Add((currentSection, content));
            }
        }

        foreach (var line in normalized.Split('\n'))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                Flush();
                currentSection = line[3..].Trim();
                currentLines.Clear();
            }
            else if (currentSection is not null)
            {
                currentLines.Add(line);
            }
        }

        Flush();
        return result;
    }

    private static string NormalizeLineEndings(string text)
        => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
}
