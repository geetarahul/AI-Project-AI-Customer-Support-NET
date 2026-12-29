using AISupportBot.Application.Common.Interfaces;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace AISupportBot.Infrastructure.Mongo;

public sealed class MongoSettingsHandler(IMongoClient client) : ISettingsHandler
{
    private readonly IMongoCollection<SettingBson> _collection = client.GetCollection<SettingBson>();

    public async Task<T> GetAsync<T>(string key, CancellationToken ct = default)
    {
        var doc = await _collection
            .Find(x => x.Key == key)
            .FirstOrDefaultAsync(ct);

        var value = doc?.Value
            ?? throw new KeyNotFoundException($"Setting '{key}' was not found in 'Settings' collection.");

        if (value is T direct)
        {
            return direct;
        }

        var wrapper = new BsonDocument("Value", value);
        return BsonSerializer.Deserialize<ValueWrapper<T>>(wrapper).Value;
    }

    public async Task SeedDefaultsAsync(CancellationToken ct = default)
    {
        // Creates the Settings collection (if missing) and ensures a unique index on Key
        await _collection.Indexes.CreateOneAsync(
            new CreateIndexModel<SettingBson>(
                Builders<SettingBson>.IndexKeys.Ascending(x => x.Key),
                new CreateIndexOptions { Unique = true }),
            cancellationToken: ct);

        var defaults = new (string Key, BsonValue Value)[]
        {
            ("InboxPolling:ProcessedLabel", "Bot/Processed"),
            ("InboxPolling:PollIntervalSeconds", 60),
            ("InboxPolling:MaxResults", 20),
            ("InboxPolling:MaxAgeDays", 0),
            ("InboxPolling:SpamLabelId", "SPAM"),
            ("InboxPolling:UnprocessedQueryTemplate", "is:unread -in:spam -label:\"{0}\""),
            ("InboxPolling:NoReplyTokens", new BsonArray
            {
                "noreply",
                "no-reply",
                "donotreply",
                "do-not-reply",
                "mailer-daemon",
                "postmaster"
            })
        };

        foreach (var (key, value) in defaults)
        {
            var update = Builders<SettingBson>.Update
                .SetOnInsert(x => x.Key, key)
                .SetOnInsert(x => x.Value, value);

            await _collection.UpdateOneAsync(
                filter: x => x.Key == key,
                update: update,
                options: new UpdateOptions { IsUpsert = true },
                cancellationToken: ct);
        }
    }

    [MongoCollection("AISupportBot", "Settings")]
    [BsonIgnoreExtraElements]
    private sealed class SettingBson
    {
        public required string Key { get; init; }
        public required BsonValue Value { get; init; }
    }

    private sealed class ValueWrapper<T>
    {
        public required T Value { get; init; }
    }
}
