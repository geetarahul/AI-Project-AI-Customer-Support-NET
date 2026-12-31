using System.ComponentModel;

namespace AISupportBot.API.AI.Schema;

public sealed record AgentReply
{
    public required AgentAction Action { get; init; }

    [Description("The email to the customer, plain text")]
    public required string Reply { get; init; }

    [Description("Which knowledge base entries you used, and why")]
    public required string Reasoning { get; init; }

    [Description("True when the knowledge base answers the question")]
    public required bool EnoughInformation { get; init; }

    [Description("True when the reply promises a refund, shipment, replacement, date, or call")]
    public required bool PromisesAnAction { get; init; }

    [Description("Fill in when the customer reports a problem with a product")]
    public Issue? Issue { get; init; }
}
