namespace AISupportBot.Application.Common.Interfaces;

public interface ISettingsHandler
{
    Task<T> GetAsync<T>(string key, CancellationToken ct = default);
    Task SeedDefaultsAsync(CancellationToken ct = default);
}
