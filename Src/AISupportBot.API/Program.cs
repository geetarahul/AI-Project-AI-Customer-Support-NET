using AISupportBot.API.Features.Health;

var builder = WebApplication.CreateBuilder(args);

// Register services
builder.Services.AddHealthChecks();

await using var app = builder.Build();

// Map feature endpoints
app.MapHealthEndpoints();

await app.RunAsync();
