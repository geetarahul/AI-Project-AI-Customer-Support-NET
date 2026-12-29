namespace AISupportBot.API.Features.InboxPolling;

public static class InboxPollingEndpoints
{
    public static IEndpointRouteBuilder MapInboxPollingEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/dev/inbox/poll", async (InboxPollingService pollingService, CancellationToken ct) =>
        {
            var processedCount = await pollingService.PollInboxAsync(ct);
            return Results.Ok(new { processedCount });
        });

        return app;
    }
}
