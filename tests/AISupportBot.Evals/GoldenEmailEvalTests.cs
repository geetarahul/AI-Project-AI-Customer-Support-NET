using AISupportBot.API.AI;
using AISupportBot.Application.Configuration;
using AISupportBot.Infrastructure.Mongo;
using AISupportBot.Scripts;
using AISupportBot.Scripts.Evals;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AISupportBot.Evals;

[Trait("Category", "Eval")]
public sealed class GoldenEmailEvalTests
{
    public static TheoryData<string> CaseNames =>
        new(GoldenEmails.All.Select(c => c.Name));

    [Theory]
    [MemberData(nameof(CaseNames))]
    public async Task GoldenEmail_MeetsExpectations(string caseName)
    {
        var envPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/AISupportBot.API/.env"));
        if (File.Exists(envPath))
        {
            ScriptHelpers.LoadDotEnv(envPath);
        }

        var config = new ConfigurationBuilder().AddEnvironmentVariables().Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        services.AddOptions<MongoSettings>()
            .BindConfiguration(MongoSettings.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddMongoPersistence();
        services.AddAiServices();

        await using var provider = services.BuildServiceProvider();
        var decider = provider.GetRequiredService<ISupportDecider>();
        var judgeClient = provider.GetRequiredKeyedService<IChatClient>("classifier");

        var testCase = GoldenEmails.All.Single(c => c.Name == caseName);
        var decision = await decider.DecideAsync(testCase.Email, hasAttachments: false);

        IEvalEvaluator[] evaluators =
        [
            new SectionMatchesEvaluator(),
            new ActionMatchesEvaluator(),
            new ReplyGuardEvaluator(),
            new LlmJudgeEvaluator(judgeClient),
        ];

        var failures = new List<string>();
        foreach (var evaluator in evaluators)
        {
            var check = await evaluator.EvaluateAsync(testCase, decision);
            if (!check.Passed)
            {
                failures.Add($"{check.Name}: {check.Details}");
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }
}
