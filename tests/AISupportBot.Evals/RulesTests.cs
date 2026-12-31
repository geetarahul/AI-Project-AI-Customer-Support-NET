using AISupportBot.API.AI;
using AISupportBot.API.AI.Schema;
using Xunit;

namespace AISupportBot.Evals;

public sealed class RulesTests
{
    [Fact]
    public void SlowLeak_WithoutValveCheck_ReturnsValveCheck()
    {
        var issue = new Issue
        {
            Product = IssueProduct.PaddleBoard,
            Problem = IssueProblem.SlowLeak,
            ValveChecked = false,
        };

        Assert.Equal("valve-check", Rules.ResolveIssue(issue));
    }

    [Fact]
    public void SlowLeak_AfterValveCheck_Within30Days_WithOrder_ReturnsNewBoard()
    {
        var issue = new Issue
        {
            Product = IssueProduct.PaddleBoard,
            Problem = IssueProblem.SlowLeak,
            ValveChecked = true,
            DaysSinceDelivery = 12,
            OrderNumber = "112-7712093-1180045",
        };

        Assert.Equal("new-board", Rules.ResolveIssue(issue));
    }

    [Fact]
    public void SlowLeak_AfterValveCheck_Over30Days_WithOrder_ReturnsPatchKit()
    {
        var issue = new Issue
        {
            Product = IssueProduct.PaddleBoard,
            Problem = IssueProblem.SlowLeak,
            ValveChecked = true,
            DaysSinceDelivery = 45,
            OrderNumber = "112-7712093-1180045",
        };

        Assert.Equal("patch-kit", Rules.ResolveIssue(issue));
    }

    [Fact]
    public void SeamSplit_ReturnsEscalate()
    {
        var issue = new Issue
        {
            Product = IssueProduct.PaddleBoard,
            Problem = IssueProblem.SeamSplit,
            OrderNumber = "112-3390212-7781023",
        };

        Assert.Equal("escalate", Rules.ResolveIssue(issue));
    }

    [Fact]
    public void DamagedPanels_OnePart_WithOrder_ReturnsShipPanels()
    {
        var issue = new Issue
        {
            Product = IssueProduct.Shelving,
            Problem = IssueProblem.DamagedPanels,
            PartNumbers = ["HP-S3-04"],
            OrderNumber = "112-5520341-0093312",
        };

        Assert.Equal("ship-panels", Rules.ResolveIssue(issue));
    }

    [Fact]
    public void DamagedPanels_ThreeParts_WithOrder_ReturnsFullReplacement()
    {
        var issue = new Issue
        {
            Product = IssueProduct.Shelving,
            Problem = IssueProblem.DamagedPanels,
            PartNumbers = ["HP-S3-01", "HP-S3-02", "HP-S3-03"],
            OrderNumber = "112-5520341-0093312",
        };

        Assert.Equal("full-replacement", Rules.ResolveIssue(issue));
    }
}
