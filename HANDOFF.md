# HANDOFF — read this first in a new session

> Last updated: 2026-12-07, after a full hardening pass.
> Earlier versions of this file described a project that no longer matched the code; where the
> two disagreed, the code won. Every statement below was verified against a running instance.

## What this project is

CampusConnect — a university ERP + student portal. ASP.NET Core MVC + Web API, EF Core, SQL
Server. Portfolio-grade, built in the 19 phases described in `docs/ROADMAP.md`.

## Where it actually is

All 19 phases are complete, **plus a hardening pass** that fixed a broken test suite, a silent
data bug, six unreachable modules, three unreachable features, and 16 findings from two
independent audits (10 security, 6 correctness). `README.md` →
[Hardening pass](../README.md#hardening-pass--what-was-broken-and-how-it-was-found) has the
detail; this file is the operating manual.

**Verified state (2026-12-07):**

| Check | Result |
|---|---|
| `dotnet build CampusConnect.slnx` | 0 errors, 0 warnings |
| `dotnet test` with **no environment variables set** | **407 / 407 passing** |
| CI on `main` (GitHub Actions) | **green** — build with warnings-as-errors, coverage gate, and migrations applied to a real SQL Server container |
| Database | All 11 migrations apply to `.\SQLEXPRESS`; seeders populate 43 tables |
| Pages | Every screen returns 200 for all five demo roles (see "Smoke test" below) |
| PDF export | Transcript and fee statement return valid `%PDF` documents |

The repo is public at <https://github.com/refat-pasha/CampusConnect>, branch `main`. The state
before the hardening pass is preserved as both a branch and a tag named
`pre-hardening-2026-10-05` (it is an unrelated history, which is why `main` was replaced rather
than merged).

## First commands to run in a new session

```powershell
cd "D:\Codes\AI Agents\Deepseek Harness\CampusConnect"
dotnet build CampusConnect.slnx

$env:ConnectionStrings__DefaultConnection = "Server=.\SQLEXPRESS;Database=CampusConnect;Trusted_Connection=True;TrustServerCertificate=True"
$env:SeedOptions__DemoPassword = "Campus!Demo1"
$env:Jwt__SigningKey = "dev-signing-key-at-least-32-characters-long"
dotnet run --project CampusConnect.Web
```

The app then serves on **http://localhost:5188** (`Properties/launchSettings.json` wins over
`ASPNETCORE_URLS`). Health probe `GET /health`, Swagger at `/swagger`.

The connection string is intentionally not committed. `dotnet ef` needs it as an environment
variable; the app reads it inside the `AddDbContext` callback, so tests can substitute it.

### Apply migrations from scratch

```powershell
$env:ConnectionStrings__DefaultConnection = "Server=.\SQLEXPRESS;Database=CampusConnect;Trusted_Connection=True;TrustServerCertificate=True"
dotnet ef database update --project CampusConnect.Infrastructure --startup-project CampusConnect.Web
```

### Smoke test every screen

```powershell
python tools\capture-screenshots.py   # logs in as each role, shoots 14 pages, prints OK/FAIL
```

That script is also the fastest way to notice a page that started 500ing. It reuses one session
per role on purpose: signing in per screenshot trips the credential rate limiter.

## Things that will bite you if you do not know them

Each of these was a real bug that failed *silently* — green page, wrong data, no error.

1. **Never `Task.WhenAll` EF queries.** One scoped `DbContext` per request; concurrent use throws
   *"A second operation was started on this context instance."* Await sequentially.
2. **Never read a navigation property from an untracked entity.** `AsNoTracking()` without
   `Include` leaves navigations unpopulated: names come back `null`, child collections empty, so
   counts render as `0`. This is why `CrudServiceBase.ProjectToDto` is **abstract** — list DTOs
   must be projected in SQL, and the read *and* write paths both go through it.
3. **`WithMany()` must name the collection**, or EF invents a shadow FK (`NoticeId1`).
   `ModelShapeContractTests` fails the build if one reappears.
4. **Any "recompute this total" query must fold in change-tracker state.**
   `FeeRepository.RecalculateSheetAsync` is the reference; a plain `SumAsync` misses rows added
   in the same method and rows just reversed in memory.
5. **Form fields must match the action's parameter path.** Collected grid fields need a `Form.`
   prefix or model binding silently drops every entry.
6. **Post one form around the whole grid**, not per-row — see the comment in `Marks.cshtml`.
7. **The entry index counts editable rows, not table rows**, or binding materialises gaps as
   default entries and one publish breaks the save for the section.
8. **Ordering uses whitelisted lambdas** — never build a runtime expression from a client column.
9. **Unique codes need a friendly service check in front of the unique index**, returned as 409,
   because `DbUpdateException` has no case in the exception mapper and surfaces as a raw 500.
10. **A balance floors at zero per sheet, everywhere.** Ledger, summary, dashboard and the
    student page must agree; summing an unfloored expression makes the headline lower than the
    rows it summarises.
11. **A money cap must subtract payments, not just discounts.** A scholarship capped at
    `total − discounted` exceeds what is still owed, and the zero floor silently swallows the
    difference.

## Security rules that are easy to break by accident

`docs/SECURITY-CHECKLIST.md` is the full review. The four that matter most:

- **Nothing derived from client input may reach a response header.** `StoredFileContentType`
  exists because the *uploading browser's* declared type was being echoed back, letting a student
  upload a file claiming `text/html` and have it render in the app's origin.
- **Never log secrets.** A password-reset token was logged at `Information`; Serilog writes that
  to console, file *and* SQL, and Base64Url is reversible. `LogEmailSender` prints a message body
  only on the explicit, Development-only `Email:LogBody` switch.
- **Validate ownership of the object being changed, not the object the request mentions.** The
  exam edit path checked the form's `OfferingId` — also client-supplied — instead of the exam's
  stored one. `AssignmentService` is the reference implementation.
- **Audit action is classified by entity type, not EF state.** EF runs `SavingChanges`
  interceptors in reverse registration order, so relying on `SoftDeleteInterceptor` having run
  first produced `HardDeleted` rows for soft deletes.

## Testing setup worth knowing before adding tests

- **Coverage is measured with `test-coverage.ps1`**, not by hand. It runs the suite with
  `coverlet.runsettings`, prints per-assembly percentages and **exits non-zero below 50%**.
- **The exclusions in `coverlet.runsettings` are load-bearing.** Migrations and the model
  snapshot are ~28,000 generated lines; leaving them in made the headline read 5.8% when
  hand-written logic was at 35%. They only work from the runsettings file — `ExcludeByFile` in
  the csproj is silently ignored because coverlet is a runtime collector.
- **`ApiFactory` boots the real pipeline** with `WebApplicationFactory<Program>` and swaps in an
  in-memory database. It raises the auth rate limiter to 5,000/min (the production limit of
  10/min correctly 429s a suite that signs in per test) and seeds roles via `SeedRolesAsync()`,
  because the app only seeds in Development.
- **The in-memory provider does not enforce relational constraints.** Integration tests prove
  application behaviour, not schema behaviour; anything relying on a unique index or FK still
  needs a real database.

## Conventions

- Each change ends in a **working, demonstrable increment**, never a half-built layer.
- Respect the dependency direction: Domain has zero deps; Application and Infrastructure never
  reach outward for constants — clock and claim constants live in Domain.
- `AccessDenied` returns **200** with an explanation, not 403, by deliberate decision.
- Flash messages use `TempData["StatusMessage"]` / `TempData["ErrorMessage"]`.
- Admin-only writes use `AppPolicies.AdminOnly`; reads use `AppPolicies.ViewReports`.

## Still open, deliberately

- **Response security headers** (CSP, `X-Frame-Options`) are still unset — they belong to the
  reverse proxy and are listed as a production step in `docs/DEPLOYMENT.md`.
- **Rate limiting is per-process**, so a multi-instance deployment needs a distributed store.
- **Audit retention runs in-process.** With several replicas each one sweeps (idempotent, but
  duplicated work); a distributed lock or a single dedicated host would be correct.
- **Docker is not installed on this machine**, so `docker compose up` remains unverified
  locally. The Dockerfile's publish step and the published app *were* verified natively.
- **`ExamSeat` is modelled but unused** — per-student seating allocation is not implemented.

