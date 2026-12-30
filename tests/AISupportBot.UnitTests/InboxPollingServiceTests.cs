using AISupportBot.API.Features.InboxPolling;
using AISupportBot.Application.Common.Interfaces;
using AISupportBot.Infrastructure.Mongo.Documents;
using AISupportBot.Infrastructure.Mongo.Repositories;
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

        var events = new FakeEventRepository();
        var tickets = new FakeTicketRepository();
        var messages = new FakeMessageRepository();
        var sut = CreateService(gmail, events, tickets, messages);

        var processed = await sut.PollInboxAsync(CancellationToken.None);

        Assert.Equal(1, processed);
        Assert.Single(tickets.Tickets);
        Assert.Equal(2, messages.Saved.Count);
        Assert.Equal("m1", messages.Saved[0].GmailMessageId);
        Assert.Equal(MessageDirection.In, messages.Saved[0].Direction);
        Assert.Equal(MessageDirection.Out, messages.Saved[1].Direction);
        Assert.Equal(messages.Saved[0].TicketId, messages.Saved[1].TicketId);
        Assert.Single(gmail.SentReplies);
        Assert.Equal("t1", gmail.SentReplies[0].ThreadId);
        Assert.Equal("Re: Help needed", gmail.SentReplies[0].Subject);
        Assert.Equal(EventStatus.Processed, events.Events["m1"].Status);
        Assert.Equal([("m1", "Bot/Processed")], gmail.LabeledMessages);
    }

    [Fact]
    public async Task PollInboxAsync_SendsSecondAcknowledgementInSameThread_WhenCustomerReplies()
    {
        var gmail = new FakeGmailClient(["m1"]);
        gmail.Messages["m1"] = CreateMessage("m1", "t1", "customer@example.com", "Help needed");

        var events = new FakeEventRepository();
        var tickets = new FakeTicketRepository();
        var messages = new FakeMessageRepository();
        var sut = CreateService(gmail, events, tickets, messages);

        Assert.Equal(1, await sut.PollInboxAsync(CancellationToken.None));

        var gmail2 = new FakeGmailClient(["m2"]);
        gmail2.Messages["m2"] = CreateMessage("m2", "t1", "customer@example.com", "Re: Help needed");
        var sut2 = CreateService(gmail2, events, tickets, messages);

        Assert.Equal(1, await sut2.PollInboxAsync(CancellationToken.None));

        Assert.Single(tickets.Tickets);
        Assert.Single(gmail2.SentReplies);
        Assert.Equal("t1", gmail2.SentReplies[0].ThreadId);
        Assert.Equal("Re: Help needed", gmail2.SentReplies[0].Subject);
        Assert.Equal(4, messages.Saved.Count);
        Assert.All(messages.Saved, m => Assert.Equal("ticket-1", m.TicketId));
        Assert.Equal(EventStatus.Processed, events.Events["m2"].Status);
    }

    [Fact]
    public async Task PollInboxAsync_SkipsMessageSentByDemoAccount()
    {
        var gmail = new FakeGmailClient(["self1"]);
        gmail.Messages["self1"] = CreateMessage(
            "self1", "t-self", FakeGmailClient.OwnAddress, "Self test", labelIds: ["SENT", "INBOX"]);

        var events = new FakeEventRepository();
        var tickets = new FakeTicketRepository();
        var messages = new FakeMessageRepository();
        var sut = CreateService(gmail, events, tickets, messages);

        var processed = await sut.PollInboxAsync(CancellationToken.None);

        Assert.Equal(0, processed);
        Assert.Empty(gmail.SentReplies);
        Assert.Empty(messages.Saved);
        Assert.Equal(EventStatus.Skipped, events.Events["self1"].Status);
        Assert.Equal("sent by us", events.Events["self1"].Error);
        Assert.Equal([("self1", "Bot/Processed")], gmail.LabeledMessages);
    }

    [Fact]
    public async Task PollInboxAsync_SkipsSpamMessage()
    {
        var gmail = new FakeGmailClient(["spam1"]);
        gmail.Messages["spam1"] = CreateMessage("spam1", "t1", "spam@example.com", "Win!", labelIds: ["SPAM"]);

        var events = new FakeEventRepository();
        var tickets = new FakeTicketRepository();
        var messages = new FakeMessageRepository();
        var sut = CreateService(gmail, events, tickets, messages);

        var processed = await sut.PollInboxAsync(CancellationToken.None);

        Assert.Equal(0, processed);
        Assert.Empty(messages.Saved);
        Assert.Equal(EventStatus.Skipped, events.Events["spam1"].Status);
        Assert.Equal([("spam1", "Bot/Processed")], gmail.LabeledMessages);
    }

    [Fact]
    public async Task PollInboxAsync_SkipsNoReplyMessage()
    {
        var gmail = new FakeGmailClient(["nr1"]);
        gmail.Messages["nr1"] = CreateMessage("nr1", "t1", "no-reply@example.com", "Receipt");

        var events = new FakeEventRepository();
        var tickets = new FakeTicketRepository();
        var messages = new FakeMessageRepository();
        var sut = CreateService(gmail, events, tickets, messages);

        var processed = await sut.PollInboxAsync(CancellationToken.None);

        Assert.Equal(0, processed);
        Assert.Empty(messages.Saved);
        Assert.Equal(EventStatus.Skipped, events.Events["nr1"].Status);
        Assert.Equal([("nr1", "Bot/Processed")], gmail.LabeledMessages);
    }

    [Fact]
    public async Task PollInboxAsync_IsolatesFailurePerMessage()
    {
        var gmail = new FakeGmailClient(["bad1", "good2"]);
        gmail.Messages["bad1"] = CreateMessage("bad1", "t1", "a@example.com", "Fail");
        gmail.Messages["good2"] = CreateMessage("good2", "t2", "b@example.com", "Pass");

        var events = new FakeEventRepository();
        var tickets = new FakeTicketRepository();
        var messages = new FakeMessageRepository { FailOnId = "bad1" };
        var sut = CreateService(gmail, events, tickets, messages);

        var processed = await sut.PollInboxAsync(CancellationToken.None);

        Assert.Equal(1, processed);
        Assert.Equal(2, messages.Saved.Count);
        Assert.Equal("good2", messages.Saved[0].GmailMessageId);
        Assert.Equal(MessageDirection.In, messages.Saved[0].Direction);
        Assert.Equal(MessageDirection.Out, messages.Saved[1].Direction);
        Assert.Equal(messages.Saved[0].TicketId, messages.Saved[1].TicketId);
        Assert.Equal(EventStatus.Failed, events.Events["bad1"].Status);
        Assert.Equal(EventStatus.Processed, events.Events["good2"].Status);
        Assert.Equal([("good2", "Bot/Processed")], gmail.LabeledMessages);
    }

    private static InboxPollingService CreateService(
        FakeGmailClient gmail,
        IEventRepository events,
        ITicketRepository tickets,
        IMessageRepository messages)
    {
        var services = new ServiceCollection();
        services.AddScoped<IGmailClient>(_ => gmail);
        var provider = services.BuildServiceProvider();

        return new InboxPollingService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            events,
            tickets,
            messages,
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
            ["InboxPolling:MaxAgeDays"] = 0,
            ["InboxPolling:SpamLabelId"] = "SPAM",
            ["InboxPolling:UnprocessedQueryTemplate"] = "is:unread -in:spam -label:\"{0}\"",
            ["InboxPolling:NoReplyTokens"] = DefaultNoReplyTokens.ToList()
        };

        public Task<T> GetAsync<T>(string key, CancellationToken ct = default)
            => Task.FromResult((T)_values[key]);

        public Task SeedDefaultsAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeEventRepository : IEventRepository
    {
        public Dictionary<string, EventDocument> Events { get; } = [];

        public Task<EventDocument?> GetByGmailMessageIdAsync(string gmailMessageId, CancellationToken ct = default)
            => Task.FromResult(Events.GetValueOrDefault(gmailMessageId));

        public Task<EventDocument> BeginProcessingAsync(string gmailMessageId, CancellationToken ct = default)
        {
            if (!Events.TryGetValue(gmailMessageId, out var doc))
            {
                doc = new EventDocument { GmailMessageId = gmailMessageId, Status = EventStatus.Processing, Attempts = 1 };
                Events[gmailMessageId] = doc;
            }
            else
            {
                doc.Status = EventStatus.Processing;
                doc.Attempts++;
            }

            return Task.FromResult(doc);
        }

        public Task MarkStatusAsync(string gmailMessageId, EventStatus status, string? error = null, CancellationToken ct = default)
        {
            var doc = Events[gmailMessageId];
            doc.Status = status;
            doc.Error = error;
            doc.ProcessedAt = DateTimeOffset.UtcNow;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeTicketRepository : ITicketRepository
    {
        public Dictionary<string, TicketDocument> Tickets { get; } = [];

        public Task<TicketDocument?> GetByGmailThreadIdAsync(string gmailThreadId, CancellationToken ct = default)
            => Task.FromResult(Tickets.GetValueOrDefault(gmailThreadId));

        public Task<TicketDocument> UpsertByThreadAsync(
            string gmailThreadId,
            string customerEmail,
            string subject,
            DateTimeOffset createdAt,
            CancellationToken ct = default)
        {
            if (!Tickets.TryGetValue(gmailThreadId, out var doc))
            {
                doc = new TicketDocument
                {
                    Id = $"ticket-{Tickets.Count + 1}",
                    GmailThreadId = gmailThreadId,
                    CustomerEmail = customerEmail,
                    Subject = subject,
                    CreatedAt = createdAt
                };
                Tickets[gmailThreadId] = doc;
            }

            doc.UpdatedAt = DateTimeOffset.UtcNow;
            return Task.FromResult(doc);
        }

        public Task UpdateStatusAsync(string ticketId, TicketStatus status, string? proposedAction = null, CancellationToken ct = default)
        {
            var doc = Tickets.Values.First(x => x.Id == ticketId);
            doc.Status = status;
            doc.ProposedAction = proposedAction;
            doc.UpdatedAt = DateTimeOffset.UtcNow;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeMessageRepository : IMessageRepository
    {
        public string? FailOnId { get; init; }
        public List<MessageDocument> Saved { get; } = [];

        public Task<List<MessageDocument>> GetByTicketIdAsync(string ticketId, CancellationToken ct = default)
            => Task.FromResult(Saved.Where(x => x.TicketId == ticketId).OrderBy(x => x.CreatedAt).ToList());

        public Task UpsertAsync(MessageDocument message, CancellationToken ct = default)
        {
            if (message.GmailMessageId == FailOnId)
            {
                throw new InvalidOperationException("Simulated DB failure.");
            }

            Saved.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeGmailClient(IReadOnlyList<string> messageIds) : IGmailClient
    {
        public const string OwnAddress = "demo-support@example.com";

        public Dictionary<string, Message> Messages { get; } = [];
        public List<(string MessageId, string Label)> LabeledMessages { get; } = [];
        public List<(string ThreadId, string To, string Subject, string Body, string? InReplyTo)> SentReplies { get; } = [];

        public Task<string> GetOwnEmailAddressAsync(CancellationToken ct = default)
            => Task.FromResult(OwnAddress);

        public Task<IReadOnlyList<string>> GetNewMessageIdsAsync(string query = "is:unread", int maxResults = 20, CancellationToken ct = default)
            => Task.FromResult(messageIds);

        public Task<Message> GetMessageAsync(string messageId, CancellationToken ct = default)
            => Task.FromResult(Messages[messageId]);

        public Task AddLabelAsync(string messageId, string labelName, CancellationToken ct = default)
        {
            LabeledMessages.Add((messageId, labelName));
            return Task.CompletedTask;
        }

        public Task<Message> SendReplyAsync(string threadId, string to, string subject, string body, string? inReplyToMessageId = null, CancellationToken ct = default)
        {
            SentReplies.Add((threadId, to, subject, body, inReplyToMessageId));
            return Task.FromResult(new Message
            {
                Id = $"sent-{SentReplies.Count}",
                ThreadId = threadId
            });
        }

        public Task<IReadOnlyList<Label>> GetLabelsAsync(CancellationToken ct = default) => throw new NotImplementedException();
        public Task<Google.Apis.Gmail.v1.Data.Thread> GetThreadAsync(string threadId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<bool> IsEscalatedAsync(string messageId, string escalatedLabelName = "Escalated", CancellationToken ct = default) => throw new NotImplementedException();
    }
}
