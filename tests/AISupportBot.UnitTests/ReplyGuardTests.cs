using AISupportBot.Application.Common.Guards;
using Google.Apis.Gmail.v1.Data;

namespace AISupportBot.UnitTests;

public sealed class ReplyGuardTests
{
    private const string OwnAddress = "support@example.com";

    [Theory]
    [InlineData("SENT", "user@example.com", null, null, "sent by us")]
    [InlineData("INBOX", "Support <SUPPORT@example.com>", null, null, "from our own address")]
    [InlineData("INBOX", "user@example.com", "auto-replied", null, "auto-submitted: auto-replied")]
    [InlineData("INBOX", "user@example.com", "auto-generated", null, "auto-submitted: auto-generated")]
    [InlineData("INBOX", "user@example.com", null, "bulk", "bulk or list mail")]
    [InlineData("INBOX", "user@example.com", null, "List", "bulk or list mail")]
    [InlineData("INBOX", "user@example.com", null, "junk", "bulk or list mail")]
    public void GetSkipReason_ReturnsExpectedReason(
        string label, string from, string? autoSubmitted, string? precedence, string expected)
    {
        var message = CreateMessage(label, from, autoSubmitted, precedence);

        var reason = ReplyGuard.GetSkipReason(message, OwnAddress);

        Assert.Equal(expected, reason);
    }

    [Fact]
    public void GetSkipReason_ReturnsNull_ForNormalInboundEmail()
    {
        var message = CreateMessage("INBOX", "Customer <customer@gmail.com>", "no", null);

        Assert.Null(ReplyGuard.GetSkipReason(message, OwnAddress));
    }

    [Fact]
    public void GetSkipReason_ReturnsNull_WhenHeadersAreMissing()
    {
        var message = new Message
        {
            LabelIds = ["INBOX"],
            Payload = new MessagePart()
        };

        Assert.Null(ReplyGuard.GetSkipReason(message, OwnAddress));
    }

    private static Message CreateMessage(
        string label, string from, string? autoSubmitted, string? precedence)
    {
        var headers = new List<MessagePartHeader>
        {
            new() { Name = "From", Value = from }
        };
        if (autoSubmitted is not null)
            headers.Add(new() { Name = "Auto-Submitted", Value = autoSubmitted });
        if (precedence is not null)
            headers.Add(new() { Name = "Precedence", Value = precedence });

        return new Message
        {
            LabelIds = [label],
            Payload = new MessagePart { Headers = headers }
        };
    }
}
