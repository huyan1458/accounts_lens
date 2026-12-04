# Database transactions

`ITransactionExecutor` groups multiple saves and repository operations into one
PostgreSQL transaction. `AddPersistence` registers it as Scoped. Repositories can stage changes on one shared context
and save once under EF Core’s implicit transaction. Use the executor for multiple
saves or immediate SQL writes. Avoid independently saving CRUD helpers in composed operations.

## Usage

Inject `ITransactionExecutor` into the application service that owns the use case.
Register the service that performs the database work as Scoped. The executor
resolves that service inside the transaction, using a new scope for every attempt.

```csharp
services.AddScoped<UserCreationWork>();
```

```csharp
using AccountsLens.Application.Events;
using AccountsLens.Application.Persistence.Models;
using AccountsLens.Application.Persistence.Repositories;
using AccountsLens.Application.Persistence.Transactions;
using AccountsLens.Application.Services;
using AccountsLens.Contracts;

public sealed record CreateUserCommand(Guid Id, string Email, string DisplayName, string PasswordHash);

public sealed class UserCreationService(ITransactionExecutor transactions)
{
    public Task<Guid> CreateAsync(CreateUserCommand command, CancellationToken cancellationToken = default)
    {
        return transactions.ExecuteAsync<UserCreationWork, Guid>(
            (work, token) => work.CreateAsync(command, token),
            cancellationToken: cancellationToken);
    }
}

public sealed class UserCreationWork(IRepository<UserEntity, Guid> users, IEventService events)
{
    public async Task<Guid> CreateAsync(CreateUserCommand command, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var user = new UserEntity
        {
            Id = command.Id,
            Email = command.Email.Trim().ToLowerInvariant(),
            DisplayName = command.DisplayName,
            PasswordHash = command.PasswordHash,
            Role = UserRole.PlatformAdmin,
            CreatedAt = now,
            UpdatedAt = now
        };
        await users.AddAsync(user, cancellationToken);
        await users.SaveChangesAsync(cancellationToken);
        await events.AuditAsync(AuditAction.UserCreated, AuditResourceType.User,
            user.Id.ToString(), EventResult.Success, cancellationToken: cancellationToken);
        return user.Id;
    }
}
```

The explicit repository save flushes SQL but does not commit the outer transaction.
The executor saves the remaining audit entry and commits both writes together.
Failures before commit roll back both writes. See `TransactionExecutorTests`
for PostgreSQL examples.

For operations without a return value, use `ExecuteAsync<TService>`. To choose
isolation, pass `isolationLevel: IsolationLevel.Serializable` from `System.Data`.
Supported levels are `ReadCommitted` (default), `RepeatableRead` and `Serializable`.

## Retry and scope rules

Standalone saves run once. Use the executor for retryable writes. In the example,
the caller supplies a stable ID, and every attempt creates a fresh entity. Keep
external effects outside the callback. If commit acknowledgement is lost, look
up the business ID before deciding whether to retry.

The approach follows EF Core's [transaction and execution-strategy guidance](https://learn.microsoft.com/en-us/ef/core/miscellaneous/connection-resiliency#execution-strategies-and-transactions).
The acceptance criteria are maintained in [the transaction spec](../specs/backend/transactions.md).
