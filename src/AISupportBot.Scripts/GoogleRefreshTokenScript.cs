using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;

namespace AISupportBot.Scripts;

public static class GoogleRefreshTokenScript
{
    private const string Scopes = "https://www.googleapis.com/auth/gmail.modify";
    private const string RedirectUri = "http://localhost:8080/";

    public static async Task<int> RunAsync(string[] args)
    {
        var credentialsPath = args.Length > 0
            ? args[0]
            : Path.Combine("Src", "AISupportBot.API", "credentials.json");

        if (!File.Exists(credentialsPath))
        {
            Console.Error.WriteLine($"credentials.json not found at: {Path.GetFullPath(credentialsPath)}");
            return 1;
        }

        using var credDoc = JsonDocument.Parse(await File.ReadAllTextAsync(credentialsPath));
        var root = credDoc.RootElement.TryGetProperty("installed", out var installed)
            ? installed
            : credDoc.RootElement.GetProperty("web");

        var clientId = root.GetProperty("client_id").GetString()
            ?? throw new InvalidOperationException("client_id missing in credentials.json");
        var clientSecret = root.GetProperty("client_secret").GetString()
            ?? throw new InvalidOperationException("client_secret missing in credentials.json");

        var state = Guid.NewGuid().ToString("N");
        var authUrl =
            "https://accounts.google.com/o/oauth2/v2/auth" +
            $"?client_id={Uri.EscapeDataString(clientId)}" +
            $"&redirect_uri={Uri.EscapeDataString(RedirectUri)}" +
            "&response_type=code" +
            $"&scope={Uri.EscapeDataString(Scopes)}" +
            "&access_type=offline" +
            "&prompt=consent" +
            $"&state={state}";

        using var listener = new HttpListener();
        listener.Prefixes.Add(RedirectUri);
        listener.Start();

        Console.WriteLine("Opening browser for Google OAuth consent...");
        Console.WriteLine($"If it does not open automatically, visit:\n{authUrl}\n");

        try
        {
            Process.Start(new ProcessStartInfo(authUrl) { UseShellExecute = true });
        }
        catch
        {
            // Open the printed URL manually
        }

        var context = await listener.GetContextAsync();
        var query = context.Request.QueryString;
        var code = query["code"];
        var returnedState = query["state"];
        var error = query["error"];

        var html = string.IsNullOrEmpty(error)
            ? "<html><body><h2>Authorization complete! You can close this tab.</h2></body></html>"
            : $"<html><body><h2>Authorization failed: {WebUtility.HtmlEncode(error)}</h2></body></html>";

        var buffer = Encoding.UTF8.GetBytes(html);
        context.Response.ContentType = "text/html";
        context.Response.ContentLength64 = buffer.Length;
        await context.Response.OutputStream.WriteAsync(buffer);
        context.Response.Close();
        listener.Stop();

        if (!string.IsNullOrEmpty(error))
        {
            Console.Error.WriteLine($"OAuth error: {error}");
            return 1;
        }

        if (returnedState != state || string.IsNullOrEmpty(code))
        {
            Console.Error.WriteLine("Invalid OAuth state or missing authorization code.");
            return 1;
        }

        using var http = new HttpClient();
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["code"] = code,
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret,
            ["redirect_uri"] = RedirectUri,
            ["grant_type"] = "authorization_code"
        });

        var response = await http.PostAsync("https://oauth2.googleapis.com/token", content);
        var body = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            Console.Error.WriteLine($"Token exchange failed ({(int)response.StatusCode}): {body}");
            return 1;
        }

        using var tokenDoc = JsonDocument.Parse(body);
        if (!tokenDoc.RootElement.TryGetProperty("refresh_token", out var refreshTokenProp))
        {
            Console.Error.WriteLine("No refresh_token returned. Revoke app access in your Google Account and retry.");
            return 1;
        }

        Console.WriteLine("\nSuccess! Copy this line into your local .env file:");
        Console.WriteLine($"GOOGLESETTINGS__GOOGLE_REFRESH_TOKEN={refreshTokenProp.GetString()}");
        return 0;
    }
}
