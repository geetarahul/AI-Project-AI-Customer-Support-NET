namespace AISupportBot.API.AI.Schema;

public sealed record Decision
{
    public required AgentAction Action { get; init; }

    public required string Section { get; init; }

    public required string Reply { get; init; }

    public required string Reason { get; init; }

    public string? ProposedAction { get; init; }
}
