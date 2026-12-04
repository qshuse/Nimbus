using Nimbus.Domain.Repositories.Interfaces;
using Nimbus.Infrastructure.Data;

namespace Nimbus.Infrastructure.Repositories;

public class RepositoryManager : IRepositoryManager
{
    private readonly IApplicationDbContext _context;
    private readonly Lazy<IFileObjectRepository> _fileObjectRepository;
    private readonly Lazy<IOutboxMessageRepository> _outboxMessageRepository;

    public RepositoryManager(IApplicationDbContext context)
    {
        _context = context;
        _fileObjectRepository = new Lazy<IFileObjectRepository>(() => new FileObjectRepository(context));
        _outboxMessageRepository = new Lazy<IOutboxMessageRepository>(() => new OutboxMessageRepository(context));
    }

    public IFileObjectRepository FileObject => _fileObjectRepository.Value;
    public IOutboxMessageRepository OutboxMessage => _outboxMessageRepository.Value;

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        => _context.SaveChangesAsync(cancellationToken);
}
