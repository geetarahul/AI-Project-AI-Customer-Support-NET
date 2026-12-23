using AISupportBot.Application.Common.Interfaces;
using AISupportBot.Application.Configuration;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Gmail.v1;
using Google.Apis.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AISupportBot.Infrastructure.Gmail;

public static class GmailExtensions
{
    public static IServiceCollection AddGmailClient(this IServiceCollection services)
    {
        services.AddSingleton(sp =>
        {
            var settings = sp.GetRequiredService<IOptions<GoogleSettings>>().Value;

            var flow = new GoogleAuthorizationCodeFlow(new GoogleAuthorizationCodeFlow.Initializer
            {
                ClientSecrets = new ClientSecrets
                {
                    ClientId = settings.GoogleClientId,
                    ClientSecret = settings.GoogleClientSecret
                },
                Scopes = [GmailService.Scope.GmailModify]
            });

            var token = new TokenResponse
            {
                RefreshToken = settings.GoogleRefreshToken
            };

            var credential = new UserCredential(flow, "user", token);

            return new GmailService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = "AISupportBot"
            });
        });
        services.AddScoped<IGmailClient, GmailClient>();

        return services;
    }
}
