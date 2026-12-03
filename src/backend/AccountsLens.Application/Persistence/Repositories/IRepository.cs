using System.Linq.Expressions;

namespace AccountsLens.Application.Persistence.Repositories;

/// <summary>
/// 泛型仓储，TKey 为实体的单一主键类型（联合主键实体不适用）。
/// 内部通过 <see cref="Microsoft.EntityFrameworkCore.DbContext.Set{TEntity}"/> 解析实体集，
/// 因此实体无需在 <see cref="AccountsLensDbContext"/> 上声明 DbSet 属性，
/// 但必须提供 IEntityTypeConfiguration&lt;T&gt; 以纳入 EF 模型。
/// 查询统一使用表达式参数，不向调用方暴露 IQueryable；
/// PageAsync 和投影 ListAsync 为只读查询，默认 AsNoTracking；
/// 仓储方法不自动提交，SaveChangesAsync 由 Application Service 在事务边界处调用。
/// </summary>
public interface IRepository<TEntity, TKey>
    where TEntity : class
    where TKey : notnull
{
    Task<TEntity?> FindAsync(TKey id, CancellationToken cancellationToken = default);

    Task<TEntity?> FirstOrDefaultAsync(Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default);

    Task<List<TEntity>> ListAsync(CancellationToken cancellationToken = default);

    Task<List<TEntity>> ListAsync(Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 投影查询，SQL 层只 SELECT selector 需要的列，结果不追踪。
    /// </summary>
    Task<List<TResult>> ListAsync<TResult>(Expression<Func<TEntity, TResult>> selector,
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 分页查询，结果不追踪。orderBy 为排序键（单列），page 和 pageSize 从 1 开始。
    /// </summary>
    Task<PagedResult<TEntity>> PageAsync<TOrderKey>(
        Expression<Func<TEntity, bool>>? predicate,
        Expression<Func<TEntity, TOrderKey>> orderBy,
        bool descending = false,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    Task<bool> AnyAsync(Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken cancellationToken = default);

    Task AddAsync(TEntity entity, CancellationToken cancellationToken = default);

    Task AddRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken = default);

    void Update(TEntity entity);

    void Remove(TEntity entity);

    /// <summary>
    /// 按谓词批量删除，立即执行 SQL，不经过 SaveChanges，也不同步变更追踪器中已加载的实体。
    /// </summary>
    Task<int> ExecuteDeleteAsync(Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
