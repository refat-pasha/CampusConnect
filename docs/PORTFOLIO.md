# Portfolio materials

Everything a reviewer, recruiter or interviewer needs, in one place. Every number here was read
out of the repository or measured by running it — see [Verified facts](#verified-facts) at the
bottom for the commands that produce them.

**Project:** CampusConnect — University ERP & Student Portal
**Stack:** ASP.NET Core MVC + Web API · EF Core 10 · SQL Server · Identity · SignalR · xUnit

---

## 1. One-line pitch

> A production-style university ERP in ASP.NET Core 10 — 7 roles, 43 tables, 17 controllers,
> 407 tests, containerised with SQL Server, where the interesting part is not the CRUD but the
> quiet correctness bugs found and fixed along the way.

## 2. CV bullets

**Short (3 lines — for a one-page CV):**

- Built a full-stack university ERP in **ASP.NET Core 10 / EF Core / SQL Server**, covering
  registration, timetabling, attendance, grading, fees and audit across **7 authorization roles**
  and **43 tables**, with a REST API, SignalR notifications and a containerised deployment.
- Wrote **407 automated tests** (58.6% coverage, enforced by a CI gate) that caught silent
  data-loss defects including a mark-entry grid that discarded every edit while still reporting
  "Marks saved".
- Hardened security deliberately: soft-delete enforcement via EF interceptors, MIME-signature
  upload validation instead of trusting client `ContentType`, audit logging of every write, and
  JWT claims-based authorization with ownership resolved server-side.

**Long (6 bullets — for a CV or project description):**

- Architected a 4-layer solution (**Domain → Application → Infrastructure → Web**) separating
  entities, rules, persistence and presentation; kept dependency rules enforced by test.
- Implemented a role- and claim-based authorization model over 7 roles, with
  `CrudServiceBase<TEntity, TDto, TFormDto>` collapsing seven near-identical service classes into
  one reusable base.
- Wrote **407 xUnit tests** across 32 files — unit tests for every rule engine, plus integration
  tests via `WebApplicationFactory` — at **58.6% coverage** with a CI-enforced 50% floor.
- Found and fixed silent data-loss bugs that manual testing missed, e.g. per-row HTML forms
  discarding grid edits, and change-tracker-unaware fee recalculation returning stale totals.
- Shipped deployment tooling: multi-stage non-root `Dockerfile`, `docker-compose` stack with SQL
  Server and health checks, and a GitHub Actions pipeline that runs build, tests, the coverage
  gate and an EF pending-migration check against a real SQL Server service.
- Hardened input and access paths: upload validation by file signature rather than client-declared
  MIME type, whitelisted ordering lambdas instead of runtime expression parsing, and a global
  audit trail for all state changes.

**Metrics you can defend:**

| Metric | Value | How it was obtained |
|---|---|---|
| Tests | 407 passing, 0 skipped | `dotnet test` |
| Coverage | 58.6% (gate: 50%) | `test-coverage.ps1 -Threshold 50` |
| Tables | 43 | Applied migrations |
| Entities | 27 | `CampusConnect.Domain/Entities` |
| Migrations | 23 | `Infrastructure/Data/Migrations` |
| Roles | 7 | `AppRoles.All` |
| Controllers | 17 | `CampusConnect.Web/Controllers` |
| Razor views | 52 | `CampusConnect.Web/Views` |
| Application services | 22 | `CampusConnect.Application` |

## 3. Interview talking points

Each of these is a real defect that shipped and was caught — the strongest material in the repo.

1. **"A green test suite missed a fatal publish bug."** `Microsoft.EntityFrameworkCore.SqlServer`
   was marked `PrivateAssets="all"`, so the provider was excluded from *published* output. Debug
   runs resolved it through another project, so all 407 tests passed while the container image
   crashed on startup. Found only by publishing and running the output.
   *Lesson:* local `dotnet run` and `dotnet publish` are not the same program.

2. **"The mark-entry grid silently discarded every edit."** A `<form>` cannot wrap inputs in
   sibling `<td>` cells, so each row had its own form and the posted values were the *stored* ones.
   The page still reported "Marks saved" — plausible-looking, entirely wrong. Fixed by posting one
   form around the whole table.

3. **"Registration was mathematically impossible."** The minimum credit load was enforced on the
   *add* path, so every course was blocked until the minimum was met, and the minimum could only be
   met by adding a course. A 3-credit student against a 9-credit minimum could never register.

4. **"A thoroughly tested feature was permanently unreachable."** `GetCompletedAttemptsAsync`
   returned an empty list as a deliberate stub. Once grading landed, the exam-eligibility rule
   could never pass. Tests were green; the feature did nothing.

5. **"Parallel async over EF 500'd on every page load."** Four repository calls awaited with
   `Task.WhenAll` share one scoped `DbContext`, which forbids concurrent use.

6. **"Stored XSS via uploaded file type."** Uploads were validated against the client-declared
   `ContentType`, which the client controls. Now validated by file signature.

7. **"Soft delete could silently become hard delete."** A contract test now fails the build if a
   soft-deletable entity stops implementing `ISoftDeletable`, and if a bare `WithMany()` reappears
   and lets EF invent a shadow foreign key.

8. **"A feature no one could reach."** Result publication lived only on the teacher's own
   mark-entry grid, which refuses to load for anyone else — so the Registrar, whose entire job is
   publishing, had nowhere to publish from. Now its own queue.

9. **"A Production database with no roles — found by writing the docs, not by testing."** Role
   creation lived inside the demo-user seeding method, which only ran when a shared demo password
   was configured. A fresh Production database therefore got reference data but zero roles, so no
   real account could ever be assigned a permission — and nothing errored to hint at it. Found by
   reading `Program.cs` while documenting deployment. Split into `SeedRolesAsync` (always runs)
   and demo users (password-gated), now covered by `IdentitySeederTests`.

10. **"A badge the user could never clear."** The notification bell counted unread *notices*
    as well as notifications, but nothing in the UI could acknowledge a notice — the notices panel
    had no button and "Mark all read" only touched notification rows. The badge sat at a non-zero
    number forever while the list beside it read zero. Reported by a user, not by a test: no
    automated check compared the badge count against what the page could actually change.

## 4. LinkedIn post copy

> **I built a university ERP in ASP.NET Core 10 — and the CRUD was the easy part.**
>
> CampusConnect covers registration, timetabling, attendance, grading, fees, notifications and
> audit logging across 7 roles and 43 tables, with a REST API and a containerised SQL Server stack.
>
> The interesting part is what the tests found that manual testing did not:
>
> • A mark-entry grid that reported "Marks saved" while **discarding every single edit** — an HTML
>   `<form>` can't wrap inputs in sibling table cells, so each row submitted its own form carrying
>   the *stored* marks back as hidden fields.
>
> • Registration that was **mathematically impossible**: the minimum credit load was checked on
>   the add path, so no course could ever be added until the minimum was met, and the minimum could
>   only be met by adding one.
>
> • An exam-eligibility rule that was **thoroughly unit-tested and permanently unreachable** — it
>   depended on a stub method still returning an empty list.
>
> • A **fatal publish bug invisible to all 407 passing tests**: an EF Core package marked
>   `PrivateAssets="all"` meant the SQL Server provider never made it into the published output.
>   Debug runs resolved it through another project; the container image died on startup.
>
> What I took from it: *the happy path proves nothing.* Every one of those bugs produced a
> **successful-looking** result — a green page, a green test run, a green build.
>
> 407 tests, 58.6% coverage with a CI-enforced floor, a security checklist that names what it
> doesn't protect, and a README that documents the known limitations instead of hiding them.
>
> Repo and write-up in the comments. `#dotnet` `#aspnetcore` `#efcore` `#sqlserver`

## 5. Presentation outline (10 minutes)

| # | Slide | Time | Key message |
|---|---|---|---|
| 1 | Title | 0:00 | What it is, stack, one screenshot of the dashboard |
| 2 | The problem | 0:30 | University admin is fragmented; role boundaries matter |
| 3 | Architecture | 1:00 | 4 layers, why separated, dependency rules tested |
| 4 | Domain model | 1:00 | 27 entities, 43 tables, ER diagram |
| 5 | Authorization | 1:00 | 7 roles, claims-based, ownership from claims not URLs |
| 6 | **Bugs found** | 3:00 | The three strongest: forms, registration, publish — this is the slide they remember |
| 7 | Testing | 1:00 | 407 tests, coverage gate, what testing does *not* catch |
| 8 | Security | 1:00 | Signature-based uploads, audit trail, what is *not* covered |
| 9 | Deployment | 0:45 | Docker, Compose, CI; migrations opt-in |
| 10 | Honest limitations | 0:45 | What's incomplete and why — credibility, not weakness |

**Delivery notes**

- Spend the most time on slide 6. The bugs are the story; the feature list is context.
- Always end on limitations. Reviewers trust a candidate who names their own gaps.
- Have the repo open in a second tab for the Swagger UI (`/swagger`) and the dashboard.

## 6. Questions to expect, with honest answers

**"Why ASP.NET Core over Node/React?"**
Chosen for the ERP domain: Identity, EF Core migrations and role management are first-class, and a
server-rendered MVC UI keeps authorization close to the data it protects.

**"What's your weakest area?"**
Docker is not installed on my machine, so `docker compose up` is the one step I could not execute.
I verified the Dockerfile's build step natively instead — which is how I found the publish bug — and
documented the gap rather than claiming it works.

**"407 tests but 58.6% coverage — is that meaningful?"**
Coverage measures execution, not correctness. I'd rather have 407 tests that each caught a real bug
than a coverage number. The bugs in slide 6 were all found by targeted tests, not by chasing
percentages.

**"Is it production-ready?"**
No, and the README says so. Audit retention isn't scheduled, rate limiting is per-process, and
security headers belong to a reverse proxy. It's production-*styled* — the deployment tooling is
real, the security work is real, the feature gaps are documented.

**"Why soft delete instead of actually deleting rows?"**
Audit and referential integrity. A hard delete breaks historical records — a fee payment or an
attendance row referencing a deleted student. An interceptor plus global query filters make it the
default rather than something each service must remember.

---

## Verified facts

Every figure above is reproducible:

```powershell
dotnet test                                        # 407 passed, 0 failed
.\test-coverage.ps1 -Threshold 50                  # 58.6%
(Get-ChildItem CampusConnect.Domain -Recurse -Filter *.cs | ? DirectoryName -match Entities).Count   # 27
(Get-ChildItem CampusConnect.Infrastructure\Data\Migrations -Filter *.cs | ? Name -notmatch 'Designer$|Snapshot$').Count  # 23
(Get-ChildItem CampusConnect.Web\Controllers -Filter *Controller.cs).Count                            # 17
```

Demo accounts, roles and the seeding behaviour are documented in
[README.md](../README.md#demo-accounts) and [DEPLOYMENT.md](DEPLOYMENT.md).



