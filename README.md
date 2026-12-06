# CampusConnect — University ERP & Student Portal

> Production-style, portfolio-grade full-stack ERP for university administration,
> built with ASP.NET Core MVC + Web API, EF Core and SQL Server.

**Status:** Phases 0–18 complete, plus a hardening pass. 407 tests passing, 58.6% coverage
(CI floor: 50%), 43 tables across 7 roles, containerised with SQL Server, **CI green on `main`**.
Known gaps are listed under [Known limitations](#known-limitations) rather than omitted.

**Start here:** [Quick start](#quick-start) to run it, [Demo accounts](#demo-accounts) to log in,
[Notable engineering decisions](#notable-engineering-decisions) for what this codebase is actually
about.

## Screenshots

| | |
|---|---|
| **Institution dashboard**<br>Role-scoped KPIs and charts | ![Institution dashboard](docs/screenshots/02-dashboard.png) |
| **Course registration**<br>Live eligibility, credit load, prerequisites | ![Course registration](docs/screenshots/08-course-registration.png) |
| **Finance overview**<br>Billed, collected and outstanding | ![Finance dashboard](docs/screenshots/10-finance-dashboard.png) |

<details>
<summary>More screens — audit trail, results publication, attendance, API</summary>

**Audit log** — every state change, filterable, with CSV export
![Audit log](docs/screenshots/03-audit-log.png)

**Result publication** — the Registrar's queue; teachers cannot publish
![Result publication](docs/screenshots/04-result-publication.png)

**Attendance** — teacher-scoped to their own sections
![Attendance](docs/screenshots/06-attendance.png)

**Student results** — published grades and CGPA
![Student results](docs/screenshots/09-student-results.png)

**REST API** — Swagger UI with bearer authentication
![Swagger](docs/screenshots/11-swagger-api.png)

</details>

All screenshots are captured from a seeded Development database.

## Notable engineering decisions

- **`CrudServiceBase<TEntity, TDto, TFormDto>`** removes seven near-identical service
  classes. Concrete services implement only their own filters, ordering, mapping and rules.
- **Ordering uses whitelisted lambdas**, never a runtime expression parser built from a
  client-supplied column name.
- **`SoftDeletableEntity` implements `ISoftDeletable`**, which is what the interceptor and
  the global query filter detect. `SoftDeleteContractTests` guards this so a future edit
  cannot silently turn soft delete into a hard delete.
- **Unique codes are enforced twice**: a friendly service check *and* a unique index, so
  concurrent requests cannot slip past application-level validation.
- **`AccessDenied` returns 200**, not 403, so the user sees an explanation instead of a
  raw error page.
- **Clock and claim constants live in Domain**, so Application and Infrastructure never
  reach outward for them.
- **Schedule persistence uses EF entry state, not `Id == Guid.Empty`.** Entity Ids are
  generated in the base constructor, so a brand-new `ClassSchedule` never has an empty Id and
  cannot be told apart from a loaded one by inspecting the key — the original check would have
  sent every insert down the `Update` path and thrown a concurrency exception.
- **Timetable ownership is resolved from claims**, never from a route or form value, so a
  signed-in teacher cannot read another teacher's timetable by editing the URL. Management
  actions are additionally hidden in the view, but the real enforcement is the policy.
- **Collected form fields must match the action's parameter path.** The attendance sheet
  posts `Entries[0].Status`, but the action binds an `AttendanceSheetFormDto` parameter, so
  the fields need a `Form.` prefix. Without it model binding silently drops every entry and
  the sheet saves with zero records — a green page showing "0 students recorded" rather
  than an error.
- **The mark-entry grid posts the whole table as one form.** It originally put a form in each
  row's last column and posted the *stored* marks as hidden fields, because a `<form>` cannot
  wrap inputs sitting in sibling `<td>` elements. Every edit was therefore discarded and the
  page still reported "Marks saved". One form around the table makes the submitted values the
  visible ones by construction — the comment in `Marks.cshtml` explains why the per-row
  approach cannot work.
- **The entry index counts editable rows, not table rows.** Posting `Entries[2]` with nothing
  at 0 and 1 makes model binding materialise the gaps as default entries, whose empty
  `ResultId` is then rejected as "not enrolled" — so publishing one student would break the
  save for everyone else in the section.
- **An EF query cannot filter on an in-memory collection's members.** `models.Any(m => m.Id ==
  r.Id)` compiles cleanly and throws only at runtime, returning a 500 on the first save of
  every section. The ids are materialised to a list and matched with `Contains`.
- **A LINQ `Sum` misses the change tracker.** Deriving a fee sheet's paid total with a plain
  `db.Payments.SumAsync(...)` ignores rows added in the same method, and counts rows just
  marked `Reversed` in memory but still `Recorded` on disk. Both directions left the sheet
  disagreeing with its own payment rows: a payment existed while the balance never moved, and
  a reversal left the student still charged. `RecalculateSheetAsync` now folds in locally
  tracked additions and status changes. **Any "recompute this total" query needs this.**
- **Unique indexes need a friendly check in front of them.** A duplicate bank reference or a
  second copy of the same bursary surfaced as a raw 500 because `DbUpdateException` has no case
  in the exception mapper. Both are now caught first and returned as 409s with a message that
  says what to do, matching how `RegistrationService` handles unique violations.
- **`WithMany()` needs the collection named, or EF creates a duplicate foreign key.** With
  `NoticeRead.NoticeId`, `Notice.Reads`, `Payment.StudentFeeId` and `StudentFee.Payments` all
  declared, a bare `WithMany()` told EF there was no inverse, so it invented a shadow
  navigation and created a **second** FK (`NoticeId1`, `StudentFeeId1`) beside the real one.
  Rows landed in the shadow column while every query filtered on the declared property. For
  `NoticeRead` that meant no notice could ever be marked read; for `Payment` it meant a dead
  column with its own index. Nothing failed — the feature simply did not work. `ModelShapeContractTests`
  now fails the build if any shadow FK reappears.
- **`Task.WhenAll` over EF queries fails at runtime.** Every repository call in a request
  shares one scoped `DbContext`, and EF forbids concurrent use of it: *"A second operation was
  started on this context instance."* The notification feed awaited its four queries in
  parallel and 500'd on every page load. Repository calls must be awaited sequentially.
- **The registrar had no reachable publish page.** Publication lived only on a teacher's
  mark-entry grid, which is owner-scoped and refuses to load for anyone but that section's
  teacher — so the role whose entire job is publishing had nowhere to publish from.
  `ResultPublication` is now its own queue.
- **`GetCompletedAttemptsAsync` was a stub returning an empty list** from Phase 4, marked
  "honest until grading exists". Once grading landed, the stub meant the prerequisite rule
  could *never* pass — the feature was thoroughly unit-tested and permanently unreachable in
  the app. It now queries published results, grouped per course and reduced to the best
  attempt.
- **The minimum credit load is enforced on drop, not on add.** Adding a course only raises a
  student's load, so checking the minimum there is unsatisfiable by construction: every course
  is blocked until the minimum is met, and the minimum can only be met by adding one. A
  student on 3 credits against a 9-credit minimum was permanently unable to register for
  anything.
- **Publication is a distinct permission from mark entry.** A teacher who could do both would
  make the registrar role redundant, so `PublishResults` is separate and enforced server-side.

## Hardening pass — what was broken and how it was found

Every claim below was reproduced before it was fixed, and each fix has a regression test or a
recorded verification step. This section exists because the earlier phases documented features
that did not actually work; the honest summary is that a green build and a passing suite had
hidden several of these.

### The test suite did not run without an environment variable

`AddInfrastructureLayer` read the connection string while services were still being registered,
which is *before* `WebApplicationFactory` applies its configuration overrides. It therefore
threw `Connection string 'DefaultConnection' is not configured` before any test could run, and
**all 32 integration tests failed** on a clean checkout. They passed only if
`ConnectionStrings__DefaultConnection` happened to be exported in the shell. The read now happens
inside the `AddDbContext` options callback, where the final configuration is available.

### Related names and child counts silently rendered as blank and zero

`MapToDto` read navigation properties (`entity.Department?.Name`, `entity.Students.Count`) from
entities loaded with `AsNoTracking()` and no `Include`, where those navigations are simply
unpopulated. The department screen reported **0 programs, 0 courses and 0 teachers for every
department** while the database held 2 programs, 8 courses and 2 teachers. `CrudServiceBase` now
declares an abstract `ProjectToDto`, so the counts are correlated subqueries evaluated by SQL.
Making it abstract is deliberate: an optional hook left the same bug reachable by omission.

### Six modules had no screens

Courses, Programs, Semesters, Classrooms, Students and Teachers had services, DTOs, EF
configuration and seed data, but no controllers or views — so they were unreachable. All six now
have list, create/edit and delete screens, with a department → program → batch cascade on the
student form.

### Three features were implemented, tested and unreachable

- **PDF export.** `IPdfGenerator` had no caller. Transcript and fee-statement downloads are now
  wired through `IReportService`, with the student id resolved from the principal.
- **Exam attendance eligibility.** `Exam.RequiresAttendanceEligibility` was a stored setting no
  code read; `IsEligible` was hardcoded `true`. Eligibility is now a SQL aggregate against the
  same threshold the attendance screen warns against.
- **Audit retention.** The purge worked but nothing scheduled it, so `AuditLogs` grew without
  bound. A `BackgroundService` now sweeps on a daily timer.

### Security findings from an independent audit

| Severity | Finding |
|---|---|
| High | **Exam edit IDOR.** `SaveExamAsync` validated only the form's `OfferingId`, so any teacher could retitle, reschedule, cancel or publish another section's exam by posting its id alongside an offering they did own. Now checked against the exam's own stored offering. |
| High | **Password-reset token in the log.** Base64Url is reversible, not encrypted, and Serilog writes `Information` to console, file and SQL — so anyone with log access could reset any account, SuperAdmin included. The token now goes through `IEmailSender` and is never logged. |
| Medium | **`IsActive` unenforced** on the cookie login path, so deactivating an account did not deny web access. |
| Medium | **Attendance report IDOR.** Any teacher could read any section's roster by editing `?offeringId=`. |
| Medium | **The web login was unthrottled** — only `/api/auth` opted into the limiter. Both now do, partitioned by client address so one attacker cannot lock everyone out. |
| Medium | **Refresh-token reuse was undetectable**: `ReplacedByTokenId` was declared for exactly that purpose and never written. |
| Medium | **`DepartmentAdmin` ignored its own department claim** on every list screen. |
| Low | `javascript:` URIs accepted in a notice link; one download path skipped the filename sanitiser; storage containment used a prefix test that accepts `C:\storage-evil` as inside `C:\storage`. |

### Correctness findings from an independent audit

| Severity | Finding |
|---|---|
| Critical | **A scholarship could exceed the unpaid balance.** Capping at `total − discounted` ignored payments, so on a 50,000 sheet with 20,000 paid a 40,000 bursary applied in full; the balance floors at zero, so 10,000 vanished with no credit record. |
| High | **Fee statement contradicted itself** — "Total billed" was reconstructed as `owed + discounted + paid`, which prints 60,000 for a 50,000 sheet once anything is over-covered. |
| High | **Finance ledger used an unfloored balance**, showing −10,000 on a sheet the student's own page showed as 0.00, and understating total outstanding. |
| High | **Student dashboard fee tile reported one arbitrary sheet**, because it grouped by the sheet's own id and took the first group. |
| High | **Save responses carried blank related names**, because create/update mapped from an entity loaded without its navigations. |
| Medium | **The grade-band fallback returned the highest band for any unmatched mark**, so on a scale whose lowest band starts above zero a 10% score became A+/4.00. |

Both audits also confirmed several areas were sound and said so rather than padding: no SQL
injection, no mass assignment, no committed secrets, CSRF covered on every state-changing action,
no exploitable XSS sink, solid upload validation, and — checked specifically — correct half-open
interval logic in both conflict detectors, credit-weighted GPA, and a `RecalculateSheetAsync`
that already folds in change-tracker state.

## Known limitations

- Docker is not installed on this machine, so `docker compose up` has not been executed
  locally. The Dockerfile's build step and the published app were verified natively — see
  [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) for exactly what was and was not checked.
- `CourseOffering` has no standalone admin CRUD screen; offerings are managed through
  academic setup and are selectable from the schedule builder's picker.
- Exam eligibility for students is now enforced against the configured attendance threshold, but
  `Exam.SeatNumber`-style per-student seating allocation is still not modelled — the `ExamSeat`
  table exists and is unused.

The four items previously listed here — six modules with no screens, an uncalled `PdfGenerator`,
an unscheduled retention purge and hardcoded exam eligibility — were all fixed in the hardening
pass described below.

## Quick start

```bash
# 1. Point the app at your SQL Server instance (PowerShell)
$env:ConnectionStrings__DefaultConnection = "Server=.\SQLEXPRESS;Database=CampusConnect;Trusted_Connection=True;TrustServerCertificate=True"

# 2. Create the database from migrations
dotnet ef database update --project CampusConnect.Infrastructure --startup-project CampusConnect.Web

# 3. Supply secrets (never committed). The demo password is optional; without it only
#    roles are seeded and no shared credential exists.
$env:SeedOptions__DemoPassword = "<your-password>"
$env:Jwt__SigningKey = "<at-least-32-characters>"

# 4. Run
dotnet run --project CampusConnect.Web
```

Then open `https://localhost:<port>`. Health probe: `GET /health`. Swagger: `/swagger`.

The connection string is deliberately **not** committed. Supply it with user-secrets
or the environment variable above; EF commands fail loudly if it is missing rather
than silently targeting a different database.

### With Docker

```bash
cp .env.example .env        # set a strong SA password and a 32+ char JWT key
docker compose up --build
```

Opens on <http://localhost:8080>. Migrations and demo seeding both run on first boot, and both
are opt-in flags — see [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md).

## Security

`docs/SECURITY-CHECKLIST.md` reviews every control and names the code or test that proves it.

### Upload safety

Uploads are the largest attack surface, and the rule is narrow: **the client controls the file
name, the declared content type and the bytes — only the bytes are trustworthy.**

- **Extension allow-list.** 15 executable and script types are refused (`.aspx`, `.php`, `.exe`,
  `.svg`, `.html`, …) regardless of what the bytes claim.
- **Content signature checked.** A Windows PE renamed to `.pdf` passes the extension check and is
  caught by the magic number instead.
- **Stored name randomised.** `{guid}{extension}` — the client name never touches disk, so a
  download-only endpoint cannot become a directly reachable one.
- **Storage outside `wwwroot`.** Files are served only through an authorized action.
- **Served content type is derived, never echoed.** This one was a real bug: a submission's stored
  `ContentType` held the *browser's* claim, so a student could upload a file declaring `text/html`
  and have the download render it in the app's own origin — stored XSS with the victim's session.
  `StoredFileContentType` derives the type from the extension and forces anything not provably
  inert to `application/octet-stream`.
- **CSV formula injection neutralised** with a leading apostrophe, so a note field cannot execute
  when finance opens an export in Excel.

### Known limitations

Stated rather than buried:

- No CSP or `X-Frame-Options` headers yet — they belong with the reverse proxy configuration, and
  are listed as a production step in [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md).
- Rate limiting is per-process, so a multi-instance deployment needs a distributed store.
- `.txt` uploads are accepted on extension alone (no magic number exists), but are served as
  `text/plain`, which browsers do not execute.

### Verification

| Check | Result |
|---|---|
| `FileUploadSecurityTests` (22) | extension, signature, traversal, traversal-on-read, randomised names |
| `StoredFileContentTypeTests` (13) | no script or markup type is ever served inline |
| `ApiAuthorizationTests` (21) | role × endpoint matrix across all seven roles |
| `ApiAuthTests` (9) | wrong password, inactive account, user enumeration, garbage token |
| `AuditInterceptorTests` (10) | actor, correlation id, soft-delete classification, no self-audit |

---

## Testing

```bash
dotnet test                                    # 407 tests
.\test-coverage.ps1                            # with coverage + threshold gate
```

### What is covered

| Suite | Approach |
|---|---|
| Rule engines (registration, grading, attendance, fees, scheduling, exams, submissions, uploads) | Pure unit tests — no database, no mocks |
| Domain contracts (soft delete, model shape, paging, `Result`) | In-memory EF, asserts invariants that must never break |
| Architecture (dependency direction) | Reflection over assembly references |
| Services (dashboard, audit, CSV, PDF) | Hand-written stubs rather than a mocking framework, so assertions read as statements about behaviour |
| **Upload + content-type** (35) | Storage traversal, extension allow-list, magic numbers, XSS-safe response headers |
| **API auth** | `WebApplicationFactory` — the real pipeline, in-memory database |
| **API authorization** | Role × endpoint matrix over all seven roles |
| **Audit interceptor** (10) | In-memory EF with both interceptors registered |

### Integration tests

`ApiFactory` boots the genuine pipeline — routing, exception middleware, validation factory,
authorization filters and the rate limiter. A test that calls a controller method directly cannot
catch a broken pipeline, and all three Phase 14 authorization bugs were pipeline-level.

The role × endpoint matrix in `ApiAuthorizationTests` is the highest-value test in the suite: it is
a literal table of "who may do what", so a regression in any cell fails a named test instead of
surfacing as a support ticket.

**Limitation:** the in-memory database provider does not enforce relational constraints. These
tests prove application behaviour, not schema behaviour — anything depending on a unique index or
a foreign key still needs a real database.

### Coverage

```powershell
.\test-coverage.ps1 -Threshold 60      # override the default floor of 50
```

The script exits non-zero when coverage falls below the threshold, so CI can call it directly.

| Assembly | Coverage |
|---|---|
| CampusConnect.Infrastructure | 67.8% |
| CampusConnect.Application | 55.6% |
| CampusConnect.Domain | 52.1% |
| CampusConnect.Web | 28.3% |
| **Overall** | **58.6%** |

EF migrations and the model snapshot are **excluded**. They are ~28,000 lines of generated code
that only executes against a real database; including them made the headline read 5.8% when the
hand-written logic was at 35%. The exclusion lives in `coverlet.runsettings` because coverlet is a
runtime collector and ignores `ExcludeByFile` in the project file.

**Weakest areas** (candidates for the next pass): `LocalFileStorage` and `AuditWriter` at 0%, the
MVC controllers, and the seeders.

### Bugs these tests caught

Two shipped defects that looked correct:

1. **Every soft delete was audited as `HardDeleted`.** EF runs `SavingChanges` interceptors in
   *reverse* registration order, so the audit interceptor ran before the soft-delete conversion.
   The rows were plausible, which is what made it silent. `ResolveAction` now classifies on entity
   type rather than on the state EF happens to report.
2. **JWT validation parameters were captured before configuration overrides applied.** Validation
   now resolves `IOptions<JwtOptions>`, so minting and validation cannot disagree.

---

## Third-party licences

| Package | Licence | Note |
|---|---|---|
| QuestPDF | Community | Free for individuals and organisations below USD 1M annual revenue. **A commercial deployment must purchase a licence** — see `Directory.Packages.props`. |
| Mapster | MIT | Chosen over AutoMapper, whose MIT line is EOL and affected by CVE-2026-32933. |
| Serilog | Apache-2.0 | |
| Chart.js 4.4.7 | MIT | Vendored under `wwwroot/lib/`, licence included. |

QuestPDF is the one constraint worth knowing before deploying this anywhere real. iText was
rejected because it is AGPL and would have obliged the whole project to AGPL; DinkToPdf was
rejected because it shells out to a native `wkhtmltopdf` binary and fails on hosts without it.

---

## Documentation index

| Document | Purpose |
|---|---|
| [docs/PHASE-00-PLANNING.md](docs/PHASE-00-PLANNING.md) | Vision, scope, complete feature list, module breakdown, NFRs |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | Layering, dependency rules, patterns, cross-cutting concerns |
| [docs/DATABASE-DESIGN.md](docs/DATABASE-DESIGN.md) | Entity catalog, relationships, constraints, ER diagram |
| [docs/ROLE-PERMISSION-MATRIX.md](docs/ROLE-PERMISSION-MATRIX.md) | Roles, policies, permission matrix |
| [docs/FOLDER-STRUCTURE.md](docs/FOLDER-STRUCTURE.md) | Complete target folder structure |
| [docs/TECH-STACK-AND-PACKAGES.md](docs/TECH-STACK-AND-PACKAGES.md) | Stack, pinned NuGet packages, licensing notes, exclusions |
| [docs/ROADMAP.md](docs/ROADMAP.md) | Phases 0–18: deliverables, migrations, verification checklists |
| [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) | Docker, Compose, configuration reference, production checklist |
| [docs/SECURITY-CHECKLIST.md](docs/SECURITY-CHECKLIST.md) | Controls, what enforces each one, and what is **not** covered |
| [docs/PORTFOLIO.md](docs/PORTFOLIO.md) | CV bullets, interview talking points, LinkedIn copy, presentation outline |
| [CONTRIBUTING.md](CONTRIBUTING.md) | How to propose a change: build, test and coverage rules |
| [SECURITY.md](SECURITY.md) | Reporting a vulnerability; what is and is not covered |

---

## Solution at a glance

```text
CampusConnect.Web             →  ASP.NET Core MVC + Web API + SignalR host
CampusConnect.Application    →  Use-cases, services, DTOs, validators, abstractions
CampusConnect.Domain          →  Entities, enums, value objects, domain rules (zero deps)
CampusConnect.Infrastructure →  EF Core, Identity, repositories, external services
CampusConnect.Tests           →  xUnit unit + integration tests
```

Dependency direction is strictly inward:

```text
Web → Application → Domain ← Infrastructure
```

The `Domain` project references **nothing**. `Infrastructure` implements the
abstractions declared in `Application`, so the dependency never points the wrong way.

---

## Modules

Identity & Access · Academic Structure · People (Students / Teachers) ·
Course Registration · Scheduling · Attendance · Assignments · Examinations ·
Results & Grading · CGPA & Transcript · Fees & Scholarships · Notices ·
Real-time Notifications · Study Materials · Dashboards & Analytics ·
Audit Logging · Reporting · REST API.

### Implemented so far

| Module | Status |
|---|---|
| Identity & Access | ✅ 7 roles, cookie + JWT, 14 policies, lockout, password reset |
| Academic Structure | ✅ Departments, Programs, Batches, Semesters, Classrooms, Courses, prerequisites, curriculum |
| People | ✅ Students, Teachers with department/program/batch links |
| Course Registration | ✅ 8-rule engine, live credit load, add/drop with window enforcement |
| Class Scheduling | ✅ 6-rule conflict engine, admin schedule builder, teacher/student timetables |
| Attendance | ✅ 5-status model, teacher marking UI, per-course percentages, low-attendance warnings |
| Assignments | ✅ deadline policy, file upload/download, re-submission, grading with marks validation |
| Exams & Results | ✅ exam scheduling with conflict detection, configurable grade scale, mark entry, registrar publication, transcript, CGPA |
| Fees | ✅ itemised billing, fee structure templates, pure balance calculator, collection with unique receipts, reversal, scholarships, collection/outstanding ledger |
| Notifications | ✅ per-user notifications, live SignalR bell with unread badge, registrar broadcast notices with audience + expiry, publication triggers |
| Study Materials | ✅ per-course material, browse + search, audience-scoped downloads, signature-validated uploads, withdrawal |

## REST API

A JSON API sits alongside the MVC screens, sharing the same services and the same authorization
policies — so the two entry points cannot drift apart.

| Endpoint | Method | Policy |
|---|---|---|
| `/api/auth/login` | POST | anonymous, rate limited to 10/min |
| `/api/auth/refresh` | POST | anonymous, rate limited to 10/min |
| `/api/auth/revoke` | POST | bearer |
| `/api/students` | GET | `ViewReports` (staff) |
| `/api/students/{id}` | GET | `AnyAuthenticatedUser`, then self-or-staff |
| `/api/students` | POST/PUT/DELETE | `AdminOnly` |
| `/api/dashboard` | GET | `AnyAuthenticatedUser`, role-resolved |

### Response envelope

Every response — success and failure alike — has the same shape, so a client writes one branch:

```json
{
  "success": true,
  "message": null,
  "data": { "...": "..." },
  "errors": [],
  "correlationId": "065abcf87b1f4b9a88c7d303b977c9fb",
  "meta": { "pageNumber": 1, "pageSize": 25, "totalCount": 2, "totalPages": 1, "hasNext": false, "hasPrevious": false }
}
```

`data` is null on failure, `errors` is empty on success, and `meta` appears only on paged
endpoints. `correlationId` is on every response and matches the `X-Correlation-Id` response
header, so a user-reported failure traces straight to the server log.

Status codes carry meaning rather than being cosmetic: **400** validation (per-field errors in
`errors[].field`), **401** no token, **403** authenticated but not permitted, **404** not found
*or* not yours, **409** conflict, **422** business rule, **429** rate limited.

### Notable decisions

- **Model-binding failures are funnelled into the same envelope.** ASP.NET Core's default is RFC
  7807 `ProblemDetails`, which would force clients to write a second parser just for validation
  errors. `ApiValidation.InvalidModelStateResponseFactory` replaces it.
- **Out-of-scope records return 404, not 403.** A student requesting another student's id gets
  404, because a 403 would confirm the record exists and leak one bit per probed id. This mirrors
  the services' existing ownership rules.
- **`ApiListQuery` is separate from the application `ListQuery`.** Binding the latter from a query
  string would expose its derived `PageSizeSafe` and `Skip` properties as settable input.
- **Pagination is capped at 200 rows** by `PagedRequest.PageSizeSafe`, so `?size=1000000` returns a
  bounded page rather than exhausting memory.

### Verified against a running instance

Using a real SQL Server instance and seeded demo accounts:

| Check | Result |
|---|---|
| `POST /api/auth/login` | returns a bearer token |
| `GET /api/students` with no token | 401 |
| `GET /api/students` as student | 403 |
| `GET /api/students/{own id}` as student | 200 |
| `GET /api/students/{other id}` as student | 404 (no existence leak) |
| `GET /api/students/{any id}` as admin | 200 |
| `GET /api/dashboard` per role | correct variant for all 6 roles |
| Invalid payload | 400 with per-field errors |
| Duplicate student number | 409 with `duplicate_number` |
| Repeated bad logins | 401 → 423 lockout → 429 rate limited |
| Swagger "Authorize" | attaches the bearer token |

---

## Study materials

Files live outside `wwwroot` under a randomised name, and **only** a material id ever appears in
a URL. There is no route that maps to a disk path, so a stored file cannot be reached by guessing
it or by appending a relative path — the sole way to retrieve one is an authorised request for its
id, which the access rules have already approved.

- **Content signature, not just extension.** An uploaded file's leading bytes are checked against
  the extension's magic number. Both the extension and the browser-supplied content type are
  attacker-controlled, so `payload.exe` renamed to `notes.pdf` and declared `application/pdf`
  passes every check *except* the one that reads the bytes. Formats with no magic number (`.txt`)
  are accepted on their extension, and the code says so rather than implying a check it lacks.
  The content type used in the response is resolved from the extension, never taken from the client.
- **Audience is resolved in SQL, not in memory.** `Everyone` / `Students` / `Teachers` /
  `EnrolledOnly` are pushed into the query, so a restricted material is never loaded into the
  process at all. `EnrolledOnly` tests the offering's teacher and the live course roll, so a
  student who drops the course immediately loses access — verified by flipping one registration
  and watching the download start redirecting.
- **Not-found and not-yours are the same response.** A download for a material the caller may not
  have returns "not found, or not available to you" and a redirect. Distinguishing the two would
  confirm to a prober that the material exists.
- **Withdrawal hides before it deletes.** The row is archived first, so a storage failure leaves
  an invisible record rather than a visible material pointing at a missing file.

### Bugs found while building this

- **Writes and reads disagreed about the directory layout — Phase 7 was broken.** `SaveAsync`
  writes to `folder/yyyy/MM/`, but `OpenReadAsync` only ever looked in `folder/`. Every
  assignment attachment and submission therefore saved fine and could **never** be downloaded:
  the file existed, the row existed, and the lookup looked in the wrong place. Phase 11 hit it
  immediately. `ResolveSafePath` now checks the flat path and then the dated tree, with every
  candidate re-validated against the storage root.
- **A login id is not a teacher id.** `CourseOffering.TeacherId` points at the `Teacher` *entity*;
  the current user id is the `ApplicationUser`. Comparing them directly never matches, so every
  teacher was denied their own course material. Ownership is now resolved through
  `ApplicationUser.TeacherId`.
- **A method call inside a `Where` clause is not translatable.** EF Core translates the expression
  tree it is handed, not the bodies of methods called inside it — extracting the ownership test
  into a `Teaches(...)` helper compiled fine and then threw *"could not be translated"* on every
  download. The predicate is inlined deliberately, with a comment so it is not "tidied" back.
- **`TeacherIdentityLinkTests` now pins the two teacher ids.** The mistake above appeared four
  times before it was caught, because each occurrence type-checks and simply returns "no rows".
  The tests assert that `CourseOffering.TeacherId` is a real FK to `Teacher` while
  `ApplicationUser.TeacherId` stays a plain link column, so re-wiring either becomes a deliberate
  change rather than a silent one.

## Notifications and notices

Two distinct things, deliberately not merged:

- A **notification** is addressed to one user ("your results are published").
- A **notice** is a broadcast from the registrar to an audience, with an optional expiry.

- **The database row is the record; the push is a courtesy.** Every notification is written
  first, then pushed over SignalR. A user with no open tab still finds it in their feed, and a
  hub restart loses nothing. Pushing first would risk a toast for a notification that was never
  stored. Every push is also wrapped — a SignalR failure must never abort the business
  operation that triggered it.
- **Expiry is filtered at read time, not swept by a job.** A notice leaves every feed the
  moment it lapses, with nothing to run and no window where a stale notice is visible.
- **The badge counts unread notifications *and* unacknowledged notices**, using the same
  predicate as the feed it labels. A count derived from different rules than the list is how a
  badge ends up lying.
- **Read state is per user**, in its own table. A notice has many readers and each one's read
  state differs; a flag on the notice could only ever be all-or-nothing for the cohort.
- **Hub connections group by the authenticated claim**, never a query string — a connection
  parameter is attacker-controllable, so grouping on one would let any caller subscribe to
  another user's notifications.

## Fee rules

`FeeBalanceCalculator` is a **pure static class**, like every other engine in this project.
The amounts and today's date arrive as plain values, so every boundary is unit-testable.

- **Balance floors at zero.** A negative balance would display as "you owe −5,000", implying
  the university owes the student. A refund is a separate transaction with its own approval.
- **Overpayment is rejected, not clamped.** Silently reducing a 60,000 payment to the 25,000
  balance loses 35,000 with no record, and the finance officer is the only person who can see
  the intent.
- **Status is derived, never stored independently.** `Unpaid`/`PartiallyPaid`/`Paid`/`Waived`
  comes from the three amounts, so a status cannot disagree with the money that justifies it.
  The stored column is a cache; reads recompute.
- **A percentage bursary applies to the tuition portion only.** 25% of a 50,000 sheet that is
  40,000 tuition waives 10,000, not 12,500 — otherwise a merit bursary quietly funds lab fees.
- **Overdue means "past due *and* still owing".** A settled sheet with an old due date has
  nothing to chase.

The roadmap's worked example is a test:
`50,000 − 5,000 − 20,000 = 25,000` outstanding, status `PartiallyPaid`.

Payments are **reversed, never deleted** — a finance record that can vanish cannot be audited —
and each carries a unique, sequential receipt number (`RCP-2026-000042`). Gaps in the sequence
are visible, which is how a deleted record would be caught.

## Grading and CGPA

`GradeCalculator` is a **pure static class**, like every other rule engine in this project. The
service gathers marks and delegates; it holds no arithmetic of its own.

- **Band bounds are half-open** (`>= min and < max`), and the top band runs to 101 so a perfect
  score still lands in it. An exclusive upper bound on the top band would silently fail every
  student who scored 100.
- **Decimal arithmetic throughout.** Floating point drifts enough at these magnitudes to move a
  percentage across a band boundary and change a letter grade.
- **No results means null, not zero.** A student with nothing published sees `—`, not `0.00`.
  A zero would read as a real, terrible result rather than an absence of one.
- **GPA is credit-weighted** and rounded to two places at the end, not per-course.

| Component | Weight |
|---|---|
| Attendance | 10 |
| Assignment | 10 |
| Midterm | 20 |
| Final | 60 |

Marks above a component maximum are **rejected, not clamped** — silently reducing 99 to 60 would
hide a data-entry error from the teacher who made it.

The grid saves as one batch: every row is validated before anything is written, so a section is
never left half-saved, and a rejection names the student it applies to rather than failing
opaquely. `SaveMarksAsync` never sets a status to published — that is `PublishAsync`, and only
the registrar can call it.

**Publication is a separate, registrar-only step.** A teacher can enter marks but not release
them. Merging the two would make the registrar role redundant, and `AppPolicies.PublishResults`
is what actually enforces the split.

CGPA is computed on demand from published results and written back to `Student.CurrentCgpa` /
`CreditsEarned` as a cache. The cache is refreshed from the results, never the other way round,
so the two cannot disagree.

## Assignment submission rules

`SubmissionPolicy` is a **pure static class**. The timestamp is passed in rather than read, so
every boundary case is unit-testable. Four decisions carry the most weight:

- **The deadline is inclusive.** Work handed in at exactly the due moment counts as on time.
  An exclusive comparison would fail every student who submits in the final minute.
- **A late submission is recorded, not rejected**, when the assignment allows it. The rule
  blocks the upload only when `AllowsLateSubmission` is false.
- **A graded submission is final.** Allowing a re-upload would silently discard marks a
  teacher has already awarded.
- **Marks above the maximum are rejected, not clamped.** Silently reducing 12 to 10 would hide
  a data-entry mistake from the teacher who made it.

Re-submitting **updates** the existing row rather than inserting a second one, so a student
correcting a file cannot accumulate versions or trip the unique index. That update also clears
any previous marks, because the file the teacher read is no longer the file being assessed.

| Situation | Result |
|---|---|
| On or before the deadline | Accepted as `Submitted` |
| After the deadline, late allowed | Accepted as `Late` |
| After the deadline, late refused | Rejected with `deadline_passed` |
| Already graded | Rejected with `already_graded` |
| Nothing submitted | Grading rejected with `no_file_uploaded` |
| Marks above the maximum | Rejected with `marks_exceed_maximum` |

Files are stored **outside `wwwroot`** with randomised names, and are only reachable through a
controller action that re-checks ownership — the on-disk path is never exposed in a URL, and
`LocalFileStorage` rejects any candidate containing `..` or an absolute path.

## Attendance rules

`AttendanceCalculator` is a **pure static class**, like the registration and scheduling
engines. Two decisions are worth defending, because both are easy to get subtly wrong:

- **Excused absences are excluded from the denominator.** Seven present, one absent and two
  excused is 7/8 = 87.5%, not 7/10 = 70%. Counting an approved absence as a plain one
  punishes a student for a reason the institution has already accepted.
- **No data is not zero data.** A course with no sessions held reports **100% with an
  `Undetermined` standing**, not 0% with `Critical`. "We have not marked anything yet" and
  "this student never attended" are different facts, and conflating them would put every
  student into a warning state during the first week of term.

| Status | Attended | Counts in denominator |
|---|---|---|
| `Present` | ✅ | ✅ |
| `Late` | ✅ | ✅ |
| `Absent` | ❌ | ✅ |
| `Excused` | ✅ | ❌ |
| `NotRecorded` | ❌ | ✅ |

Standing compares the percentage against `AttendancePolicy:MinimumRequiredPercentage`
(default 75, bound from configuration). Sitting exactly on the minimum is **Safe**, not
`AtRisk` — a strict `>` comparison would flag a student who has precisely met the bar.

## Scheduling conflicts

`ScheduleConflictDetector` is a **pure static class**, like the registration engine: every
existing meeting is supplied as a plain value, so all six rules are unit-tested without a
database or a clock. The service only gathers data and delegates the decision.

| Rule | Behaviour |
|---|---|
| `invalid_time_range` | End is not after start; overlap maths is skipped entirely |
| `teacher_busy` | The teacher already teaches an overlapping section |
| `classroom_busy` | The room is already booked for an overlapping class |
| `section_busy` | The same offering already meets at that time |
| `classroom_too_small` | Room capacity is below the section's expected size |
| `room_type_mismatch` | A laboratory course booked into a non-laboratory room |

Overlap uses **half-open intervals**, so 09:00–10:00 and 10:00–11:00 do *not* conflict — the
difference between a usable timetable and one where every consecutive class is flagged. When a
slot is edited it is excluded from its own comparison, and the administrator can run a
"Check conflicts" pass before saving. Conflicts are re-evaluated inside `SaveAsync` rather
than trusted from the form, because another administrator may have booked the room in between.

## Course registration rules

`RegistrationRuleEngine` is a **pure static class**: no database, no clock, no framework.
Every input arrives as a plain value, so all 8 rules are unit-tested in isolation and the
engine is reusable for pre-flight checks and the API.

| Rule | Behaviour |
|---|---|
| `offering_not_open` | Offering cancelled or not yet open |
| `registration_closed` | Semester registration window closed (or emergency override) |
| `already_registered` | Duplicate prevented, backed by a unique index |
| `prerequisite_missing` | Required course never taken, or not passed |
| `prerequisite_grade_too_low` | Passed, but below the required grade point (e.g. needs B, got C) |
| `exceeds_maximum_credits` | Standard limit, or the reduced limit for probation students |
| `ineligible_status` | Suspended, withdrawn or graduated students |
| `section_full` | No seats remaining |

Curriculum mismatch is a **warning, not a block** — students legitimately take electives
outside their own program.

The engine returns **every** violation at once, so a student sees all their problems in
one message rather than fixing them one at a time.

### Why the minimum credit load is not an add-path rule

`below_minimum_credits` is enforced in `DropAsync`, not in the engine. Adding a course only
*raises* a student's load, so a minimum checked on that path can never be satisfied — every
course would be blocked until the minimum was met, and the minimum can only be met by adding
a course. A student holding 3 credits against a 9-credit minimum would be permanently unable
to register for anything.

The ceiling (`exceeds_maximum_credits`) is the credit rule that genuinely belongs on the add
path, and it is enforced there. Both directions carry a regression test.

## Seed ordering

Seeders depend on each other, and the order is not cosmetic:

```
IdentitySeeder → AcademicSeeder → ScheduleSeeder
              → RegistrationSeeder → AttendanceSeeder
              → AssignmentSeeder → ResultSeeder
              → FinanceSeeder → CommunicationSeeder
```

`RegistrationSeeder` exists because **three later seeders are meaningless without it** — an
attendance sheet needs a roster, an assignment only reaches enrolled students, and a result
belongs to a registration. Without it, a fresh clone silently produces an empty app.

`CommunicationSeeder` runs last because notifications and notices need demo accounts to
address. It deliberately seeds one notice **already expired**, which is the only way to show
the expiry rule working on a first run — a live-only set would leave an expired notice looking
like a bug the first time somebody filtered the feed.

It calls the real `RegistrationService` rather than inserting rows directly, so seeded data can
never contradict the rules the application enforces. A student blocked by a rule is logged and
skipped rather than failing startup: a partially seeded demo beats a database that will not
come up.

## Roles

`SuperAdmin` · `Admin` · `Registrar` · `DepartmentAdmin` · `Teacher` ·
`Student` · `FinanceOfficer`

## Authentication

One Identity store serves both surfaces:

| Surface | Mechanism | Endpoints |
|---|---|---|
| MVC UI | Secure cookie (`HttpOnly`, `SameSite=Strict`) | `/Account/Login`, `/Register`, `/Logout`, `/ForgotPassword`, `/ResetPassword`, `/ChangePassword` |
| REST API | JWT bearer (HS256, 15-min access token) | `POST /api/auth/login`, `/refresh`, `/revoke` |

Refresh tokens are opaque random values stored as **SHA-256 hashes**, rotated on every
use, and revocable server-side. Replaying a rotated token is rejected.

Authorization uses 14 named policies (`AppPolicies`) registered in one place, so no
controller contains an inline role string.

---

## Local environment (verified)

| Component | Version / status |
|---|---|
| .NET SDK | 10.0.103 |
| Runtime | ASP.NET Core 10.0.3 |
| Database | SQL Server Express (`MSSQL$SQLEXPRESS`, running) |
| Git | installed |
| Docker | not installed locally — see the verification note in [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) |

## Quick reference commands

```bash
dotnet build
dotnet run --project CampusConnect.Web
dotnet watch --project CampusConnect.Web
dotnet ef migrations add <MigrationName> --project CampusConnect.Infrastructure --startup-project CampusConnect.Web
dotnet ef database update --project CampusConnect.Infrastructure --startup-project CampusConnect.Web
dotnet test
```

## Demo accounts

Seven roles, each with one demo account, seeded by `IdentitySeeder` from the list in
`CampusConnect.Infrastructure/Data/Seeds/IdentitySeeder.cs`.

**The password is whatever you set in `SeedOptions__DemoPassword`** — it is never stored in
source, which is why there is no literal password below. Set it before starting the app:

```bash
# PowerShell
$env:SeedOptions__DemoPassword = "ChooseYourOwn!2026"
```

```bash
# Docker — put it in .env
SEED_DEMO_PASSWORD=ChooseYourOwn!2026
```

| Role | Email | What this role can do |
|---|---|---|
| SuperAdmin | `superadmin@campusconnect.test` | Everything, including user management and the audit log |
| Admin | `admin@campusconnect.test` | System administration and reference data |
| Registrar | `registrar@campusconnect.test` | Academic setup, schedules, **publishing results** |
| DepartmentAdmin | `deptadmin@campusconnect.test` | Own-department course and teacher management |
| Teacher | `teacher@campusconnect.test` | Own sections: attendance, assignments, grading |
| Student | `student@campusconnect.test` | Own registration, attendance, results, fees, materials |
| FinanceOfficer | `finance@campusconnect.test` | Fee sheets, payments, scholarships |

Sign in at `/Account/Login` with the email and that password. Full permission detail is in
[docs/ROLE-PERMISSION-MATRIX.md](docs/ROLE-PERMISSION-MATRIX.md).

> **Demo accounts are Development-only by design.** `SeedOptions__Enabled` defaults to `true`
> in Development and `false` everywhere else, so a Production database never gets accounts
> sharing one known password. Every seeded user is flagged `IsDemoAccount = true`.
>
> The seven **roles** are seeded independently of the password, so enabling seeding in Production
> still gives you something to assign real accounts to without creating demo users. Without a
> demo password you get roles and reference data but **no users** — see
> [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md).

