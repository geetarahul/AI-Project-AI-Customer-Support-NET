using System.ComponentModel;

namespace AISupportBot.API.AI.Schema;

public sealed record Issue
{
    public required IssueProduct Product { get; init; }

    public required IssueProblem Problem { get; init; }

    public string? OrderNumber { get; init; }

    public int? DaysSinceDelivery { get; init; }

    [Description("True when the valve check was done")]
    public bool ValveChecked { get; init; }

    [Description("Part numbers of damaged panels, e.g. HP-S3-04")]
    public List<string> PartNumbers { get; init; } = [];
}
