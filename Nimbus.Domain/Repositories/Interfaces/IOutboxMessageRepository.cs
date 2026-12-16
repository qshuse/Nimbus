using Nimbus.Domain.Entities;

namespace Nimbus.Domain.Repositories.Interfaces;

public interface IOutboxMessageRepository : IBaseRepository<OutboxMessage, Guid>
{
    Task<List<OutboxMessage>> GetPendingAsync(int batchSize, int maxAttempts, CancellationToken cancellationToken = default);

    Task<int> DeleteProcessedBeforeAsync(DateTime before, CancellationToken cancellationToken = default);
}
