using System.ComponentModel;

namespace AISupportBot.API.AI.Schema;

public sealed record Classification
{
    public required SupportSection Section { get; init; }

    [Description("Language of the latest customer message, e.g. English")]
    public required string Language { get; init; }

    [Description("True when an always-escalate rule applies")]
    public required bool NeedsHuman { get; init; }

    [Description("One sentence explaining the classification")]
    public required string Reason { get; init; }

    [Description("Short note to the customer, in their language, that a colleague replies")]
    public required string Acknowledgement { get; init; }
}
