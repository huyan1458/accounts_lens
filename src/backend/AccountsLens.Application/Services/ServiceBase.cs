using System.Linq.Expressions;
using AccountsLens.Application.Persistence.Repositories;

namespace AccountsLens.Application.Services;

/// <summary>
/// <see cref="IServiceBase{TEntity, TKey}"/> 的默认实现，注入对应实体的仓储。
/// 以开放泛型注册，简单场景可直接解析 IServiceBase&lt;TEntity, TKey&gt; 使用；
/// 有业务用例的实体应派生自己的 Service，通过 <see cref="Repository"/> 组合用例，
/// 单次保存的用例在末尾调用 <see cref="SaveChangesAsync"/>；多次保存需通过
/// <see cref="AccountsLens.Application.Persistence.Transactions.ITransactionExecutor"/> 在事务回调服务中编排。
/// </summary>
public class ServiceBase<TEntity, TKey>(IRepository<TEntity, TKey> repository)
    : IServiceBase<TEntity, TKey>
    where TEntity : class
    where TKey : notnull
{
    protected IRepository<TEntity, TKey> Repository { get; } = repository;

    public Task<TEntity?> GetByIdAsync(TKey id, CancellationToken cancellationToken = default)
    {
        return Repository.FindAsync(id, cancellationToken);
    }

    public Task<TEntity?> FirstOrDefaultAsync(Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        return Repository.FirstOrDefaultAsync(predicate, cancellationToken);
    }

    public Task<List<TEntity>> ListAsync(Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken cancellationToken = default)
    {
        return predicate is null
            ? Repository.ListAsync(cancellationToken)
            : Repository.ListAsync(predicate, cancellationToken);
    }

    public Task<PagedResult<TEntity>> PageAsync<TOrderKey>(
        Expression<Func<TEntity, bool>>? predicate,
        Expression<Func<TEntity, TOrderKey>> orderBy,
        bool descending = false,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Repository.PageAsync(predicate, orderBy, descending, page, pageSize, cancellationToken);
    }

    public Task<bool> AnyAsync(Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        return Repository.AnyAsync(predicate, cancellationToken);
    }

    public Task<int> CountAsync(Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken cancellationToken = default)
    {
        return Repository.CountAsync(predicate, cancellationToken);
    }

    public async Task<TEntity> CreateAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        await Repository.AddAsync(entity, cancellationToken);
        await Repository.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public async Task UpdateAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        Repository.Update(entity);
        await Repository.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(TKey id, CancellationToken cancellationToken = default)
    {
        var entity = await Repository.FindAsync(id, cancellationToken);
        if (entity is null)
        {
            return false;
        }

        Repository.Remove(entity);
        await Repository.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// 提交当前上下文中的全部变更，供派生类的业务用例方法在事务边界末尾调用。
    /// </summary>
    protected Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return Repository.SaveChangesAsync(cancellationToken);
    }
}
