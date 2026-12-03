# Backend Foundations Implementation Plan

**Goal:** Add reusable asynchronous validation, safe exception mapping and explicitly trusted proxy forwarding to the independent backend template.

**Architecture:** Scoped FluentValidation validators run through an opt-in Minimal API endpoint filter. The existing exception boundary converts validation, request binding and persistence failures to the API envelope. ASP.NET Core forwarded headers run before request logging, Origin checks and IP rate limiting, using validated configuration.

**Spec:** `specs/backend/architecture.md`, `specs/backend/api-design.md`, `specs/backend/infrastructure.md`, `specs/backend/logging-security.md`.

## Constraints

- Work only in `D:\work-codes\project-template`; retain .NET 10 and PostgreSQL 17+.
- Use four-space C# indentation, nullable annotations and file-scoped namespaces.
- Do not expose input values, SQL details or exception messages in infrastructure error responses.
- Generate frontend error codes from `Project.Contracts` when the public enum changes.

## 1. Asynchronous validation

- [x] Add HTTP regression tests in `RequestValidationTests.cs`: invalid/missing login fields return 400 with `details.errors.email/password`, valid credentials still log in, malformed JSON uses the envelope, and validation does not write login security events.
- [x] Run `dotnet test src/backend/Project.slnx --filter FullyQualifiedName~RequestValidationTests`; observe missing field details / unwrapped binding errors.
- [x] Add `FluentValidation.DependencyInjectionExtensions` 12.1.1, `Validation/LoginRequestValidator.cs`, `Validation/RequestValidationFilter.cs`, and `Extensions/ValidationServiceCollectionExtensions.cs`. Register scoped validators and call `ValidateAsync` with `RequestAborted` through `.WithRequestValidation<T>()`.
- [x] Replace the hand-written login validation, register validation in Program and AuthTestHost, and map `ValidationException` / `BadHttpRequestException` centrally.
- [x] Re-run validation and authentication tests. Record the request validation contract and acceptance criteria in architecture/API specs.

## 2. Exception mapping

- [x] Add `ApiExceptionMiddlewareTests.cs`: unique/FK/concurrency failures become safe 409 envelopes; unknown failures remain safe 500; aborted requests are not written or logged as server failures; already-started responses propagate failures.
- [x] Run `dotnet test src/backend/Project.slnx --filter FullyQualifiedName~ApiExceptionMiddlewareTests`; observe existing 500 responses / writes on cancellation.
- [x] Extend `ApiExceptionMiddleware` and `ErrorCode` with `DataConflict`, `ReferenceConflict`, `ConcurrencyConflict`. Match only PostgreSQL unique/FK SQLSTATEs, retain business exception behavior and hide persistence diagnostics. Handle aborted cancellation separately from server cancellation.
- [x] Exercise a real PostgreSQL unique/FK failure through the exception boundary using isolated temporary tables/database. Regenerate enum contracts, update API/logging specs, and run the affected tests.

## 3. Trusted reverse proxy

- [x] Add `ReverseProxyTests.cs`: trusted forwarded IPs receive separate login quotas, unknown/disabled proxies cannot change quotas or scheme, hop limits ignore spoofed leftmost entries, configured CIDRs work, and invalid/empty enabled trust settings fail startup.
- [x] Run `dotnet test src/backend/Project.slnx --filter FullyQualifiedName~ReverseProxyTests`; observe shared trusted-client quotas and accepted invalid configuration.
- [x] Add `Options/ReverseProxyOptions.cs` and `Extensions/ReverseProxyServiceCollectionExtensions.cs`. Default disabled; require explicit IPs/CIDRs when enabled; allow 1–10 forwarded hops; accept only X-Forwarded-For/Proto and preserve Host.
- [x] Register/use forwarded headers before logging, Origin checks, authentication and limiting. Update configuration examples, deployment docs, infrastructure/API/template specs and test host.
- [x] Re-run proxy tests and auth/idempotency regression tests.

## Final verification

- [x] Run both builds, backend tests with isolated PostgreSQL/Redis, frontend lint and contract checks; run frontend request tests affected by enum generation.
- [x] Run template rename regression and whitespace/artifact checks.
- [x] Review all changes against specs and report configuration required for proxy deployments.

## Verification results (2026-10-12)

- Backend build: zero warnings and zero errors; full suite: 145 passed, 0 failed, 0 skipped with isolated PostgreSQL 17 and Redis.
- Production process integration: validation envelopes, independent forwarded-client quotas, readiness and disabled OpenAPI verified through ApplicationProcess.
- Frontend: 64 tests passed; build, lint, format and contract synchronization passed. Existing 698 KB bundle warning remains.
- Template rename regression, whitespace/artifact/identity checks passed; independent read-only review found no blocking issues.
