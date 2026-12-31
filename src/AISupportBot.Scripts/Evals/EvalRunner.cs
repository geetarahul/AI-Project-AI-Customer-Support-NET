using AISupportBot.API.AI;
using AISupportBot.API.AI.Schema;

namespace AISupportBot.Scripts.Evals;

public sealed record EvalCaseResult(
    string Name,
    string ExpectedSection,
    string ExpectedAction,
    Decision? Output,
    IReadOnlyList<EvalCheckResult> Checks,
    string? Error = null)
{
    public bool Passed => Error is null && Checks.All(c => c.Passed);
}

public sealed class EvalRunner(ISupportDecider decider, IReadOnlyList<IEvalEvaluator> evaluators)
{
    public async Task<IReadOnlyList<EvalCaseResult>> RunAsync(
        IReadOnlyList<GoldenEmailCase> cases,
        int maxConcurrency = 4,
        CancellationToken ct = default)
    {
        using var semaphore = new SemaphoreSlim(maxConcurrency);
        var tasks = cases.Select(async testCase =>
        {
            await semaphore.WaitAsync(ct);
            try
            {
                var decision = await decider.DecideAsync(testCase.Email, hasAttachments: false, ct);
                var checks = new List<EvalCheckResult>(evaluators.Count);
                foreach (var evaluator in evaluators)
                {
                    checks.Add(await evaluator.EvaluateAsync(testCase, decision, ct));
                }

                return new EvalCaseResult(
                    testCase.Name,
                    testCase.ExpectedSection,
                    testCase.ExpectedAction,
                    decision,
                    checks);
            }
            catch (Exception ex)
            {
                return new EvalCaseResult(
                    testCase.Name,
                    testCase.ExpectedSection,
                    testCase.ExpectedAction,
                    Output: null,
                    Checks: [],
                    Error: ex.Message);
            }
            finally
            {
                semaphore.Release();
            }
        });

        return await Task.WhenAll(tasks);
    }
}
