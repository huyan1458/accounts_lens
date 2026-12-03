# Database Transaction Executor Implementation Plan

**Goal:** Provide an explicit atomic boundary for use cases with multiple repository saves.

**Architecture:** `ITransactionExecutor` resolves a scoped business service inside a new DI scope for each attempt, sharing that scope's `ProjectDbContext` across repositories. EF's configured execution strategy retries pre-commit transient failures. Once commit begins, failures propagate without replay because the commit outcome may be unknown.

**Spec:** `specs/backend/architecture.md` transaction section; database settings in `specs/backend/infrastructure.md`.

## Tasks

- [x] Define `Persistence/Transactions/ITransactionExecutor.cs` with async void/result callback overloads and optional isolation level/cancellation token; add a compile-only implementation scaffold and Scoped registration in `AddPersistence`.
- [x] Add PostgreSQL behavior tests in `TransactionExecutorTests.cs`: multiple saves across repositories commit together; body/final-save/cancellation failures roll back; pre-commit retries recreate service/context; retries exhaust at configured limit; commit failures are never replayed; nested/ambient/existing/pending caller contexts are rejected; isolation level reaches PostgreSQL.
- [x] Run `dotnet test src/backend/Project.slnx --filter FullyQualifiedName~TransactionExecutorTests` with isolated `PROJECT_TEST_POSTGRES`, confirming failure due to the missing executor behavior.
- [x] Implement `EfTransactionExecutor`: validate boundary and arguments, execute a fresh scoped attempt, automatically save remaining changes, commit, and safely roll back/dispose on failure. Preserve primary exceptions when cleanup fails. Prevent replays once commit starts.
- [x] Run transaction tests and existing persistence/auth/idempotency tests. No test uses EF InMemory to claim transaction correctness.
- [x] Update architecture acceptance criteria, infrastructure references, template scope, ServiceBase XML comments and `docs/transactions.md` with compile-checked usage and retry constraints. Existing auth/Redis operations retain their existing boundary.
- [x] Run complete backend tests with PostgreSQL/Redis, both builds, frontend lint, whitespace/rename checks and independent code review. Clean up only task-owned Docker resources.

## Verification results (2026-10-12)

- Observed RED against the compile-only scaffold, then GREEN against the implemented executor.
- Transaction tests: 17 passed with real PostgreSQL, including explicitly enlisted transactions with retries disabled and disposal-failure cases.
- Full backend suite: 162 passed, 0 failed, 0 skipped with PostgreSQL 17 and Redis. Build: 0 warnings, 0 errors.
- Frontend build and lint passed; existing 698 KB bundle warning remains. Frontend source was unchanged in this transaction task.
- Template rename regression and whitespace/artifact checks passed. Independent review's enlisted-transaction finding was reproduced, fixed and regression-tested.
