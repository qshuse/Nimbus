using System.Linq.Expressions;
using Nimbus.Domain.Entities;

namespace Nimbus.Domain.Repositories.Interfaces;

public interface IBaseRepository<T, TKey> where T : BaseEntity
{
    Task<T?> GetByIdAsync(TKey id, CancellationToken cancellationToken = default);
    Task<List<T>> GetAllAsync(CancellationToken cancellationToken = default);
    IQueryable<T> Find(Expression<Func<T, bool>> expression, bool trackChanges = false);
    IQueryable<T> Get(Expression<Func<T, bool>>? where = null, params Expression<Func<T, object>>[] includes);
    Task<(List<T> Items, long TotalCount)> GetPagedAsync(
        int pageNumber,
        int pageSize,
        Expression<Func<T, bool>>? filter = null,
        CancellationToken cancellationToken = default);
    Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);
    Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default);

    Task AddAsync(T entity, CancellationToken cancellationToken = default);
    Task AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default);
    void Update(T entity);
    void Remove(T entity);
    void RemoveRange(IEnumerable<T> entities);
}
