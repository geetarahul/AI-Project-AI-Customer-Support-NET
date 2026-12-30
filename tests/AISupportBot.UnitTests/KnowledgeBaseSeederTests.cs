using AISupportBot.API.Features.KnowledgeBase;
using AISupportBot.Infrastructure.Mongo.Documents;
using AISupportBot.Infrastructure.Mongo.Repositories;
using Microsoft.Extensions.Logging.Abstractions;

namespace AISupportBot.UnitTests;

public sealed class KnowledgeBaseSeederTests
{
    [Fact]
    public async Task SeedAsync_UpsertsMarkdownFilesWithSectionAndHeadingTitle()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"kb-seed-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(tempDir, "escalation-rules.md"),
                "# Escalation rules\n\nHand over angry customers.");
            await File.WriteAllTextAsync(
                Path.Combine(tempDir, "shipping.md"),
                "Shipping takes 3-5 business days.");

            var repo = new FakeKnowledgeBaseRepository();
            var count = await KnowledgeBaseSeeder.SeedAsync(repo, tempDir, NullLogger.Instance);

            Assert.Equal(2, count);
            Assert.Equal(2, repo.Items.Count);
            Assert.Equal(("escalation-rules", "Escalation rules", "# Escalation rules\n\nHand over angry customers."), repo.Items[0]);
            Assert.Equal(("shipping", "shipping", "Shipping takes 3-5 business days."), repo.Items[1]);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task SeedAsync_ReturnsZero_WhenDirectoryDoesNotExist()
    {
        var missingDir = Path.Combine(Path.GetTempPath(), $"kb-missing-{Guid.NewGuid():N}");
        var repo = new FakeKnowledgeBaseRepository();

        var count = await KnowledgeBaseSeeder.SeedAsync(repo, missingDir, NullLogger.Instance);

        Assert.Equal(0, count);
        Assert.Empty(repo.Items);
    }

    private sealed class FakeKnowledgeBaseRepository : IKnowledgeBaseRepository
    {
        public List<(string Section, string Title, string Content)> Items { get; } = [];

        public Task UpsertAsync(string section, string title, string content, CancellationToken ct = default)
        {
            Items.Add((section, title, content));
            return Task.CompletedTask;
        }

        public Task<List<KnowledgeBaseDocument>> GetAllAsync(CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<List<KnowledgeBaseDocument>> GetBySectionAsync(string section, CancellationToken ct = default)
            => throw new NotImplementedException();
    }
}
