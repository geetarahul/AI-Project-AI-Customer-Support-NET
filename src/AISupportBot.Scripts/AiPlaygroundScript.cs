using System.Text.Json;
using AISupportBot.API.AI;
using AISupportBot.Application.Configuration;
using AISupportBot.Infrastructure.Mongo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AISupportBot.Scripts;

public static class AiPlaygroundScript
{
    private const string DefaultQuestion = "Panel 4 of my HP-S3 is cracked. Order 112-4839201-5528341";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static async Task<int> RunAsync(string[] args)
    {
        var question = args.Length > 0 ? args[0] : DefaultQuestion;
        var envPath = args.Length > 1
            ? args[1]
            : Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "AISupportBot.API", ".env");

        ScriptHelpers.LoadDotEnv(envPath);

        var configuration = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging(logging => logging.AddConsole());
        services.AddOptions<MongoSettings>()
            .BindConfiguration(MongoSettings.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddMongoPersistence();
        services.AddAiServices();

        await using var provider = services.BuildServiceProvider();

        var decider = provider.GetRequiredService<ISupportDecider>();
        var decision = await decider.DecideAsync(question);

        Console.WriteLine(JsonSerializer.Serialize(decision, JsonOptions));
        return 0;
    }
}
