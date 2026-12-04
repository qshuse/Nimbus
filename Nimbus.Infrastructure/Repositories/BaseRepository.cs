using System.Linq.Expressions;
using Nimbus.Domain.Entities;
using Nimbus.Domain.Repositories.Interfaces;
using Nimbus.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Nimbus.Infrastructure.Repositories;

public class BaseRepository<T, TKey> : IBaseRepository<T, TKey> where T : BaseEntity
{
    protected readonly IApplicationDbContext _context;
    protected readonly DbSet<T> _dbSet;

    public BaseRepository(IApplicationDbContext context)
    {
        _context = context;
        _dbSet = context.Set<T>();
    }

    public virtual async Task<T?> GetByIdAsync(TKey id, CancellationToken cancellationToken = default)
        => await _dbSet.FindAsync([id], cancellationToken);

    public virtual Task<List<T>> GetAllAsync(CancellationToken cancellationToken = default)
        => _dbSet.AsNoTracking().ToListAsync(cancellationToken);

    public virtual IQueryable<T> Find(Expression<Func<T, bool>> expression, bool trackChanges = false)
        => trackChanges
            ? _dbSet.Where(expression)
            : _dbSet.AsNoTracking().Where(expression);

    public virtual IQueryable<T> Get(Expression<Func<T, bool>>? where = null, params Expression<Func<T, object>>[] includes)
    {
        IQueryable<T> query = _dbSet.AsNoTracking();

        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        if (where is not null)
        {
            query = query.Where(where);
        }

        return query;
    }

    public virtual async Task<(List<T> Items, long TotalCount)> GetPagedAsync(
        int pageNumber,
        int pageSize,
        Expression<Func<T, bool>>? filter = null,
        CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 10;

        IQueryable<T> query = _dbSet.AsNoTracking();
        if (filter is not null)
        {
            query = query.Where(filter);
        }

        var totalCount = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public virtual Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
        => _dbSet.AnyAsync(predicate, cancellationToken);

    public virtual Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default)
        => predicate is null
            ? _dbSet.CountAsync(cancellationToken)
            : _dbSet.CountAsync(predicate, cancellationToken);

    public virtual async Task AddAsync(T entity, CancellationToken cancellationToken = default)
        => await _dbSet.AddAsync(entity, cancellationToken);

    public virtual Task AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
        => _dbSet.AddRangeAsync(entities, cancellationToken);

    public virtual void Update(T entity) => _dbSet.Update(entity);

    public virtual void Remove(T entity) => _dbSet.Remove(entity);

    public virtual void RemoveRange(IEnumerable<T> entities) => _dbSet.RemoveRange(entities);
}
