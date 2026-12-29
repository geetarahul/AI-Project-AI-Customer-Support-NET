using AISupportBot.Application.Configuration;

namespace AISupportBot.API.Extensions;

public static class ConfigurationExtensions
{
    public static IServiceCollection AddAppSettings(this IServiceCollection services)
    {
        services
            .AddOptions<GoogleSettings>()
            .BindConfiguration(GoogleSettings.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services
            .AddOptions<MongoSettings>()
            .BindConfiguration(MongoSettings.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Temporarily disabled until AiSettings and DashboardSettings are used
        // services
        //     .AddOptions<AiSettings>()
        //     .BindConfiguration(AiSettings.SectionName)
        //     .ValidateDataAnnotations()
        //     .ValidateOnStart();

        // services
        //     .AddOptions<DashboardSettings>()
        //     .BindConfiguration(DashboardSettings.SectionName)
        //     .ValidateDataAnnotations()
        //     .ValidateOnStart();

        return services;
    }
}
