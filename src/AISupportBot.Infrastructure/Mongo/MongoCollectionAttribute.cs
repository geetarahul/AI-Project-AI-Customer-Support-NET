namespace AISupportBot.Infrastructure.Mongo;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class MongoCollectionAttribute(string databaseName, string collectionName) : Attribute
{
    public string DatabaseName { get; } = databaseName;
    public string CollectionName { get; } = collectionName;
}
