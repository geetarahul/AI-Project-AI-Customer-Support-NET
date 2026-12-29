using AISupportBot.Infrastructure.Mongo.Documents;

namespace AISupportBot.Infrastructure.Mongo.Repositories;

public interface IMessageRepository
{
    Task<List<MessageDocument>> GetByTicketIdAsync(string ticketId, CancellationToken ct = default);
    Task UpsertAsync(MessageDocument message, CancellationToken ct = default);
}
