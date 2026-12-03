# Database transactions

`ITransactionExecutor` groups multiple saves and repository operations into one
PostgreSQL transaction. `AddPersistence` registers it as Scoped. A single
`SaveChangesAsync` already has EF Core's implicit transaction and does not need the
executor.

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
An exception or cancellation rolls back both. `TransactionExecutorTests` exercises
this pattern with real PostgreSQL and existing repositories/EventService; the
example is illustrative, not a new user-management endpoint.

For operations without a return value, use `ExecuteAsync<TService>`. To choose
isolation, pass `isolationLevel: IsolationLevel.Serializable` from `System.Data`.
Supported levels are `ReadCommitted` (default), `RepeatableRead` and `Serializable`.

## Retry and scope rules

- Pre-commit transient failures replay the complete callback using the configured
  EF/Npgsql execution strategy (`Database:MaxRetryCount` and
  `Database:MaxRetryDelaySeconds`). Each attempt gets fresh services, repositories
  and a DbContext. A retry count of zero permits one attempt only.
- Create request IDs and business identifiers before calling the executor. Build
  mutable entities inside the callback. Capture immutable input; use only the
  callback service's repositories for database work. Do not capture repositories,
  DbContexts or mutable entities from the caller's scope.
- The callback's service must be registered as Scoped. Return DTOs or scalar
  values; its service/context lifetime ends before the executor returns.
- Business/constraint exceptions and cancellation are not retried. Cleanup runs
  even when the request token is canceled. Cleanup errors are logged without
  exception messages and do not replace the original failure.
- Once commit begins, a failure is propagated without replay. A lost acknowledgement
  can mean the transaction was already committed: query by the stable business ID
  before deciding how to recover. This abstraction does not guarantee exactly-once
  execution or automatically recover an unknown commit outcome.
- Nested executor calls, external execution strategies, ambient `TransactionScope`,
  an existing or explicitly enlisted caller transaction and unsaved caller changes
  are rejected, including when retries are disabled. Compose
  multiple database services inside the same callback service instead.
- Redis, HTTP calls, email and file writes are not participants in a PostgreSQL
  transaction and must stay outside the retried callback. The current authentication
  service uses Redis sessions and retains its existing behavior. Reliable external
  delivery requires a separate design such as an Outbox.

The approach follows EF Core's [transaction and execution-strategy guidance](https://learn.microsoft.com/en-us/ef/core/miscellaneous/connection-resiliency#execution-strategies-and-transactions).
The acceptance criteria are maintained in `specs/backend/architecture.md`.
