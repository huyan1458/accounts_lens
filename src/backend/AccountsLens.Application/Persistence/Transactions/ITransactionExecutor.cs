using System.Data;

namespace AccountsLens.Application.Persistence.Transactions;

/// <summary>
/// 显式数据库事务边界。每次重试重新解析 TService；回调仅使用传入服务的仓储。
/// 回调必须可重放且不包含外部副作用，提交开始后的故障不会自动重试。
/// </summary>
public interface ITransactionExecutor
{
    Task ExecuteAsync<TService>(Func<TService, CancellationToken, Task> operation,
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken cancellationToken = default) where TService : notnull;

    Task<TResult> ExecuteAsync<TService, TResult>(Func<TService, CancellationToken, Task<TResult>> operation,
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken cancellationToken = default) where TService : notnull;
}
