using AISupportBot.API.AI.Schema;

namespace AISupportBot.API.AI;

public static class Rules
{
    // Steps where the reply goes to the customer, because they have to check or send something first.
    public static readonly IReadOnlySet<string> CustomerSteps = new HashSet<string>(StringComparer.Ordinal)
    {
        "valve-check",
        "ask-details"
    };

    /// <summary>
    /// Decide the next step for a reported problem. The model reports, code decides.
    /// </summary>
    public static string ResolveIssue(Issue issue)
    {
        var step = NextStep(issue);

        if (!CustomerSteps.Contains(step) && step != "escalate" && string.IsNullOrWhiteSpace(issue.OrderNumber))
        {
            return "ask-details";
        }

        return step;
    }

    public static string NextStep(Issue issue) => (issue.Product, issue.Problem) switch
    {
        (IssueProduct.PaddleBoard, IssueProblem.MissingAccessory) => "ship-part",
        (IssueProduct.PaddleBoard, IssueProblem.SlowLeak) when !issue.ValveChecked => "valve-check",
        (IssueProduct.PaddleBoard, IssueProblem.SlowLeak) when issue.DaysSinceDelivery is null => "ask-details",
        (IssueProduct.PaddleBoard, IssueProblem.SlowLeak) => issue.DaysSinceDelivery <= 30 ? "new-board" : "patch-kit",

        (IssueProduct.Shelving, IssueProblem.MissingHardware) => "ship-hardware-kit",
        (IssueProduct.Shelving, IssueProblem.WrongFinish) => "exchange",
        (IssueProduct.Shelving, IssueProblem.DamagedFrame) => "full-replacement",
        (IssueProduct.Shelving, IssueProblem.DamagedPanels) when issue.PartNumbers.Count == 0 => "ask-details",
        (IssueProduct.Shelving, IssueProblem.DamagedPanels) => issue.PartNumbers.Count <= 2 ? "ship-panels" : "full-replacement",

        // Seam splits and anything unexpected go to a person.
        _ => "escalate"
    };
}
