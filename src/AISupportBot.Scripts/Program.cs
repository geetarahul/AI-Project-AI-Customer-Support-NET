using AISupportBot.Scripts;

if (args.Length == 0)
{
    Console.WriteLine("Available scripts:");
    Console.WriteLine("  google-token [path-to-credentials.json]   Get a Google OAuth refresh token");
    Console.WriteLine("  test-gmail   [path-to-.env]               Verify Gmail API connectivity");
    Console.WriteLine("  latest-email [path-to-.env]               Read the latest email in inbox");
    Console.WriteLine("  ai-decide    [question] [path-to-.env]    Run AI decision pipeline without Gmail");
    return 0;
}

var command = args[0].ToLowerInvariant();
var scriptArgs = args[1..];

return command switch
{
    "google-token" => await GoogleRefreshTokenScript.RunAsync(scriptArgs),
    "test-gmail"   => await TestGmailClientScript.RunAsync(scriptArgs),
    "latest-email" => await ReadLatestEmailScript.RunAsync(scriptArgs),
    "ai-decide"    => await AiPlaygroundScript.RunAsync(scriptArgs),
    _ => UnknownCommand(command)
};

static int UnknownCommand(string command)
{
    Console.Error.WriteLine($"Unknown script: {command}");
    return 1;
}
