namespace Nimbus.Domain.Repositories.Interfaces;

public interface IRepositoryManager
{
    IFileObjectRepository FileObject { get; }
    IOutboxMessageRepository OutboxMessage { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
