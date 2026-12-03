using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace AccountsLens.Application.Persistence.Repositories;

public class EfRepository<TEntity, TKey>(AccountsLensDbContext context) : IRepository<TEntity, TKey>
    where TEntity : class
    where TKey : notnull
{
    private DbSet<TEntity> Set => context.Set<TEntity>();

    public async Task<TEntity?> FindAsync(TKey id, CancellationToken cancellationToken = default)
    {
        return await Set.FindAsync([id], cancellationToken);
    }

    public Task<TEntity?> FirstOrDefaultAsync(Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        return Set.FirstOrDefaultAsync(predicate, cancellationToken);
    }

    public Task<List<TEntity>> ListAsync(CancellationToken cancellationToken = default)
    {
        return Set.ToListAsync(cancellationToken);
    }

    public Task<List<TEntity>> ListAsync(Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        return Set.Where(predicate).ToListAsync(cancellationToken);
    }

    public Task<List<TResult>> ListAsync<TResult>(Expression<Func<TEntity, TResult>> selector,
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<TEntity> query = Set.AsNoTracking();
        if (predicate is not null)
        {
            query = query.Where(predicate);
        }

        return query.Select(selector).ToListAsync(cancellationToken);
    }

    public async Task<PagedResult<TEntity>> PageAsync<TOrderKey>(
        Expression<Func<TEntity, bool>>? predicate,
        Expression<Func<TEntity, TOrderKey>> orderBy,
        bool descending = false,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(page);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);

        var query = Set.AsNoTracking();
        if (predicate is not null)
        {
            query = query.Where(predicate);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        query = descending ? query.OrderByDescending(orderBy) : query.OrderBy(orderBy);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<TEntity>(items, page, pageSize, totalCount);
    }

    public Task<bool> AnyAsync(Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        return Set.AnyAsync(predicate, cancellationToken);
    }

    public Task<int> CountAsync(Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken cancellationToken = default)
    {
        return predicate is null
            ? Set.CountAsync(cancellationToken)
            : Set.CountAsync(predicate, cancellationToken);
    }

    public async Task AddAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        await Set.AddAsync(entity, cancellationToken);
    }

    public async Task AddRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken = default)
    {
        await Set.AddRangeAsync(entities, cancellationToken);
    }

    public void Update(TEntity entity)
    {
        Set.Update(entity);
    }

    public void Remove(TEntity entity)
    {
        Set.Remove(entity);
    }

    public Task<int> ExecuteDeleteAsync(Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        return Set.Where(predicate).ExecuteDeleteAsync(cancellationToken);
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return context.SaveChangesAsync(cancellationToken);
    }
}
