using Microsoft.EntityFrameworkCore;
using Nimbus.Domain.Entities;
using Nimbus.Domain.Repositories.Interfaces;
using Nimbus.Infrastructure.Data;

namespace Nimbus.Infrastructure.Repositories;

public class OutboxMessageRepository : BaseRepository<OutboxMessage, Guid>, IOutboxMessageRepository
{
    public OutboxMessageRepository(IApplicationDbContext context) : base(context)
    {
    }

    public Task<List<OutboxMessage>> GetPendingAsync(int batchSize, int maxAttempts, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        return _dbSet
            .Where(x => x.ProcessedAt == null && x.Attempts < maxAttempts && x.NextAttemptAt <= now)
            .OrderBy(x => x.CreatedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }

    public Task<int> DeleteProcessedBeforeAsync(DateTime before, CancellationToken cancellationToken = default)
        => _dbSet
            .Where(x => x.ProcessedAt != null && x.ProcessedAt < before)
            .ExecuteDeleteAsync(cancellationToken);
}
