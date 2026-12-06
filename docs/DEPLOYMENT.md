# Deployment

How to run CampusConnect locally with Docker, and what changes for a real deployment.

> **Verified how far?** Docker is **not installed on the machine this was written on**, so
> `docker compose up` has not been executed here. Everything the Dockerfile depends on *was*
> verified natively: `dotnet publish` succeeds, the published app starts, applies migrations and
> serves requests with `ASPNETCORE_ENVIRONMENT=Production`, and both opt-in switches behave. What
> remains unverified is the Docker layer itself — image pull, build cache and the compose network.
> Treat the first `docker compose up` as the remaining check.

## Quick start

```bash
cp .env.example .env        # then edit: a strong SA password and a 32+ char JWT key
docker compose up --build
```

Then open <http://localhost:8080>. Swagger UI is at `/swagger`; the liveness probe is `/health`.

Demo accounts are seeded when `SEED_DEMO_DATA=true`. All seven share the password in
`SEED_DEMO_PASSWORD`.

| Role | Email |
|---|---|
| SuperAdmin | `superadmin@campusconnect.test` |
| Admin | `admin@campusconnect.test` |
| Registrar | `registrar@campusconnect.test` |
| DepartmentAdmin | `deptadmin@campusconnect.test` |
| Teacher | `teacher@campusconnect.test` |
| FinanceOfficer | `finance@campusconnect.test` |
| Student | `student@campusconnect.test` |

## How the image is built

Multi-stage, so the SDK and the NuGet cache never reach the runtime layer:

1. **`build`** — `mcr.microsoft.com/dotnet/sdk:10.0` restores and publishes. Project files are
   copied before the source so the restore cache survives an edit.
2. **`final`** — `mcr.microsoft.com/dotnet/aspnet:10.0` runs the published output only.

Properties worth knowing:

- Runs as the image's built-in `app` user, not root.
- Listens on **8080** (unprivileged). `ASPNETCORE_HTTPS_PORTS` is deliberately not set; put TLS on a
  reverse proxy rather than inside the container.
- `ASPNETCORE_ENVIRONMENT=Production`, so Swagger is off and HSTS is on.
- Uploads are a named volume (`app-storage`), not part of the image layer, so they survive a
  replacement.

## Configuration

Every value arrives as an environment variable. ASP.NET Core maps `__` onto `:` in configuration
keys, so `Jwt__SigningKey` becomes `Jwt:SigningKey`.

| Variable | Required | Notes |
## Production checklist

Not optional. Each item names the risk it closes.

| Step | Why |
|---|---|
| Set real values in `.env`; never commit it | `.gitignore` and `.dockerignore` both exclude it |
| Remove the `1433:1433` port mapping | Otherwise SQL Server is reachable from the host, and possibly the network |
| Put a TLS-terminating reverse proxy in front | The container serves plain HTTP on 8080 |
| Add response security headers (CSP, `X-Frame-Options`, `HSTS`) | **Not implemented in the app** — see below |
| Set `SEED_DEMO_DATA=false` | Demo accounts share one password |
| Back up the `mssql-data` volume | It holds everything |
| Use a managed secret store | An `.env` file is plaintext on disk |
| Move rate limiting to a shared store | It is per-process; several instances multiply the limit |
| Schedule `IAuditService.PurgeOlderThanAsync` | The audit table grows unbounded until a host exists |

## Known limitations of this setup

- **Docker is unverified on this machine.** Not installed, so the compose stack has never been
  brought up here.
- **No response security headers.** The app sets none. Libraries are vendored so there is no CDN
  supply-chain risk, but CSP, `X-Frame-Options` and friends belong in the reverse proxy
  configuration and are still to be added.
- **Rate limiting is per-process.** Two instances mean twice the intended limit.
- **Audit retention has no scheduler.** The purge method works and is tested; nothing calls it on
  a timer.
- **`Startup__ApplyMigrations` is convenient, not ideal.** Two replicas starting together will both
  attempt the migration. Run one instance, or apply migrations as a separate deployment step and
  leave the flag off.
- **No HTTPS certificate management**, no log shipping, no metrics endpoint beyond `/health`.

## Without Docker

```powershell
$env:ConnectionStrings__DefaultConnection = "Server=.\SQLEXPRESS;Database=CampusConnect;Trusted_Connection=True;TrustServerCertificate=True"
$env:Jwt__SigningKey = "<at-least-32-characters>"
$env:Startup__ApplyMigrations = "true"
dotnet run --project CampusConnect.Web
```

See the README for the full command reference.

## Continuous integration

`.github/workflows/ci.yml` runs on every push and pull request:

1. **build-test** — restore, build with `-warnaserror`, then `./test-coverage.ps1 -Threshold 50`.
   The coverage script is used instead of plain `dotnet test` so the 50% floor is enforced and
   coverage cannot regress unnoticed. The report is uploaded as an artefact.
2. **migrations** — applies every migration to a throwaway SQL Server, then runs
   `dotnet ef migrations has-pending-model-changes`. That second step catches a model edit that was
   never turned into a migration, which is the kind of gap that only surfaces in production.

Both steps were validated locally: all migrations apply to an empty database, and the model
snapshot is currently in sync.
|---|---|---|
| `ConnectionStrings__DefaultConnection` | ✅ | Fails startup if missing, by design |
| `Jwt__SigningKey` | ✅ | ≥ 32 characters for HS256 |
| `Startup__ApplyMigrations` | no | Default `false`. Added in Phase 17 |
| `SeedOptions__Enabled` | no | Defaults to `true` in Development only |
| `SeedOptions__DemoPassword` | see below | Also gates **role** creation, not just demo users |

### Migrations and seeding are opt-in

Neither runs unless asked for:

- **`Startup__ApplyMigrations`** runs `Database.MigrateAsync()` at startup, retrying the connection
  for 30 seconds first. Needed because a compose stack starts the app and SQL Server together and
  the app can win the race.
- **`SeedOptions__Enabled`** writes demo accounts sharing one password.

Both are off by default outside Development. **Verified:** a Production-configured published build
created all 43 tables with **0 users and 0 students**; the same build with
`SeedOptions__Enabled=true` produced 7 users, 2 students and 3 departments.

### Roles are seeded independently of the demo password

`SeedOptions__Enabled` gates **both** roles and demo users, but they are now created by separate
calls, and only the demo users need a password:

```csharp
await seeder.SeedRolesAsync();          // always runs when seeding is enabled

if (string.IsNullOrWhiteSpace(demoPassword))
{
    logger.LogWarning("...demo accounts will be skipped. Roles were still created.");
}
else
{
    await seeder.SeedAsync(demoPassword, includeDemoUsers: true);
}
```

**Why this was split.** Role creation originally lived inside `SeedAsync`, which was only called
when a demo password was present. A fresh Production database therefore got reference data but
**no roles at all** — nothing to assign real accounts to, with no error to indicate it.

**Now verified** by `IdentitySeederTests`: `SeedRolesAsync` creates all 7 roles with no password
present, creates no users, and is idempotent across repeat runs.