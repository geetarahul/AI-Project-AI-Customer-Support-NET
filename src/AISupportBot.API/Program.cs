using AISupportBot.API.Extensions;
using AISupportBot.API.Features.Health;
using AISupportBot.Infrastructure.Configuration;
using AISupportBot.Infrastructure.Gmail;

// Load .env before CreateBuilder so __ keys flow into IConfiguration
DotEnvLoader.Load();

var builder = WebApplication.CreateBuilder(args);

// Register services
builder.Services.AddAppSettings();
builder.Services.AddGmailClient();
builder.Services.AddHealthChecks();

await using var app = builder.Build();

// Map feature endpoints
app.MapHealthEndpoints();

await app.RunAsync();
