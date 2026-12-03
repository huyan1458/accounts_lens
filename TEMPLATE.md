# Template boundaries

This repository is a platform starter. Keep platform capabilities together and
add product-specific behavior under a new feature folder.

## Keep by default

- API versioning, response envelopes, error handling, and OpenAPI in `AccountsLens.Application/Api` and `Endpoints`.
- Cookie Session authentication, CSRF Origin validation, Redis session storage, and authorization policies.
- Login endpoint rate limiting with a configurable fixed window and unified 429 responses.
- PostgreSQL/EF Core persistence, migrations, UTC/time conventions, and repositories.
- Redis cache and idempotency middleware.
- Health checks, structured Serilog logging, startup migrations, and development seeding.
- Shared C# contracts and the generated TypeScript contract files.

## Add business features

Create a feature folder with its endpoint mapping, application service, domain
types, persistence configuration, contracts, and behavior tests. Register the
feature from the application startup extensions and add a dedicated spec under
`specs/features/` when its behavior becomes part of the product contract.

## Clean-copy checklist

- Run `scripts/setup-template.ps1 -Name "Your Project" -Slug your-project`.
- Replace the placeholder database and Redis credentials through User Secrets or deployment secrets.
- Delete any unused platform module and regenerate the initial EF migration.
- Replace the welcome page with product branding and add a favicon if needed.
- Run both backend and frontend verification commands from the README.
- Confirm the template identity is gone from application namespaces, cookie/Redis/log prefixes and configuration. MSBuild `Project` elements and `--project` options must stay intact.
