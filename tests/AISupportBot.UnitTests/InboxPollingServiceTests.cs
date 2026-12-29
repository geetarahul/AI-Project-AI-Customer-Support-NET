using AISupportBot.API.Features.InboxPolling;
using AISupportBot.Application.Common.Interfaces;
using Google.Apis.Gmail.v1.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace AISupportBot.UnitTests;

public sealed class InboxPollingServiceTests
{
    private static readonly string[] DefaultNoReplyTokens =
        ["noreply", "no-reply", "donotreply", "do-not-reply", "mailer-daemon", "postmaster"];

    [Theory]
    [InlineData("noreply@example.com", true)]
    [InlineData("No-Reply <no-reply@example.com>", true)]
    [InlineData("donotreply@service.org", true)]
    [InlineData("mailer-daemon@googlemail.com", true)]
    [InlineData("customer@example.com", false)]
    [InlineData("Support <support@example.com>", false)]
    public void IsNoReplySender_DetectsExpectedSenders(string sender, bool expected)
    {
        var result = InboxPollingService.IsNoReplySender(sender, DefaultNoReplyTokens);
        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task PollInboxAsync_SavesAndLabelsNewMessage()
    {
        var gmail = new FakeGmailClient(["m1"]);
        gmail.Messages["m1"] = CreateMessage("m1", "t1", "customer@example.com", "Help needed");

        var repo = new FakeInboxMessageRepository();
        var sut = CreateService(gmail, repo);

        var processed = await sut.PollInboxAsync(CancellationToken.None);

        Assert.Equal(1, processed);
        Assert.Single(repo.Saved);
        Assert.Equal("m1", repo.Saved[0].Id);
        Assert.True(repo.Saved[0].CanReply);
        Assert.Equal([("m1", "Bot/Processed")], gmail.LabeledMessages);
    }

    [Fact]
    public async Task PollInboxAsync_SkipsSpamMessage()
    {
        var gmail = new FakeGmailClient(["spam1"]);
        gmail.Messages["spam1"] = CreateMessage("spam1", "t1", "spam@example.com", "Win!", labelIds: ["SPAM"]);

        var repo = new FakeInboxMessageRepository();
        var sut = CreateService(gmail, repo);

        var processed = await sut.PollInboxAsync(CancellationToken.None);

        Assert.Equal(0, processed);
        Assert.Empty(repo.Saved);
        Assert.Empty(gmail.LabeledMessages);
    }

    [Fact]
    public async Task PollInboxAsync_MarksNoReplyMessageAsCannotReply()
    {
        var gmail = new FakeGmailClient(["nr1"]);
        gmail.Messages["nr1"] = CreateMessage("nr1", "t1", "no-reply@example.com", "Receipt");

        var repo = new FakeInboxMessageRepository();
        var sut = CreateService(gmail, repo);

        var processed = await sut.PollInboxAsync(CancellationToken.None);

        Assert.Equal(1, processed);
        Assert.False(repo.Saved[0].CanReply);
    }

    [Fact]
    public async Task PollInboxAsync_IsolatesFailurePerMessage()
    {
        var gmail = new FakeGmailClient(["bad1", "good2"]);
        gmail.Messages["bad1"] = CreateMessage("bad1", "t1", "a@example.com", "Fail");
        gmail.Messages["good2"] = CreateMessage("good2", "t2", "b@example.com", "Pass");

        var repo = new FakeInboxMessageRepository { FailOnId = "bad1" };
        var sut = CreateService(gmail, repo);

        var processed = await sut.PollInboxAsync(CancellationToken.None);

        Assert.Equal(1, processed);
        Assert.Single(repo.Saved);
        Assert.Equal("good2", repo.Saved[0].Id);
        Assert.Equal([("good2", "Bot/Processed")], gmail.LabeledMessages);
    }

    private static InboxPollingService CreateService(FakeGmailClient gmail, FakeInboxMessageRepository repo)
    {
        var services = new ServiceCollection();
        services.AddScoped<IGmailClient>(_ => gmail);
        var provider = services.BuildServiceProvider();

        return new InboxPollingService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            repo,
            new FakeSettingsHandler(),
            NullLogger<InboxPollingService>.Instance);
    }

    private static Message CreateMessage(
        string id,
        string threadId,
        string from,
        string subject,
        string? replyTo = null,
        IList<string>? labelIds = null)
    {
        var headers = new List<MessagePartHeader>
        {
            new() { Name = "From", Value = from },
            new() { Name = "Subject", Value = subject }
        };

        if (replyTo is not null)
        {
            headers.Add(new MessagePartHeader { Name = "Reply-To", Value = replyTo });
        }

        return new Message
        {
            Id = id,
            ThreadId = threadId,
            Snippet = "snippet",
            LabelIds = labelIds,
            Payload = new MessagePart { Headers = headers }
        };
    }

    private sealed class FakeSettingsHandler : ISettingsHandler
    {
        private readonly Dictionary<string, object> _values = new()
        {
            ["InboxPolling:ProcessedLabel"] = "Bot/Processed",
            ["InboxPolling:PollIntervalSeconds"] = 60,
            ["InboxPolling:MaxResults"] = 20,
            ["InboxPolling:SpamLabelId"] = "SPAM",
            ["InboxPolling:UnprocessedQueryTemplate"] = "is:unread -in:spam -label:\"{0}\"",
            ["InboxPolling:NoReplyTokens"] = DefaultNoReplyTokens.ToList()
        };

        public Task<T> GetAsync<T>(string key, CancellationToken ct = default)
            => Task.FromResult((T)_values[key]);

        public Task SeedDefaultsAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeInboxMessageRepository : IInboxMessageRepository
    {
        public string? FailOnId { get; init; }
        public List<InboxMessageDocument> Saved { get; } = [];

        public Task UpsertAsync(InboxMessageDocument message, CancellationToken ct = default)
        {
            if (message.Id == FailOnId)
            {
                throw new InvalidOperationException("Simulated DB failure.");
            }

            Saved.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeGmailClient(IReadOnlyList<string> messageIds) : IGmailClient
    {
        public Dictionary<string, Message> Messages { get; } = [];
        public List<(string MessageId, string Label)> LabeledMessages { get; } = [];

        public Task<IReadOnlyList<string>> GetNewMessageIdsAsync(string query = "is:unread", int maxResults = 20, CancellationToken ct = default)
            => Task.FromResult(messageIds);

        public Task<Message> GetMessageAsync(string messageId, CancellationToken ct = default)
            => Task.FromResult(Messages[messageId]);

        public Task AddLabelAsync(string messageId, string labelName, CancellationToken ct = default)
        {
            LabeledMessages.Add((messageId, labelName));
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Label>> GetLabelsAsync(CancellationToken ct = default) => throw new NotImplementedException();
        public Task<Google.Apis.Gmail.v1.Data.Thread> GetThreadAsync(string threadId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<bool> IsEscalatedAsync(string messageId, string escalatedLabelName = "Escalated", CancellationToken ct = default) => throw new NotImplementedException();
        public Task<Message> SendReplyAsync(string threadId, string to, string subject, string body, string? inReplyToMessageId = null, CancellationToken ct = default) => throw new NotImplementedException();
    }
}
