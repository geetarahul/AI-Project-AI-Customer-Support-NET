using AISupportBot.API.AI.Schema;

namespace AISupportBot.API.AI;

public interface ISupportDecider
{
    Task<Decision> DecideAsync(string thread, bool hasAttachments = false, CancellationToken ct = default);
}

public sealed class SupportDecider(
    IClassifier classifier,
    ISupportAgent supportAgent) : ISupportDecider
{
    /// <summary>
    /// Run the AI steps for one email thread. The models propose, this method decides.
    /// </summary>
    public async Task<Decision> DecideAsync(
        string thread,
        bool hasAttachments = false,
        CancellationToken ct = default)
    {
        var classification = await classifier.ClassifyAsync(thread, ct);
        var section = ToSectionName(classification.Section);

        Decision Escalate(string reason, string? proposedAction = null) => new()
        {
            Action = AgentAction.Escalate,
            Section = section,
            Reply = classification.Acknowledgement,
            Reason = reason,
            ProposedAction = proposedAction
        };

        if (hasAttachments)
        {
            return Escalate("The email has attachments");
        }

        if (classification.NeedsHuman)
        {
            return Escalate(classification.Reason);
        }

        var answer = await supportAgent.GenerateReplyAsync(thread, section, ct);

        if (answer.Action == AgentAction.Escalate)
        {
            return Escalate(answer.Reasoning);
        }

        if (!answer.EnoughInformation)
        {
            return Escalate("The knowledge base does not answer this");
        }

        if (answer.Issue is not null)
        {
            var step = Rules.ResolveIssue(answer.Issue);
            if (!Rules.CustomerSteps.Contains(step))
            {
                return Escalate($"Next step: {step}", proposedAction: step);
            }
        }

        if (answer.PromisesAnAction)
        {
            return Escalate("The reply promises an action");
        }

        return new Decision
        {
            Action = AgentAction.Reply,
            Section = section,
            Reply = answer.Reply,
            Reason = answer.Reasoning
        };
    }

    private static string ToSectionName(SupportSection section) => section switch
    {
        SupportSection.PaddleBoards => "paddle-boards",
        SupportSection.Shelving => "shelving",
        SupportSection.ReturnsAndWarranty => "returns-and-warranty",
        SupportSection.Shipping => "shipping",
        SupportSection.Other => "other",
        _ => "other"
    };
}
