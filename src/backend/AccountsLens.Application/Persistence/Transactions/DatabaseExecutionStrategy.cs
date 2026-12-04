using Microsoft.EntityFrameworkCore.Storage;
using Npgsql.EntityFrameworkCore.PostgreSQL;

namespace AccountsLens.Application.Persistence.Transactions;

// 单次保存可能已经提交。显式事务由外层执行器判断是否重试整个用例。
internal sealed class DatabaseExecutionStrategy(ExecutionStrategyDependencies dependencies,
    int retryCount, TimeSpan maxDelay)
    : NpgsqlRetryingExecutionStrategy(dependencies, retryCount, maxDelay, null)
{
    protected override bool ShouldRetryOn(Exception? exception) =>
        Dependencies.CurrentContext.Context is not AccountsLensDbContext { Saving: true } &&
        base.ShouldRetryOn(exception);
}
