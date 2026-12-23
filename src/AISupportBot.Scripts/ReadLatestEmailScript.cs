using Google.Apis.Gmail.v1.Data;

namespace AISupportBot.Scripts;

public static class ReadLatestEmailScript
{
    public static async Task<int> RunAsync(string[] args)
    {
        var envPath = args.Length > 0
            ? args[0]
            : Path.Combine("Src", "AISupportBot.API", ".env");

        using var gmail = ScriptHelpers.CreateGmailService(envPath);
        if (gmail is null)
        {
            return 1;
        }

        var listRequest = gmail.Users.Messages.List("me");
        listRequest.Q = "in:inbox";
        listRequest.MaxResults = 1;

        var listResponse = await listRequest.ExecuteAsync();
        var latest = listResponse.Messages?.FirstOrDefault();

        if (latest is null)
        {
            Console.WriteLine("No messages found in inbox.");
            return 0;
        }

        var message = await gmail.Users.Messages.Get("me", latest.Id).ExecuteAsync();
        var headers = message.Payload?.Headers ?? [];

        string GetHeader(string name) =>
            headers.FirstOrDefault(h => string.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase))?.Value ?? "(none)";

        Console.WriteLine($"MessageId : {message.Id}");
        Console.WriteLine($"ThreadId  : {message.ThreadId}");
        Console.WriteLine($"From      : {GetHeader("From")}");
        Console.WriteLine($"To        : {GetHeader("To")}");
        Console.WriteLine($"Date      : {GetHeader("Date")}");
        Console.WriteLine($"Subject   : {GetHeader("Subject")}");
        Console.WriteLine($"Labels    : {string.Join(", ", message.LabelIds ?? [])}");
        Console.WriteLine($"Snippet   : {message.Snippet}");
        Console.WriteLine("\n--- Body ---");
        Console.WriteLine(ExtractPlainTextBody(message.Payload) ?? message.Snippet ?? "(empty)");
        return 0;
    }

    private static string? ExtractPlainTextBody(MessagePart? part)
    {
        if (part is null)
        {
            return null;
        }

        if (string.Equals(part.MimeType, "text/plain", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrEmpty(part.Body?.Data))
        {
            return ScriptHelpers.Base64UrlDecode(part.Body.Data);
        }

        if (part.Parts is { Count: > 0 })
        {
            foreach (var subPart in part.Parts)
            {
                var found = ExtractPlainTextBody(subPart);
                if (found is not null)
                {
                    return found;
                }
            }
        }

        return !string.IsNullOrEmpty(part.Body?.Data) ? ScriptHelpers.Base64UrlDecode(part.Body.Data) : null;
    }
}
