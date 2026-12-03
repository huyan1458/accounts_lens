# Generic Project Template Implementation Plan

> Use superpowers:executing-plans to implement and verify each task.

**Goal:** Save a reusable .NET 10 + React 19 template as a separate repository, retaining platform infrastructure and removing sample business entities.

**Architecture:** Keep one ASP.NET Core application with DDD-lite folder boundaries, a public contracts library, a contract generator and tests. Retain authentication, audit/security events, API responses/versioning, idempotency, PostgreSQL, Redis, health checks and logging. Add neutral identity, reproducible setup and documentation.

**Authoritative specs:** `specs/template.md`, backend architecture/API/infrastructure/logging specs, frontend overview/state/UI/build/testing specs.

## Task 1: Neutral identity and schema

- Rename .NET projects, namespaces, DbContext and application identity to `Project`; storage prefixes to `project`.
- Remove panel/session sample entities and services.
- Regenerate the initial migration with only `users`, `audit_logs` and `security_events`.
- Preserve established API, Cookie Session, idempotency and audit behavior.

Verification: identity/domain scan, backend build and existing tests.

## Task 2: Configuration and onboarding

- Remove concrete credentials and internal addresses from committed configuration.
- Derive User Secrets identity from `MSBuildProjectName`.
- Add `.env.example`, application configuration example and configuration documentation.
- Add local PostgreSQL 17/Redis Compose services with loopback ports, passwords, volumes and health checks.
- Document that .NET does not automatically load `.env` and that the initial migration needs an empty database.

Verification: configuration tests, migration/startup integration tests and health/OpenAPI runtime checks.

## Task 3: Frontend and shared contracts

- Replace Vite starter content/assets with a neutral responsive Ant Design welcome page.
- Keep request/query/router facilities and document optional frontend capabilities still to implement.
- Add Prettier, toolchain declarations and a strict Vite development port matching trusted Origin.
- Generate TypeScript enums by reflecting the contracts assembly and using `ContractJson` serialization in a .NET console project; use a Node wrapper for pnpm commands.
- Keep generation deterministic, preserve unchanged files and make missing/stale checks fail without writing.

Verification: serializer edge-case tests, CLI missing/stale/stability checks, frontend format/lint/tests/build, desktop/mobile browser check.

## Task 4: Initialization and automation

- Add README, TEMPLATE guide, feature extension guidance, EditorConfig/Git attributes and SDK/Node/pnpm declarations.
- Add a one-time PowerShell initializer that updates app identifiers and project paths while preserving MSBuild syntax, CLI options, dependency names and lockfiles.
- Normalize hyphenated slugs for temporary SQL database identifiers.
- Add initialization regression fixtures and CI checks with PostgreSQL/Redis integration services.

Verification: failing/passing rename regression checks; rename a complete clean snapshot to Inventory Portal and install, build, check contracts and run tests.

## Task 5: Review and independent delivery

- Review changed code, update affected specs and operational AGENTS facts, check whitespace and tracked artifacts.
- Run both stack checks and all configured backend integration tests.
- Commit the verified isolated branch; export only its clean tracked snapshot.
- Initialize a separate repository in the permanent template directory, with one initial commit and no source repository history.
- Confirm the original checkout is intact and remove owned temporary verification services.

Acceptance: separate usable template, clean Git status, complete verification report and clear documentation of optional capabilities.
