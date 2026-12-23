using System.ComponentModel.DataAnnotations;

namespace AISupportBot.Application.Configuration;

public sealed record DashboardSettings
{
    public const string SectionName = "DASHBOARDSETTINGS";

    [Required(ErrorMessage = "DASHBOARDSETTINGS__USERNAME is required.")]
    public required string Username { get; init; }

    [Required(ErrorMessage = "DASHBOARDSETTINGS__PASSWORD is required.")]
    public required string Password { get; init; }
}
