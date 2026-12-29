using System.Reflection;
using AISupportBot.Application.Common.Interfaces;
using AISupportBot.Application.Configuration;
using AISupportBot.Infrastructure.Mongo.Repositories;
using AISupportBot.Infrastructure.Mongo.Repositories.Internals;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace AISupportBot.Infrastructure.Mongo;

public static class MongoExtensions
{
    public static IServiceCollection AddMongoPersistence(this IServiceCollection services)
    {
        services.AddSingleton<IMongoClient>(sp =>
        {
            var settings = sp.GetRequiredService<IOptions<MongoSettings>>().Value;
            return new MongoClient(settings.DatabaseUrl);
        });

        services.AddSingleton<ISettingsHandler, MongoSettingsHandler>();
        services.AddSingleton<MongoSchemaInitializer>();
        services.AddSingleton<IEventRepository, EventRepository>();
        services.AddSingleton<ITicketRepository, TicketRepository>();
        services.AddSingleton<IMessageRepository, MessageRepository>();
        services.AddSingleton<IKnowledgeBaseRepository, KnowledgeBaseRepository>();

        return services;
    }

    public static IMongoCollection<T> GetCollection<T>(this IMongoClient client)
    {
        var attr = typeof(T).GetCustomAttribute<MongoCollectionAttribute>()
            ?? throw new InvalidOperationException($"{typeof(T).Name} is missing [MongoCollection].");

        return client.GetDatabase(attr.DatabaseName).GetCollection<T>(attr.CollectionName);
    }
}
