# Template boundaries

Accounts Lens extends the platform starter with the [account vault](specs/features/vault.md).

## Keep by default

- API versioning, response envelopes, error handling, and OpenAPI in `AccountsLens.Application/Api` and `Endpoints`.
- Cookie Session authentication, CSRF Origin validation, Redis session storage, and authorization policies.
- Login endpoint rate limiting with a configurable fixed window and unified 429 responses.
- PostgreSQL/EF Core persistence, migrations, UTC/time conventions, and repositories.
- Redis cache and idempotency middleware.
- Health checks, structured Serilog logging, startup migrations, and development seeding.
- Shared C# contracts and the generated TypeScript contract files.

## Add business features

Follow the [backend architecture](specs/backend/architecture.md) for directory
placement, dependencies, and transaction boundaries. Register services and
routes through the startup extensions. Document business behavior under
`specs/features/` and register the spec in [the index](specs/README.md).

## Template updates

Use the upstream revision in [README.md](README.md) as the comparison base.
Apply the initialization script only to clean upstream copies. Merge changes
against the existing project and follow the [validation rules](specs/validation.md).
