# Configuration

The application reads PostgreSQL from `ConnectionStrings:Postgres` and Redis from
`ConnectionStrings:Redis`. The committed `appsettings.json` intentionally omits
passwords. Supply local credentials with User Secrets or environment variables.
Compose reads `.env`; `dotnet run` does not load that file automatically. Set
User Secrets separately, using the same passwords and ports as Compose.

## Local development

1. Copy `.env.example` to `.env`, replace both placeholder passwords, and start the dependencies with `docker compose up -d postgres redis`.
2. Set the local secrets from the application project directory:

   ```powershell
   dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=accounts-lens;Username=postgres;Password=<postgres-password>"
   dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379,password=<redis-password>"
   dotnet user-secrets set "DevelopmentSeed:AdminEmail" "admin@example.com"
   dotnet user-secrets set "DevelopmentSeed:AdminPassword" "<local-password>"
   ```

3. The Development configuration enables the seeder, but it skips creation until
   both admin secrets are present. Staging and production never run the development seeder.

The frontend development origin is `http://localhost:5173`; add deployed frontend
origins to `Auth:TrustedOrigins`. State-changing requests still require a trusted
Origin and the session cookie remains HttpOnly, Secure, and SameSite protected.
Keep the Vite server on port 5173 (configured with `strictPort`) so this Origin
remains correct. Replace the example strings in `appsettings.Development.example.json`
when using it as a User Secrets reference; that file is not loaded automatically.

## Deployment

Provide complete connection strings through `ConnectionStrings__Postgres` and
`ConnectionStrings__Redis` in the deployment secret store. Do not put passwords in
tracked JSON files, `.env.example`, logs, or application diagnostics.
The process applies pending EF Core migrations before it begins serving HTTP.

The login endpoint is limited to five requests per client IP per minute by default.
Override `RateLimit__LoginPermitLimit` and `RateLimit__LoginWindowSeconds` when a
deployment needs different values. An unconfigured proxy causes all clients to
share the proxy's address.

### Account vault

Set `Vault:ActiveKeyId` and `Vault:Keys:<key-id>` in User Secrets for local development.
Use a random 32-byte Base64 key generated privately. In deployment, provide
`Vault__ActiveKeyId` and `Vault__Keys__<key-id>` through the secret store. Keep key
backups separate from PostgreSQL. Without vault keys, authenticated vault requests
return 503.

For rotation, install the new key alongside the existing keys, then switch
`ActiveKeyId` to the new ID. Keep every key still referenced by credential history,
write receipts or backups you intend to restore. Use TLS at the serving ingress.
The vault API and its behavior are specified in [specs/features/vault.md](../specs/features/vault.md).

### Trusted reverse proxies

Forwarding is disabled by default. Enable it only with the addresses of the actual
proxies that connect to the application. Example for a single local Nginx instance:

```json
{
  "ReverseProxy": {
    "Enabled": true,
    "ForwardLimit": 1,
    "KnownProxies": ["127.0.0.1", "::1"],
    "KnownNetworks": []
  }
}
```

For a container deployment, replace these addresses with the actual proxy IP or a
narrow proxy subnet in `KnownNetworks` (CIDR, such as `192.0.2.0/24`; use your own
network). Configuration rejects an enabled empty trust list, malformed entries,
wildcard addresses, `/0` networks and hop limits outside 1–10. Environment variables
use `ReverseProxy__Enabled`, `ReverseProxy__ForwardLimit`,
`ReverseProxy__KnownProxies__0` and `ReverseProxy__KnownNetworks__0`.

Only `X-Forwarded-For` and `X-Forwarded-Proto` are accepted. Forwarding runs before
Origin validation and IP rate limiting. The original Host is retained; configure
the proxy to preserve it. At the public ingress, overwrite user-supplied forwarding
headers. A single Nginx ingress can use:

```nginx
location /api/ {
    proxy_pass http://127.0.0.1:5142;
    proxy_set_header Host $http_host;
    proxy_set_header X-Forwarded-For $remote_addr;
    proxy_set_header X-Forwarded-Proto $scheme;
}
```

For multiple trusted hops, configure every proxy/subnet and set `ForwardLimit` to
the actual hop count. The public ingress overwrites incoming headers; subsequent
trusted proxies append client addresses and retain the original protocol. Unknown
intermediate proxies stop further processing. Do not enable
`ASPNETCORE_FORWARDEDHEADERS_ENABLED`; use the explicit settings above.
`Auth:TrustedOrigins` is independent and still needs deployed frontend origins.

### Request validation and conflicts

Implement request validators in the application assembly using FluentValidation,
then add `.WithRequestValidation<YourRequest>()` to each endpoint that accepts it.
Validators are scoped and run asynchronously with request cancellation. Use safe
messages without input values (especially passwords or `{PropertyValue}`). Failure
returns `400 / INVALID_REQUEST` with `details.errors` containing camelCase field
paths and arrays of messages. Login has a validator included.

The exception boundary preserves business `ApiException` responses and maps EF
unique constraints, foreign keys and optimistic concurrency to `409` with
`DATA_CONFLICT`, `REFERENCE_CONFLICT` and `CONCURRENCY_CONFLICT`. Unclassified errors
remain `500 / INTERNAL_ERROR`. Client cancellation writes no response body and is
marked `499` when headers have not started. Infrastructure exception details are
never included in API responses.

## Integration tests

Provide `ACCOUNTS_LENS_TEST_POSTGRES` pointing to a dedicated PostgreSQL 17+ instance
where temporary databases may be created and dropped. Provide
`ACCOUNTS_LENS_TEST_REDIS` for process tests (defaults to `localhost:6379`). Use isolated
test instances for both dependencies.

For local Docker port mappings, use `Host=127.0.0.1` in the PostgreSQL test
connection and `127.0.0.1:6379` for Redis. Explicit IPv4 avoids localhost DNS/IPv6
fallback consuming the one-second deadline in the stalled-probe test.
