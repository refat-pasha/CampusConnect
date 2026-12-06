# HANDOFF — read this first in a new session

> Last updated: 2026-10-03. This file exists because the previous Cline session ended with
> `Hub connection closed (code=1006, reason=Received too big message)` and could not be resumed.
> Everything needed to continue lives in the repo, not in that chat transcript.

## What this project is

CampusConnect — a university ERP + student portal. ASP.NET Core MVC + Web API, EF Core, SQL
Server. Portfolio-grade, built in 19 phases (`docs/ROADMAP.md`).

## Where it actually is

**Phase 17 complete. Phase 18 (portfolio preparation) is the next unfinished phase.**

Complete and verified end-to-end: Departments, Registration, Schedules, Timetable, Attendance,
Assignments, Exams, Results, Fees, Notifications (Phase 10), Study materials (Phase 11),
Dashboards (Phase 12), Audit log + CSV/PDF export + retention (Phase 13), REST API with
envelope, bearer auth, Swagger and rate limiting (Phase 14), integration test harness and coverage
gate (Phase 15), upload hardening, content-type fix and security checklist (Phase 16), Docker
image, Compose stack, GitHub Actions and deployment docs (Phase 17).

## First commands to run in a new session

```powershell
cd D:\Codes\cline\CampusConnect
dotnet build                                                  # must be clean before anything else
$env:ConnectionStrings__DefaultConnection = "Server=.\SQLEXPRESS;Database=CampusConnect;Trusted_Connection=True;TrustServerCertificate=True"
$env:SeedOptions__DemoPassword = "<your-password>"
$env:Jwt__SigningKey = "<at-least-32-characters>"
dotnet run --project CampusConnect.Web
```

Health probe `GET /health`, Swagger at `/swagger`. Connection string is intentionally not
committed — EF fails loudly rather than silently hitting the wrong database.

## Testing setup worth knowing before adding tests

- **Coverage is measured with `test-coverage.ps1`**, not by hand. It runs the suite with
  `coverlet.runsettings`, prints per-assembly percentages, and **exits non-zero below 50%** — so
  CI can call it directly. Current: **55.1%** overall (Application 54.4%, Domain 52.1%,
  Infrastructure 64.8%, Web 28.9%).
- **The exclusions in `coverlet.runsettings` are load-bearing.** EF migrations and the model
  snapshot are ~28,000 generated lines that only run against a real database. Leaving them in
  made the headline read **5.8%** when hand-written logic was at 35%. They must stay excluded or
  the number stops meaning anything. Note the exclusion only works from the runsettings file —
  `ExcludeByFile` in the csproj is silently ignored, because coverlet is a runtime collector.
- **`ApiFactory` (`CampusConnect.Tests/Integration/ApiFactory.cs`) boots the real pipeline** with
  `WebApplicationFactory<Program>` and swaps in an in-memory database. Two things it works around,
  both of which cost real time to find:
  - It raises the auth rate limiter to 5,000/min. The production threshold is 10/min, which
    correctly 429s a suite that signs in once per test.
  - Roles are seeded by `SeedRolesAsync()`. The app only seeds in Development, so Identity throws
    "Role ADMIN does not exist" otherwise.
- **The in-memory provider does not enforce relational constraints.** Integration tests prove
  application behaviour, not schema behaviour. Anything relying on a unique index or a foreign key
  still needs a real database.

## Two bugs the tests caught that are worth remembering

Both were in code that had shipped and looked correct:

1. **Every soft delete was audited as `HardDeleted`.** EF runs `SavingChanges` interceptors in
   **reverse registration order**, so `AuditSaveChangesInterceptor` (registered first) ran before
   `SoftDeleteInterceptor` (registered second) converted the Remove() into an `IsDeleted` update.
   `ResolveAction` now classifies on *entity type* (`is ISoftDeletable`) rather than on the state
   EF happens to report, which is correct regardless of ordering. The row still looked plausible,
   which is what made it silent.
2. **The JWT validation parameters were read too early.** `Program.cs` read
   `builder.Configuration` into a local before `WebApplicationFactory` applied its overrides, so a
   token was minted with the test issuer and validated against the configured one — every
   authenticated request 401'd. Validation now resolves `IOptions<JwtOptions>` so minting and
   validation cannot disagree.

## Security review — read before touching uploads or downloads

`docs/SECURITY-CHECKLIST.md` is the full control-by-control review. The two rules that are easy to
break by accident:

- **Nothing derived from client input may reach a response header.** `StoredFileContentType`
  exists because `AssignmentSubmission.ContentType` holds the value the *uploading browser
  declared*, and echoing it let a student upload a file claiming `text/html` and have the
  download action render it in the app's origin. Derive the served type from the extension and
  force anything not provably inert to `application/octet-stream`.
- **Audit action is classified by entity type, not by EF state.** EF runs `SavingChanges`
  interceptors in reverse registration order, so relying on `SoftDeleteInterceptor` having run
  first is a bug that produces plausible-looking wrong rows. `ResolveAction` checks
  `is ISoftDeletable` directly.

## Phase 17 — what shipped, and what it did not

Delivered: multi-stage non-root `Dockerfile`, `docker-compose.yml` (app + SQL Server with health
checks and named volumes), `.dockerignore`, `.env.example`, `.github/workflows/ci.yml`, and
`docs/DEPLOYMENT.md`.

**A real bug was found and fixed while verifying the image.** `CampusConnect.Web.csproj` marked
`Microsoft.EntityFrameworkCore.SqlServer` with `PrivateAssets="all"`, which suppressed the runtime
provider from the *published* output. Local Debug runs resolve it through
`CampusConnect.Infrastructure`, so nothing failed until the published app was started — which is
exactly what a Docker image is. The published build threw
`Could not load file or assembly 'Microsoft.EntityFrameworkCore.SqlServer'` and exited. Now verified:
`SqlServer.dll` is present, the published app starts under `ASPNETCORE_ENVIRONMENT=Production`,
applies all migrations and serves `/health`. **A green test suite would not have caught this** — the
389 tests run against the Debug output.

**Migrations and seeding are now opt-in** (`Startup__ApplyMigrations`, `SeedOptions__Enabled`),
because the container needs both and Production must get neither by accident. Verified: with only
the migration flag, an empty database gained 43 tables and 0 users; adding the seed flag produced
7 users, 2 students and 3 departments.

Still open, deliberately:

- **Response security headers are still unset.** They belong to the reverse proxy, and
  `docs/DEPLOYMENT.md` lists them as a production step rather than pretending the app sets them.
- **Audit retention still has no scheduler.** Adding a hosted timer to a container image would
  duplicate across replicas and needs its own lock, so this was not done blind. Documented as a
  required production step.
- **Rate limiting is per-process** — a distributed store is still needed for multi-instance deploys.
- `PdfGenerator` still has no caller.
- Controllers and views remain unwritten for Courses, Programs, Semesters, Classrooms, Students
  and Teachers.
- `Exam.RequiresAttendanceEligibility` is still not applied.

**CI calls `test-coverage.ps1 -Threshold 50`**, not `dotnet test` alone. Current: 58.6%.

## Two things the docs got wrong before this phase

Worth reading before trusting either file:

- `docs/TECH-STACK-AND-PACKAGES.md` claimed the front-end libraries were "pinned in
  `libman.json`". There is no `libman.json` and never was — the libraries are committed under
  `wwwroot/lib/`. Corrected in Phase 12.
- The `AuditSaveChangesInterceptor` existed before Phase 13 but only stamped
  `CreatedAt`/`UpdatedAt` on entities. It did **not** write audit rows, and no `AuditLog` entity
  or table existed. Phase 13 added all three. Anything claiming the audit trail was already in
  place was wrong.

## Carried-over gotchas — these are load-bearing

Each of these was a real bug that failed *silently* (green page, wrong data, no error). Re-read
the "Notable engineering decisions" section of `README.md` before touching related code — it
explains all of them. The ones most likely to bite again:

1. **Never `Task.WhenAll` EF queries.** One scoped `DbContext` per request; concurrent use throws
   *"A second operation was started on this context instance."* Await repository calls sequentially.
2. **`WithMany()` must name the collection.** A bare `WithMany()` makes EF invent a shadow FK
   (`NoticeId1`). `ModelShapeContractTests` fails the build if one reappears.
3. **Any "recompute this total" query must fold in change-tracker state.** A plain
   `SumAsync` misses rows added in the same method and rows just reversed in memory. This is
   `RecalculateSheetAsync` in the fees code.
4. **Form fields must match the action's parameter path.** Collected grid fields need a `Form.`
   prefix or model binding silently drops every entry.
5. **Post one form around the whole grid**, not per-row forms — see the comment in `Marks.cshtml`.
6. **The entry index counts editable rows, not table rows**, or binding materialises gaps as
   default entries and one publish breaks the save for the section.
7. **Ordering uses whitelisted lambdas** — never build a runtime expression from a
   client-supplied column name.
8. **Unique codes need a friendly service check *in front of* the unique index**, returned as 409,
   because `DbUpdateException` has no case in the exception mapper and surfaces as a raw 500.

## Known limitations still open

- Controllers and Razor views **not yet written** for Courses, Programs, Semesters, Classrooms,
  Students, Teachers — their services, DTOs, EF configuration and seed data already exist.
- `CourseOffering` has no standalone admin CRUD screen (managed via academic setup + schedule picker).
- Transcript and fee statements are web-only; PDF export waits for the reporting phase (13).
- Exam eligibility is still hardcoded — `Exam.RequiresAttendanceEligibility` is not yet applied.
- Docker is not installed on this machine, so the compose stack itself is unverified locally.
  The Dockerfile's publish step and the resulting published app were verified natively, and finding
  a publish-only defect is why that mattered.

## Conventions to follow

- Each phase ends in a **working, demonstrable increment**, never a half-built layer.
- Respect the dependency direction: Domain has zero deps; Application and Infrastructure never
  reach outward for constants — clock and claim constants live in Domain.
- `AccessDenied` returns **200** with an explanation, not 403, by deliberate decision.
- Soft delete is `SoftDeletableEntity : ISoftDeletable`; `SoftDeleteContractTests` guards it.