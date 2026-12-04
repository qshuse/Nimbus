using Nimbus.Domain.Dtos.Files;
using Nimbus.Domain.Entities;
using Nimbus.Domain.Enums;
using Nimbus.Domain.Repositories.Interfaces;
using Nimbus.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Nimbus.Infrastructure.Repositories;

public class FileObjectRepository : BaseRepository<FileObject, Guid>, IFileObjectRepository
{
    public FileObjectRepository(IApplicationDbContext context) : base(context)
    {
    }

    public async Task<(List<FileObject> Items, long TotalCount)> SearchAsync(
        FileSearchRequest request,
        CancellationToken cancellationToken = default)
    {
        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize is < 1 or > 200 ? 20 : request.PageSize;

        IQueryable<FileObject> query = _dbSet.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var pattern = $"%{request.Keyword.Trim()}%";
            query = query.Where(x => EF.Functions.ILike(x.FileName, pattern));
        }

        if (request.Status is not null)
            query = query.Where(x => x.Status == request.Status);

        if (!string.IsNullOrWhiteSpace(request.RefName))
            query = query.Where(x => x.RefName == request.RefName.Trim());

        if (!string.IsNullOrWhiteSpace(request.RefKey))
            query = query.Where(x => x.RefKey == request.RefKey.Trim());

        var totalCount = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<List<FileObject>> GetByRefAsync(string refName, string refKey, CancellationToken cancellationToken = default)
        => _dbSet.AsNoTracking()
            .Where(x => x.RefName == refName && x.RefKey == refKey && x.Status == FileStatus.Completed)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync(cancellationToken);
}
