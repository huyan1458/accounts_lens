# Repository Guidelines

This file is the operating manual for working in this repo: structure, commands, workflow, and pointers to the specs. It is **not** a second source of conventions — behavior rules and acceptance criteria live only in `specs/` and are referenced here, never restated.

## Maintaining this file

- Add only operational facts: repo structure, build/run/verify commands, workflow rules, and the current state of tooling (e.g. available test runners).
- Never copy normative content into this file — behavior rules, tech-stack choices, style rules, security policies, and acceptance criteria belong in `specs/`. Reference the relevant spec section instead.
- Keep it short. Before adding a line, ask: is this "how to work here" (this file) or "how the code must behave" (a spec)?
- `CLAUDE.md` only imports this file — do not duplicate content between the two.
- Remove operational facts when they stop being true (e.g. update runner availability and commands when tooling changes).

## Authoritative sources

- `specs/README.md` — spec index. Specs (in Chinese) are split by topic under `specs/backend/` and `specs/frontend/`; the index's "何时阅读" column tells you which files a task needs — read only those, not everything.
- Specs describe target-state behavior; some requirements and tooling remain unimplemented. Use the commands and tooling notes below to distinguish current capabilities from target requirements.

## Project Structure & Module Organization

- `src/backend/AccountsLens.slnx` — .NET 10 ASP.NET Core solution (SLNX format, not .sln). In `AccountsLens.Application/`, `Program.cs` is the startup entry, `Persistence/AccountsLensDbContext.cs` is the EF Core context (PostgreSQL via Npgsql), and `Options/` holds bound configuration classes. See [backend architecture](specs/backend/architecture.md#三架构分层) for layer responsibilities.
- `src/frontend/` — React 19 + TypeScript + Vite 8 app (pnpm). Source and styles in `src/`, generated contracts in `src/generated/`, static files in `public/`.
- `specs/` — single source of truth for behavior and acceptance criteria.

## Build, Test, and Development Commands

Backend (from repo root):

- `docker compose up -d postgres redis` — start local PostgreSQL and Redis dependencies.
- `dotnet restore src/backend/AccountsLens.slnx` — restore NuGet packages.
- `dotnet build src/backend/AccountsLens.slnx` — compile the solution.
- `dotnet test src/backend/AccountsLens.slnx` — run the xUnit suite, including PostgreSQL integration tests when configured.
- `dotnet test src/backend/AccountsLens.slnx --filter FullyQualifiedName~AuthFlowTests` — run one affected test class; replace the class name as needed.
- `dotnet run --project src/backend/AccountsLens.Application --launch-profile http` — dev API at `http://localhost:5142`; OpenAPI at `/openapi/v1.json`.

Frontend (from `src/frontend/`):

- `pnpm install --frozen-lockfile` — install dependencies from the committed lockfile.
- `pnpm dev` — Vite dev server with HMR.
- `pnpm typecheck` — TypeScript project checks.
- `pnpm test` / `pnpm test:watch` — run the Vitest suite once / in watch mode.
- `pnpm test src/lib/api/request.test.ts` — run one affected test file; replace the path as needed.
- `pnpm build` — typecheck (`tsc -b`) and production build.
- `pnpm lint` — ESLint (React Hooks and Refresh rules).
- `pnpm format` / `pnpm format:check` — format or verify frontend source and configuration files with Prettier.
- `pnpm contracts:generate` / `pnpm contracts:check` — generate or verify frontend enum contracts from `AccountsLens.Contracts`.
- `pnpm preview` — serve the production build locally.

## Conventions

All coding conventions are spec-defined — read them there, do not maintain copies here:

- Backend common conventions: `specs/backend/architecture.md`; other backend topics are selected through `specs/README.md`.
- Frontend common conventions: `specs/frontend/overview.md`; other frontend topics are selected through `specs/README.md`.
- Follow the index's common required files and conditional related-reading links, including cross-stack contract dependencies.

## Testing Guidelines

- Backend tests live in `src/backend/AccountsLens.Application.Tests/` and use xUnit with ASP.NET Core TestHost and EF Core InMemory.
- PostgreSQL integration tests use `ACCOUNTS_LENS_TEST_POSTGRES`, pointing to an isolated PostgreSQL 17+ server with permission to create and drop temporary databases. Tests marked `PostgresFact` are skipped when it is unset.
- Process integration tests use `ACCOUNTS_LENS_TEST_REDIS` (defaults to localhost:6379). Use isolated PostgreSQL and Redis instances for integration tests.
- `./scripts/tests/setup-template.Tests.ps1` checks project renaming in a temporary fixture. Contract generation/check needs the .NET 10 SDK; frontend builds do not.
- Frontend tests use Vitest and React Testing Library; component tests opt into jsdom. Verification scope and coverage targets are defined in `specs/frontend/testing.md`; coverage thresholds are not configured in the current runners.
- Playwright/E2E is not installed or configured yet. Check `package.json` before running spec-planned commands; update this file when additional tooling is added.
- Before submitting changes, run both builds and frontend lint, then manually verify affected behavior. For behavior changes, also run affected existing tests; use `specs/frontend/testing.md` to select frontend verification scope. Report skipped or unavailable checks.

## Commit & Pull Request Guidelines

Existing commits use concise English imperative subjects (e.g. `Initialize .NET API and React frontend`); no Conventional Commits prefix is established. Keep commits focused. Pull requests should explain the change, link relevant issues or specs, list validation performed, and include screenshots for UI changes.

## Security & Configuration

Credential and sensitive-data rules are spec-defined — connection-string keys and password policy in `specs/backend/infrastructure.md`, log masking in `specs/backend/logging-security.md`. Operationally: never commit generated `bin/`, `obj/`, `node_modules/`, or `dist/` artifacts.

## Mandatory spec workflow

Before analyzing requirements, forming plans, modifying code, or writing tests:

1. Read `specs/README.md` first.
2. Per its index, read every spec relevant to the task.
3. If the task spans multiple modules, read all their specs.
4. `specs/` is the factual source for implementation behavior and acceptance criteria.
5. If a user request conflicts with a spec, stop and surface the conflict for confirmation — never silently deviate.
6. After implementing, verify code and tests against the relevant specs' acceptance criteria.
7. If the implementation changes behavior, contracts, or acceptance criteria described in a spec, update the corresponding spec file (including its acceptance criteria) in the same change. Implementation details that do not change agreed behavior require no spec update.
8. If you find existing code already diverging from a spec, surface the drift proactively — never let specs silently fall behind the code.
