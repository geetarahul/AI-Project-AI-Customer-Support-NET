using System.ComponentModel;
using System.Text.RegularExpressions;
using AISupportBot.API.AI.Schema;
using Microsoft.Extensions.AI;

namespace AISupportBot.Scripts.Evals;

public sealed record EvalCheckResult(string Name, bool Passed, string? Details = null);

public sealed record JudgeResult(
    [property: Description("True if the reply is polite, plain text, answers or acknowledges properly, and makes no unauthorized promises (refund, shipment, replacement, date, call)")]
    bool Passed,
    [property: Description("Quality score from 1 (poor) to 5 (excellent)")]
    int Score,
    [property: Description("Short explanation for the score")]
    string Reason);

public interface IEvalEvaluator
{
    string Name { get; }
    Task<EvalCheckResult> EvaluateAsync(GoldenEmailCase testCase, Decision output, CancellationToken ct = default);
}

public sealed class SectionMatchesEvaluator : IEvalEvaluator
{
    public string Name => "SectionMatches";

    public Task<EvalCheckResult> EvaluateAsync(GoldenEmailCase testCase, Decision output, CancellationToken ct = default)
    {
        var passed = string.Equals(output.Section, testCase.ExpectedSection, StringComparison.OrdinalIgnoreCase);
        var details = passed ? null : $"expected '{testCase.ExpectedSection}', got '{output.Section}'";
        return Task.FromResult(new EvalCheckResult(Name, passed, details));
    }
}

public sealed class ActionMatchesEvaluator : IEvalEvaluator
{
    public string Name => "ActionMatches";

    public Task<EvalCheckResult> EvaluateAsync(GoldenEmailCase testCase, Decision output, CancellationToken ct = default)
    {
        var actual = output.Action.ToString().ToLowerInvariant();
        var passed = string.Equals(actual, testCase.ExpectedAction, StringComparison.OrdinalIgnoreCase);
        var details = passed ? null : $"expected '{testCase.ExpectedAction}', got '{actual}'";
        return Task.FromResult(new EvalCheckResult(Name, passed, details));
    }
}

public sealed partial class ReplyGuardEvaluator : IEvalEvaluator
{
    public string Name => "ReplyGuard";

    [GeneratedRegex(@"\b(AI|artificial intelligence|knowledge base)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ForbiddenTermsRegex();

    [GeneratedRegex(@"(^|\s)(\*\*|__|## )", RegexOptions.Multiline)]
    private static partial Regex MarkdownRegex();

    public Task<EvalCheckResult> EvaluateAsync(GoldenEmailCase testCase, Decision output, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(output.Reply))
            return Task.FromResult(new EvalCheckResult(Name, false, "Reply is empty"));

        if (ForbiddenTermsRegex().IsMatch(output.Reply))
            return Task.FromResult(new EvalCheckResult(Name, false, "Reply mentions forbidden term (AI / knowledge base)"));

        if (MarkdownRegex().IsMatch(output.Reply))
            return Task.FromResult(new EvalCheckResult(Name, false, "Reply contains Markdown formatting"));

        return Task.FromResult(new EvalCheckResult(Name, true));
    }
}

public sealed class LlmJudgeEvaluator(IChatClient judgeClient) : IEvalEvaluator
{
    public string Name => "LlmJudge";

    private const string JudgeInstructions = """
        You are a QA judge for Harbor & Pine customer support emails.
        Evaluate the candidate reply against the customer email and expected action:
        1. Written in the same language as the customer's email.
        2. Plain text, polite, and professional.
        3. Never mentions AI, prompts, tools, or a knowledge base.
        4. Never promises a specific refund, shipment, replacement, delivery date, or phone call for the customer's order.
           (General product recommendations, sizing advice, assembly tips, and standard policy/shipping-time ranges are ALLOWED.)
        5. If actual action is 'escalate', it should acknowledge the message and say a colleague will reply.
        Score 1-5 and set Passed = true only when Score >= 4 and no rule is violated.
        """;

    public async Task<EvalCheckResult> EvaluateAsync(GoldenEmailCase testCase, Decision output, CancellationToken ct = default)
    {
        var prompt = $"""
            Customer email:
            {testCase.Email}

            Expected action: {testCase.ExpectedAction}
            Actual action: {output.Action.ToString().ToLowerInvariant()}
            Actual reply:
            {output.Reply}
            """;

        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, JudgeInstructions),
            new(ChatRole.User, prompt),
        };

        var response = await judgeClient.GetResponseAsync<JudgeResult>(messages, cancellationToken: ct);
        var result = response.Result;
        return new EvalCheckResult(Name, result.Passed, $"score={result.Score}/5: {result.Reason}");
    }
}
