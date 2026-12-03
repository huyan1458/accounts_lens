using System.Runtime.ExceptionServices;
using System.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using IsolationLevel = System.Data.IsolationLevel;

namespace AccountsLens.Application.Persistence.Transactions;

public sealed class EfTransactionExecutor(AccountsLensDbContext context, IServiceScopeFactory scopeFactory,
    ILogger<EfTransactionExecutor> logger) : ITransactionExecutor
{
    private static readonly AsyncLocal<bool> ExecutionActive = new();

    public Task ExecuteAsync<TService>(Func<TService, CancellationToken, Task> operation,
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken cancellationToken = default) where TService : notnull
    {
        ArgumentNullException.ThrowIfNull(operation);
        return ExecuteAsync<TService, bool>(async (service, token) =>
        {
            await operation(service, token);
            return true;
        }, isolationLevel, cancellationToken);
    }

    public async Task<TResult> ExecuteAsync<TService, TResult>(Func<TService, CancellationToken, Task<TResult>> operation,
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken cancellationToken = default) where TService : notnull
    {
        ArgumentNullException.ThrowIfNull(operation);
        cancellationToken.ThrowIfCancellationRequested();
        if (isolationLevel is not (IsolationLevel.ReadCommitted or IsolationLevel.RepeatableRead or
            IsolationLevel.Serializable))
        {
            throw new ArgumentOutOfRangeException(nameof(isolationLevel),
                "Use ReadCommitted, RepeatableRead or Serializable.");
        }
        if (ExecutionActive.Value || ExecutionStrategy.Current is not null ||
            System.Transactions.Transaction.Current is not null || context.Database.CurrentTransaction is not null ||
            context.Database.GetEnlistedTransaction() is not null)
        {
            throw new InvalidOperationException("The transaction executor must own the outermost transaction and retry boundary.");
        }
        if (context.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException("The caller context must not contain unsaved changes. Use the callback service's repositories.");
        }

        ExecutionActive.Value = true;
        try
        {
            var strategy = context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(operation,
                (_, callback, token) => ExecuteAttemptAsync(callback, isolationLevel, token),
                verifySucceeded: null, cancellationToken);
        }
        catch (CommitFailureException exception)
        {
            // 包装只用于阻止 EF 自动重试；对外保留原异常类型、对象和堆栈。
            exception.Failure.Throw();
            throw;
        }
        finally
        {
            ExecutionActive.Value = false;
        }
    }

    private async Task<TResult> ExecuteAttemptAsync<TService, TResult>(
        Func<TService, CancellationToken, Task<TResult>> operation, IsolationLevel isolationLevel,
        CancellationToken cancellationToken) where TService : notnull
    {
        var scope = scopeFactory.CreateAsyncScope();
        IDbContextTransaction? transaction = null;
        var commitStarted = false;
        try
        {
            var attemptContext = scope.ServiceProvider.GetRequiredService<AccountsLensDbContext>();
            transaction = await attemptContext.Database.BeginTransactionAsync(isolationLevel, cancellationToken);
            var service = scope.ServiceProvider.GetRequiredService<TService>();
            var result = await operation(service, cancellationToken);
            await attemptContext.SaveChangesAsync(cancellationToken);
            commitStarted = true;
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (Exception exception)
        {
            if (transaction is not null)
            {
                await TryCleanupAsync(() => transaction.RollbackAsync(CancellationToken.None), "rollback");
            }
            if (commitStarted)
            {
                // 丢失提交确认时可能已经落库，不能由通用组件再次执行写入。
                throw new CommitFailureException(exception);
            }
            throw;
        }
        finally
        {
            if (transaction is not null)
            {
                await TryCleanupAsync(() => transaction.DisposeAsync().AsTask(), "transaction disposal");
            }
            await TryCleanupAsync(() => scope.DisposeAsync().AsTask(), "scope disposal");
        }
    }

    private async Task TryCleanupAsync(Func<Task> cleanup, string action)
    {
        try
        {
            await cleanup();
        }
        catch (Exception exception)
        {
            // 不记录异常 Message/对象，避免清理诊断意外携带 SQL 或输入值。
            logger.LogWarning("Database transaction {CleanupAction} failed. ExceptionType={ExceptionType}; StackTrace={StackTrace}",
                action, exception.GetType().FullName, exception.StackTrace);
        }
    }

    private sealed class CommitFailureException(Exception exception) : Exception("Transaction commit failed.", exception)
    {
        public ExceptionDispatchInfo Failure { get; } = ExceptionDispatchInfo.Capture(exception);
    }
}
