using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace AISupportBot.Application.Configuration;

public sealed record MongoSettings
{
    public const string SectionName = "MONGOSETTINGS";

    [ConfigurationKeyName("DATABASE_URL")]
    [Required(ErrorMessage = "MONGOSETTINGS__DATABASE_URL is required.")]
    public required string DatabaseUrl { get; init; }
}
