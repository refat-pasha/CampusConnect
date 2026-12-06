# Architecture

## 1. Style

**Clean Architecture** (four layers) + a **single deployable host**.

The MVC UI and the Web API are two presentation surfaces over the same application
services. That keeps one business-logic implementation, avoids duplicating rules, and
still ships a REST API as required.

```text
┌──────────────────────────────────────────────────────┐
│  CampusConnect.Web            (ASP.NET Core host)    │
│  Controllers (MVC + API) · Views · ViewModels        │
│  SignalR hubs · Middleware · Static files             │
└───────────────┬──────────────────────────────────────┘
                │  depends on
┌───────────────▼──────────────────────────────────────┐
│  CampusConnect.Application                          │
│  Interfaces (service contracts)                      │
│  Services (use cases) · Rule engines                  │
│  DTOs · Validators · Mapping · Event contracts        │
└───────────────┬──────────────────────────────────────┘
                │  depends on
┌───────────────▼──────────────────────────────────────┐
│  CampusConnect.Domain                                │
│  Entities · Enums · Value objects · Domain exceptions │
│  ZERO external dependencies                           │
└───────────────▲──────────────────────────────────────┘
                │  implements abstractions
┌───────────────┴──────────────────────────────────────┐
│  CampusConnect.Infrastructure                        │
│  DbContext · EF configurations · Repositories         │
│  Identity · File storage · PDF/CSV · Cache · Jobs     │
└───────────────┬──────────────────────────────────────┘
                │
        ┌───────▼────────┐
        │   SQL Server   │
        └────────────────┘
```

**Dependency rule:** arrows point inward only. `Domain` references nothing at all —
no EF Core, no ASP.NET, no logging framework. `Infrastructure` depends on
`Application` + `Domain`, never the reverse. `Application` declares interfaces
(`IStudentRepository`, `IEmailSender`, `ICurrentUser`, …) that `Infrastructure` implements.

Verified mechanically in CI with the `CleanArchitecture.Tests` reference-rule test.

## 2. Layer responsibilities

### Domain (`CampusConnect.Domain`)
- Entity classes with private setters and behaviour methods
- Enums (`StudentStatus`, `AttendanceStatus`, `RegistrationStatus`, `FeeStatus`, …)
- Value objects: `Money`, `GradePoint`, `CreditHours`, `Percentage`
- Domain exceptions: `BusinessRuleException`, `EntityNotFoundException`, `ConflictException`
- No persistence attributes, no framework types

### Application (`CampusConnect.Application`)
- Service interfaces + implementations (one per module use case)
- **Rule engines** (pure, dependency-free, fully unit-testable):
  `RegistrationRuleEngine`, `ScheduleConflictDetector`, `GradingEngine`,
  `GpaCalculator`, `AttendanceCalculator`, `FeeBalanceCalculator`, `DegreeProgressCalculator`
- DTOs / view models for every boundary
- FluentValidation validators
- AutoMapper profiles
- Domain event contracts + notification abstractions

### Infrastructure (`CampusConnect.Infrastructure`)
- `CampusConnectDbContext` + per-entity `IEntityTypeConfiguration<T>`
- Repository implementations, `SaveChangesAsync` with audit + soft-delete interceptors
- ASP.NET Core Identity (`ApplicationUser`, `ApplicationRole`) + JWT token service
- File storage (local disk, abstraction-ready), QuestPDF report generation, CSV writer
- Cache implementation, Hangfire job setup, Serilog SQL sink wiring

### Web (`CampusConnect.Web`)
- MVC controllers + Razor views
- `api/` controllers returning envelopes
- SignalR `NotificationHub`
- Middleware: exception handling, correlation id, Serilog request logging
- View models, tag helpers, partials, wwwroot assets

### Tests (`CampusConnect.Tests`)
- `Unit/` — pure rule engines and services with mocked dependencies
- `Integration/` — `WebApplicationFactory` against a real SQL Server test database

## 3. Vertical slice example (how a feature flows)

```text
POST /registrations  (StudentController)
  → model binding + FluentValidation
  → IRegistrationService.RegisterAsync(studentId, offeringId)
      → RegistrationRuleEngine.Evaluate()      ← pure rules, unit-tested
      → IRegistrationRepository.Add()
      → IUnitOfWork.SaveChangesAsync()
      → IAuditService.RecordAsync()
      → INotificationService.CreateAsync() + IRealtimeNotifier.NotifyAsync()
  → Result<T> returned; controller maps to ViewResult or JSON
```

The controller never contains a rule; the rule engine never touches the database.

## 4. Key patterns

| Pattern | Where | Why |
|---|---|---|
| Result / OperationResult | Application | Business failures are expected outcomes, not exceptions |
| Repository | Read/write aggregates | Encapsulates queries, enables mocking, avoids N+1 |
| Unit of Work | `ApplicationDbContext` wrapper | One `SaveChangesAsync` per use case |
| Specification/query object | Complex filters | Reusable, composable, testable predicates |
| Global query filter | Soft delete | `IsDeleted` handled centrally, not per query |
| Strategy | Grading scale, fee calculation | Swap behaviour by configuration |
| Decorator | Caching, logging on services | Cross-cutting without touching core logic |
| Mediator-style dispatcher (light) | Validation pipeline | Consistent validation before execution |
| Fluent builder | Seeder | Readable, safe test data construction |

## 5. Cross-cutting concerns

### Authentication
- **MVC** → cookie authentication (`IdentityConstants.ApplicationScheme`)
- **API** → JWT bearer, symmetric signing key from configuration, 15-min access tokens + 7-day rotating refresh tokens stored server-side and revocable
- One `ApplicationUser` store shared by both schemes
- Security stamp invalidation on password change/role change

### Authorization
Policy-based, registered centrally in `AuthorizationServiceCollectionExtensions`:

```text
SuperAdmin-only
Admin-only
Registrar-only
Finance-only
DepartmentAdmin
Teacher
Student
Students.AccessOwnData          ← row-level ownership
Teachers.AccessOwnSections
Results.Publish
Fees.Manage
Audit.View
Reports.Export
```

Row-level rules are enforced in services (a service loads by `studentId` **from the
claims principal**, never from a client-supplied id) plus a global ownership policy.

### Error handling
`GlobalExceptionHandlerMiddleware` maps exceptions to `Result`:

| Exception | HTTP | Message |
|---|---|---|
| `ValidationException` | 400 | field errors |
| `BusinessRuleException` | 422 | rule violations list |
| `EntityNotFoundException` | 404 | friendly message |
| `ConflictException` | 409 | conflict detail |
| `UnauthorizedAccessException` | 403 | denied |
| unhandled | 500 | correlation id only |

Stack traces are logged, never returned in production.

### Logging (Serilog)
Console + rolling file + optional SQL sink. Structured properties:
`CorrelationId`, `UserId`, `Role`, `Entity`, `Action`. Never logs passwords,
tokens, or full national ID values.

### Caching
`ICacheService` abstraction, in-memory `IMemoryCache` implementation with TTL.
Used for grade scales, semesters, departments, programs — reference data read on
every page. Swappable to Redis without touching callers.

### Background work (Hangfire)
SQL Server storage, dashboard enabled in Development.

| Job | Schedule | Purpose |
|---|---|---|
| `OverdueFeeReminderJob` | daily 08:00 | notify students with overdue balances |
| `LowAttendanceAlertJob` | daily 08:30 | alert students/teachers below threshold |
| `RegistrationWindowReminderJob` | hourly | "registration opens/closes soon" |
| `NotificationDigestJob` | weekly | digest unread notifications |
| `AuditRetentionJob` | monthly | purge logs beyond retention |

All jobs are idempotent and run against injected services, never raw SQL.

### Real-time (SignalR)
`/hubs/notifications`, authenticated. Server→client `ReceiveNotification`.
Notifying groups: `user:{id}`, `role:{role}`, `course-offering:{id}`.

### File storage
`IFileStorage` abstraction → `LocalFileStorage` writing to a path **outside** `wwwroot`,
organized `uploads/{type}/{yyyy}/{MM}/{guid}.{ext}`. Downloads go through a controller
action with authorization, never a raw path. Metadata lives in `StudyMaterial`.

### Auditing & soft delete
`SaveChangesInterceptor` stamps `CreatedAt/CreatedBy/UpdatedAt/UpdatedBy` from
`ICurrentUser`, converts `Remove()` to `IsDeleted = true` for soft-deletable entities,
and writes an `AuditLog` row per changed entity. A `QueryFilter` hides deleted rows.

### Data access rules
- `AsNoTracking()` on all read paths
- `Select(...)` projections for lists and dashboards (never materialize whole graphs)
- Server-side pagination on every table
- `Include` used deliberately, max depth bounded
- `CancellationToken` threaded through all I/O
- Composite indexes on every foreign key and on `(Filter, Sort, Page)` query patterns
- `decimal(5,2)` for credits/grade points/money — never `float`/`double`

## 6. Design decisions and rationale

| Decision | Alternative | Rationale |
|---|---|---|
| 4 projects, one host | Microservices | A single ERP is transactional and cohesive; microservices would add distributed-transaction overhead with no benefit at this scale. Extract to services only where independent scaling is proven necessary. |
| Cookies for MVC + JWT for API | Session auth | CSRF-safe server-rendered pages, and a stateless API that a future mobile client can consume. |
| Configurable grade scale in DB | Hardcoded switch | Registrars change policy without a redeploy — and it is testable as data. |
| Pure rule engines | Rules in controllers/services | Deterministic, dependency-free, exhaustively unit-testable; the differentiator in an interview. |
| Repository + Unit of Work | Direct `DbContext` in controllers | Keeps EF out of the presentation layer and enables real mocking in tests. |
| Interceptor-based audit/soft delete | Manual audit calls in every service | Cannot be forgotten; uniform behavior across all modules. |
| `decimal` for money/grades | `double` | Avoids rounding drift in CGPA and fee balances. |
| Chunked file writes | Save to `wwwroot` | No executable path exposure; storage swappable. |

## 7. Request pipeline order

```text
1. CorrelationIdMiddleware      — assign/propagate correlation id
2. SerilogRequestLogging        — structured request/response log
3. ExceptionHandlerMiddleware   — map exceptions to Result, render error view
4. UseHttpsRedirection
5. UseStaticFiles               — css/js/images only
6. UseRouting
7. UseAuthentication           — cookie or JWT
8. UseAuthorization            — policies + role checks
9. Endpoint / MVC action
```