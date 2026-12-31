using AISupportBot.Application.Configuration;
using AISupportBot.Infrastructure.Mongo.Repositories;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI.Chat;

namespace AISupportBot.API.AI;

public static class AiServiceCollectionExtensions
{
    public static IServiceCollection AddAiServices(this IServiceCollection services)
    {
        services.AddOptions<AiSettings>()
            .BindConfiguration(AiSettings.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddKeyedSingleton<IChatClient>("classifier", (sp, _) =>
        {
            var options = sp.GetRequiredService<IOptions<AiSettings>>().Value;
            return new ChatClient(options.ClassifierModel, options.OpenApiKey)
                .AsIChatClient();
        });

        services.AddKeyedSingleton<IChatClient>("agent", (sp, _) =>
        {
            var options = sp.GetRequiredService<IOptions<AiSettings>>().Value;
            var loggerFactory = sp.GetRequiredService<ILoggerFactory>();

            return new ChatClient(options.AgentModel, options.OpenApiKey)
                .AsIChatClient()
                .AsBuilder()
                .UseFunctionInvocation(loggerFactory)
                .Build();
        });

        services.AddSingleton<IClassifier>(sp =>
            new Classifier(sp.GetRequiredKeyedService<IChatClient>("classifier")));

        services.AddSingleton<ISupportAgent>(sp =>
            new SupportAgent(
                sp.GetRequiredKeyedService<IChatClient>("agent"),
                sp.GetRequiredService<IKnowledgeBaseRepository>(),
                sp.GetRequiredService<ILogger<SupportAgent>>()));

        services.AddSingleton<ISupportDecider, SupportDecider>();

        return services;
    }
}
