using System.Text.Json;
using AISupportBot.API.AI;
using AISupportBot.Application.Configuration;
using AISupportBot.Infrastructure.Mongo;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AISupportBot.Scripts.Evals;

public static class AiEvalsScript
{
    public static async Task<int> RunAsync(string[] args)
    {
        var envPath = args.Length > 0 ? args[0] : "src/AISupportBot.API/.env";
        ScriptHelpers.LoadDotEnv(envPath);

        var config = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .Build();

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

        IEvalEvaluator[] evaluators =
        [
            new SectionMatchesEvaluator(),
            new ActionMatchesEvaluator(),
            new ReplyGuardEvaluator(),
            new LlmJudgeEvaluator(judgeClient),
        ];

        var runner = new EvalRunner(decider, evaluators);
        var results = await runner.RunAsync(GoldenEmails.All, maxConcurrency: 4);

        var passed = results.Count(r => r.Passed);
        Console.WriteLine($"\nEvals Summary: {passed}/{results.Count} passed\n");

        foreach (var r in results)
        {
            var status = r.Passed ? "PASS" : "FAIL";
            Console.WriteLine($"[{status}] {r.Name}");
            if (r.Error is not null)
            {
                Console.WriteLine($"       Error: {r.Error}");
                continue;
            }
            foreach (var c in r.Checks.Where(c => !c.Passed))
            {
                Console.WriteLine($"       {c.Name}: {c.Details}");
            }
        }

        const string reportPath = "eval-report.json";
        await File.WriteAllTextAsync(
            reportPath,
            JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"\nReport saved to {reportPath}");

        return passed == results.Count ? 0 : 1;
    }
}
