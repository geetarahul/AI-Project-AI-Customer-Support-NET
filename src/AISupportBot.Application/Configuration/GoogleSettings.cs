using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace AISupportBot.Application.Configuration;

public sealed record GoogleSettings
{
    public const string SectionName = "GOOGLESETTINGS";

    [ConfigurationKeyName("GOOGLE_CLIENT_ID")]
    [Required(ErrorMessage = "GOOGLESETTINGS__GOOGLE_CLIENT_ID is required.")]
    public required string GoogleClientId { get; init; }

    [ConfigurationKeyName("GOOGLE_CLIENT_SECRET")]
    [Required(ErrorMessage = "GOOGLESETTINGS__GOOGLE_CLIENT_SECRET is required.")]
    public required string GoogleClientSecret { get; init; }

    [ConfigurationKeyName("GOOGLE_REFRESH_TOKEN")]
    [Required(ErrorMessage = "GOOGLESETTINGS__GOOGLE_REFRESH_TOKEN is required.")]
    public required string GoogleRefreshToken { get; init; }
}
