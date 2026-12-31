using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace AISupportBot.Application.Configuration;

public sealed record AiSettings
{
    public const string SectionName = "AISETTINGS";

    [ConfigurationKeyName("OPEN_API_KEY")]
    [Required(ErrorMessage = "AISETTINGS__OPEN_API_KEY is required.")]
    public required string OpenApiKey { get; init; }

    [ConfigurationKeyName("POLL_INTERVAL_SECONDS")]
    [Range(1, int.MaxValue, ErrorMessage = "AISETTINGS__POLL_INTERVAL_SECONDS must be a positive integer.")]
    public required int PollIntervalSeconds { get; init; }

    [ConfigurationKeyName("CLASSIFIER_MODEL")]
    public string ClassifierModel { get; init; } = "gpt-4o-mini";

    [ConfigurationKeyName("AGENT_MODEL")]
    public string AgentModel { get; init; } = "gpt-4o-mini";
}
