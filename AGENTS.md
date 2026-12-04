# Repository guide

Maintain only workflow, paths, commands and current tooling here. `CLAUDE.md` only imports this file.

## Workflow

1. Start with the [spec index](specs/README.md). Read required and related topics before analysis or changes.
2. Specs define behavior and acceptance. Report drift. If a request conflicts with a spec, pause and confirm the change with the user.
3. Keep affected specs, acceptance criteria, code and tests in sync. Implementation-only changes need no spec edits.
4. Follow [validation and delivery](specs/validation.md). Before submission, build both applications, lint the frontend and manually verify affected behavior. Report remaining gaps and review `git status --short`, including untracked files.

Run validation locally. The root Dockerfile packages the React build with the API. See [deployment](README.md#docker-单镜像部署).

## Backend · repository root

- Use the SDK selected by `global.json`. The API starts in `src/backend/AccountsLens.Application/Program.cs`. Tests live in `src/backend/AccountsLens.Application.Tests/` (xUnit, TestHost, EF InMemory and integration tests).
- Follow the [local setup](README.md#快速开始) for credentials. `docker compose up -d postgres redis` starts only the dependencies.
- Run `dotnet restore src/backend/AccountsLens.slnx`, `dotnet build src/backend/AccountsLens.slnx` or `dotnet test src/backend/AccountsLens.slnx`. For one class, append `--filter FullyQualifiedName~AuthFlowTests` to `dotnet test`.
- `dotnet run --project src/backend/AccountsLens.Application --launch-profile http` serves the API at `http://localhost:5142` and Development OpenAPI at `/openapi/v1.json`.
- Use isolated services. `ACCOUNTS_LENS_TEST_POSTGRES` needs PostgreSQL 17+ with temporary database create/drop permissions. Missing PostgreSQL or `ACCOUNTS_LENS_TEST_REDIS` settings skip the respective `PostgresFact` or `RedisFact` tests. Process tests default to Redis at `localhost:6379`.
- After a Debug build, `pwsh -File scripts/verify-recovery.ps1` checks outage and recovery using its own temporary Docker containers.

## Frontend · src/frontend/

Use the Node version in the root `.node-version` and the pnpm version in `package.json`. Sources are in `src/`, generated contracts in `src/generated/`.

| Task | Commands |
| --- | --- |
| Install and run | `pnpm install --frozen-lockfile`, `pnpm dev`, `pnpm preview` |
| Check and build | `pnpm typecheck`, `pnpm lint`, `pnpm format:check`, `pnpm build` |
| Selected files | `pnpm exec eslint src/App.tsx`, `pnpm exec prettier --check src/App.css` |
| Format | `pnpm format` |
| Test | `pnpm test`, `pnpm test:watch`, `pnpm test:coverage`, `pnpm test src/lib/api/request.test.ts` |
| Contracts (.NET 10 SDK required) | `pnpm contracts:generate`, `pnpm contracts:check` |

Vitest component tests opt into jsdom. Playwright/E2E is not configured.

## Template · repository root

- Rename a clean upstream template copy with `pwsh -File scripts/setup-template.ps1 -Name "Your Project" -Slug your-project`.
- Test renaming with `pwsh -File scripts/tests/setup-template.Tests.ps1`.

## Contribution

Keep commits focused with concise English imperative subjects. Exclude `bin/`, `obj/`, `node_modules/` and `dist/`. Pull requests describe the change, link relevant issues or specs, report validation and include screenshots for UI changes.
