namespace AISupportBot.Scripts;

public static class TestGmailClientScript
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

        Console.WriteLine("Connecting to Gmail API...");

        var labelsResponse = await gmail.Users.Labels.List("me").ExecuteAsync();
        var labels = labelsResponse.Labels ?? [];
        Console.WriteLine($"OK - Found {labels.Count} labels.");
        foreach (var label in labels.Take(10))
        {
            Console.WriteLine($"  - {label.Name} ({label.Id})");
        }

        var messagesRequest = gmail.Users.Messages.List("me");
        messagesRequest.Q = "is:unread";
        messagesRequest.MaxResults = 5;
        var messagesResponse = await messagesRequest.ExecuteAsync();
        var messages = messagesResponse.Messages ?? [];
        Console.WriteLine($"OK - Found {messages.Count} unread message(s) (showing up to 5).");
        foreach (var msg in messages)
        {
            Console.WriteLine($"  - MessageId: {msg.Id}");
        }

        Console.WriteLine("GmailClient smoke test passed!");
        return 0;
    }
}
