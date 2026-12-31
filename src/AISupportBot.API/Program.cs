using AISupportBot.API.AI;
using AISupportBot.API.Extensions;
using AISupportBot.API.Features.Health;
using AISupportBot.API.Features.InboxPolling;
using AISupportBot.API.Features.KnowledgeBase;
using AISupportBot.Infrastructure.Configuration;
using AISupportBot.Infrastructure.Gmail;
using AISupportBot.Infrastructure.Mongo;
using AISupportBot.Infrastructure.Mongo.Repositories;

// Load .env before CreateBuilder so __ keys flow into IConfiguration
DotEnvLoader.Load();

var builder = WebApplication.CreateBuilder(args);

// Register services
builder.Services.AddAppSettings();
builder.Services.AddGmailClient();
builder.Services.AddMongoPersistence();
builder.Services.AddAiServices();
builder.Services.AddSingleton<InboxPollingService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<InboxPollingService>());
builder.Services.AddHealthChecks();

await using var app = builder.Build();

// Ensure Settings collection exists with unique index on Key and default values seeded
var settingsHandler = app.Services.GetRequiredService<AISupportBot.Application.Common.Interfaces.ISettingsHandler>();
await settingsHandler.SeedDefaultsAsync();

// Ensure MongoDB collections and indexes exist for Events, Tickets, Messages, and KnowledgeBase
var schemaInitializer = app.Services.GetRequiredService<MongoSchemaInitializer>();
await schemaInitializer.EnsureIndexesAsync();

// Seed knowledge base markdown files into MongoDB on startup
await KnowledgeBaseSeeder.SeedAsync(
    app.Services.GetRequiredService<IKnowledgeBaseRepository>(),
    Path.Combine(app.Environment.ContentRootPath, "knowledge-base"),
    app.Logger);

// Map feature endpoints
app.MapHealthEndpoints();
if (app.Environment.IsDevelopment())
{
    app.MapInboxPollingEndpoints();
}

await app.RunAsync();
