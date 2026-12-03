using System.Linq.Expressions;
using AccountsLens.Application.Persistence.Repositories;

namespace AccountsLens.Application.Services;

/// <summary>
/// 应用服务基接口，为实体提供通用 CRUD 用例，TKey 为实体的单一主键类型。
/// 写方法（Create/Update/Delete）各自构成一个事务边界，方法完成即提交。
/// 跨仓储的单次保存用例在方法末尾统一提交；多次保存使用
/// <see cref="AccountsLens.Application.Persistence.Transactions.ITransactionExecutor"/> 编排，
/// 事务回调内这些写方法只保存 SQL，由外层执行器统一提交事务。
/// </summary>
public interface IServiceBase<TEntity, TKey>
    where TEntity : class
    where TKey : notnull
{
    Task<TEntity?> GetByIdAsync(TKey id, CancellationToken cancellationToken = default);

    Task<TEntity?> FirstOrDefaultAsync(Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default);

    Task<List<TEntity>> ListAsync(Expression<Func<TEntity, bool>>? predicate = null,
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

    /// <summary>
    /// 新增实体并提交，返回已持久化的实体。
    /// </summary>
    Task<TEntity> CreateAsync(TEntity entity, CancellationToken cancellationToken = default);

    /// <summary>
    /// 更新实体并提交。
    /// </summary>
    Task UpdateAsync(TEntity entity, CancellationToken cancellationToken = default);

    /// <summary>
    /// 按主键删除并提交；实体不存在时返回 false，不视为异常。
    /// </summary>
    Task<bool> DeleteAsync(TKey id, CancellationToken cancellationToken = default);
}
