# Development Roadmap

19 phases. Each phase ends with a working, demonstrable increment — never a half-built layer.

| Phase | Deliverable | Migration |
|---|---|---|
| 0 | Planning docs (complete) | — |
| 1 | Solution, projects, DbContext, DI, logging, exceptions | `InitialCreate` |
| 2 | Identity, roles, login/logout/reset, JWT, policies | Identity tables |
| 3 | Departments, Programs, Students, Teachers, Semesters, Courses, Prerequisites, Classrooms | `AddAcademicStructure` |
| 4 | Offerings, registration engine, add/drop | `AddEnrollment` |
| 5 | Scheduling, conflict detection, timetables | `AddScheduling` |
| 6 | Attendance sessions, marking, percentages, reports | `AddAttendance` |
| 7 | Assignments, submissions, uploads, grading | `AddAssignments` |
| 8 | Exams, marks, grading, GPA/CGPA, transcript | `AddExamsAndResults` |
| 9 | Fees, payments, scholarships, receipts, reports | `AddFinance` |
| 10 | Notices, notifications, SignalR | `AddCommunication` |
| 11 | Study materials, secure downloads | `AddMaterials` |
| 12 | Dashboards, KPIs, charts | — |
| 13 | Audit log viewer, reports, PDF/CSV export | `AddAudit` |
| 14 | REST API, DTOs, Swagger, API auth | — |
| 15 | Unit + integration tests | — |
| 16 | Performance, index, security hardening pass | index migration |
| 17 | Docker, docker-compose, GitHub Actions, deploy docs | — |
| 18 | README, diagrams, screenshots, CV/LinkedIn copy | — |

---

## Phase 1 — Solution setup

**Creates:** solution + 5 projects, references, `Directory.Build.props`, `Directory.Packages.props`,
`global.json`, `AppDbContext`, base entities, repository interfaces, Serilog, global exception
middleware, correlation id, `Result<T>`.

**Migration:** `dotnet ef migrations add InitialCreate`

**Verify:** `dotnet build` clean; `dotnet run` starts and serves a themed placeholder page;
`/health` returns healthy; an unhandled exception renders an error view with a correlation id.

---

## Phase 2 — Authentication & authorization

**Creates:** `ApplicationUser`, `ApplicationRole`, role seeder, `AccountController` (login,
register, logout, forgot/reset, confirm email), cookie + JWT schemes, `TokenService`,
`CurrentUser`, policy registrations, layout with role-aware sidebar.

**Migration:** Identity schema.

**Verify:** register → verify email → login → role-based redirect; locked-out user after 5
failed attempts; JWT issued by `/api/auth/login` and accepted by a protected endpoint;
non-admin blocked from admin-only routes.

---

## Phase 3 — Core academic structure

**Creates:** Department, Program, Batch, Semester (with calendar windows), Classroom, Course,
CoursePrerequisite, ProgramCourse, Student, Teacher entities + configurations, CRUD screens with
search/filter/pagination, audit fields populated.

**Migration:** `AddAcademicStructure`

**Verify:** create a department → program → course → prerequisite chain; duplicate course code
rejected at DB level; soft delete hides the row from lists but keeps it in the audit log.

---

## Phase 4 — Course registration

**Creates:** `CourseOffering`, `CourseRegistration`, `RegistrationRuleEngine`, `RegistrationService`,
student registration UI with live credit total, eligibility panel, add/drop within the window.

**Migration:** `AddEnrollment`

**Verify:** registering `Advanced Database Systems` without `Database Systems` returns
"Prerequisite course not completed"; exceeding the credit cap is blocked; duplicate registration
is blocked; success adds credits and writes an audit entry.

---

## Phase 5 — Scheduling

**Creates:** `ClassSchedule`, `ScheduleConflictDetector`, admin CRUD, student timetable,
teacher timetable, "today's classes".

**Migration:** `AddScheduling`

**Verify:** assigning Monday 10:00–11:00 Room 401 to a second class is rejected for both
teacher conflict and room conflict; a non-overlapping time succeeds; half-open intervals
(09:00–10:00 vs 10:00–11:00) are allowed.

---

## Phase 6 — Attendance

**Creates:** `AttendanceSession`, `StudentAttendance`, `AttendanceCalculator`, teacher mark sheet,
student percentage view with low-attendance warning, attendance report.

**Migration:** `AddAttendance`

**Verify:** 8 present of 10 → 80%; re-marking replaces rather than duplicates; marking the same
session twice is rejected by the unique index; low-attendance alert job finds students under threshold.

---

## Phase 7 — Assignments

**Creates:** `Assignment`, `AssignmentSubmission`, upload validation service, teacher authoring,
student submission with deadline enforcement and late flag, grading UI, per-course analytics.

**Migration:** `AddAssignments`

**Verify:** submission before deadline → `Submitted`; after deadline → `Late` or rejected when
late submissions are disabled; resubmission updates the same row; an `.exe` renamed to `.pdf`
is rejected by MIME-signature validation.

---

## Phase 8 — Exams & results

**Creates:** `Exam`, `ExamSeat`, `AssessmentScheme`, `AssessmentComponent`, `GradeScale`,
`GradeBand`, `ComponentScore`, `Result`, `SemesterGpa`, `GradingEngine`, `GpaCalculator`,
`TranscriptService`, teacher mark entry, registrar publication, transcript PDF, degree progress page.

**Migration:** `AddExamsAndResults`

**Verify:** weighted total of 72/100 with the seeded scheme → correct percentage and grade band;
CGPA of 3.75/3.50/4.00/3.75 at 3 credits each = 3.75 (decimal-exact); unpublished results are
invisible to students; publishing raises a notification and updates `Student.CurrentCGPA`.

---

## Phase 9 — Fees

**Creates:** `FeeStructure`, `FeeItem`, `StudentFee`, `Payment`, `Scholarship`,
`StudentScholarship`, `FeeBalanceCalculator`, student fee view with itemized breakdown,
finance officer payment recording with receipt, scholarship award with tuition waiver,
collection and outstanding reports.

**Migration:** `AddFinance`

**Verify:** total 50,000 − discount 5,000 − paid 20,000 → balance 25,000, status
`PartiallyPaid`; overpayment rejected; overdue detection from `DueDate`; payment creates a
unique receipt number and an audit record.

---

## Phase 10 — Notifications & notices

**Creates:** `Notice`, `NoticeRead`, `Notification`, `NoticeService`, `NotificationService`,
`NotificationHub`, notification bell with unread count, publish triggers across the app.

**Migration:** `AddCommunication`

**Verify:** registrar publishes results → affected students get a database row **and** a live
SignalR toast; expired notices disappear from the feed; unread badge count matches the query.

---

## Phase 11 — Study materials

**Creates:** `StudyMaterial`, `LocalFileStorage`, upload/download endpoints, browse/search UI,
extension + MIME + size validation, randomized stored names.

**Migration:** `AddMaterials`

**Verify:** PDFs upload and download intact; oversized files rejected with a clear message;
the stored path is not reachable via a direct URL; a non-enrolled student cannot download.

**Status: ✅ Complete.** All four checks verified against a running instance: a seeded PDF
uploads and downloads byte-identical with its `%PDF-` header intact; the stored path returns 404
for every direct-URL probe; and dropping one course registration immediately denies the download.

Three real bugs were found and fixed while building this — a Phase 7 read/write path mismatch that
had made *every* attachment and submission undownloadable, a teacher-id/login-id confusion that
denied teachers their own material, and a method call inside a LINQ predicate that EF cannot
translate. See the README for the detail.

---

## Phase 12 — Dashboards

**Creates:** role-based dashboards, `DashboardService` projection queries, Chart.js widgets,
empty and loading states.

**Verify:** every KPI changes with seeded data; student dashboard shows only that student's
numbers; admin charts reflect real aggregates; pages render acceptably at 375 px width.

---

## Phase 13 — Audit & reporting

**Creates:** `AuditLog` viewer with filters, `ReportService`, `PdfGenerator`, `CsvExporter`,
transcript/receipt/report endpoints, retention job.

**Verify:** creating a course writes an audit row with actor, entity, id, IP, correlation id;
exported CSV opens with correct headers; generated PDFs render the student data correctly.

---

## Phase 14 — API layer

**Creates:** `/api/*` controllers, request/response DTOs, envelope
(`{ success, message, data, errors }`), API validation, Swagger with bearer auth, rate limiting.

**Verify:** `POST /api/auth/login` returns a token; `GET /api/students` requires a token;
invalid payload returns 400 with field errors; a business-rule failure returns 422 with a
violations array; Swagger "Authorize" works.

---

## Phase 15 — Testing

**Creates:** unit tests for every rule engine, service tests with mocks, validators, integration
tests for auth + registration + result publication, architecture reference test, coverage report.

Key suites:

```text
RegistrationRuleEngineTests
├── Register_WhenEligible_ShouldSucceed
├── Register_WhenPrerequisiteMissing_ShouldFail
├── Register_WhenPrerequisiteGradeTooLow_ShouldFail
├── Register_WhenCreditLimitExceeded_ShouldFail
├── Register_WhenAlreadyRegistered_ShouldFail
├── Register_WhenRegistrationWindowClosed_ShouldFail
└── Register_WhenStudentOnHold_ShouldFail

GpaCalculatorTests           • GradingEngineTests    • ScheduleConflictDetectorTests
AttendanceCalculatorTests    • FeeBalanceCalculatorTests • DegreeProgressCalculatorTests
```

**Verify:** `dotnet test` green; coverage at or above the agreed threshold; the architecture test
fails if `Domain` ever gains a project reference.

---

## Phase 16 — Performance & security review

**Creates:** index review, projection audit, query-count tests, caching, security checklist doc.

**Verify:** dashboard queries execute a bounded number of round trips; no endpoint leaks another
user's data; no stack traces in production responses; anti-forgery on MVC forms; uploaded files
cannot execute.

---

## Phase 17 — Docker & CI/CD

**Creates:** multi-stage `Dockerfile`, `docker-compose.yml` (app + SQL Server), `.dockerignore`,
`.github/workflows/ci.yml` (build, test, migration apply), deployment docs.

**Verify:** CI green on push; `docker compose up` yields a working app with a seeded database;
no secrets in the image or repository.

**Status (done):** all five artefacts exist. Verified natively — `dotnet publish` succeeds, the
published app starts in Production, applies all migrations and serves `/health`, both opt-in
switches behave, and no secret appears in the publish output.

**CI is now genuinely green** (run `47688569178`, both jobs): build with warnings as errors, the
coverage gate, and the migrations job applying all 11 migrations to a real SQL Server container
plus the `has-pending-model-changes` check. That job had never executed before — its service
container used a flag that does not exist (`--health-check`), so it failed during container init
on every push since Phase 17, including the October run. Two further defects only became visible
once it could run: the readiness check depended on an image-specific `sqlcmd` path, and the
migration step had no restore or build ahead of it.

**Still unverified:** `docker compose up` itself, because Docker is not installed on this
machine. The compose bring-up remains the outstanding check.

---

## Phase 18 — Portfolio preparation

**Creates:** final README (overview, features, architecture, ER diagram, screenshots,
installation, configuration, demo accounts, API docs, testing, Docker, deployment, future work),
CV bullet points, LinkedIn copy, presentation outline.

**Verify:** a stranger can clone → configure → run → seed → log in as any role in under
10 minutes using only the README.

---

## Working agreement

Each phase response follows: **what the feature does → architecture → affected files with exact
paths → complete file contents → migration steps → how to test it → verification checklist.**

Say `next` to proceed to the following phase, or `give complete file` for a full file
replacement.