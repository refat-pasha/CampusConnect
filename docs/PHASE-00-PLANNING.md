# Phase 0 — Project Planning

## 1. Product vision

CampusConnect is a **University ERP + Student Portal**: one platform that connects
students, teachers, department administrators, the registrar, finance staff and the
super admin around a single source of truth for academic and administrative data.

The product answers three questions that real universities cannot answer from spreadsheets:

1. **Where does this student stand?** → degree progress, CGPA, attendance risk, dues.
2. **Can this student register for this course?** → prerequisites, credit limit, window, status.
3. **Can this class actually run at this time?** → teacher/room/section conflict detection.

Everything else exists to make those three answers accurate, live and auditable.

## 2. Goals

- **Centralize** academic, administrative and financial operations in one system.
- **Automate** rules universities currently enforce manually
  (prerequisites, credit caps, schedule conflicts, attendance risk, fee status).
- **Surface** status through role-specific dashboards instead of raw database tables.
- **Expose** the same capabilities through REST APIs so a mobile client is possible later.
- **Prove** engineering quality: Clean Architecture, automated tests, CI/CD, containerization.

## 3. Scope

### In scope
Student management · Teacher management · Department/Program/Course/Semester management ·
Course registration with prerequisite + credit validation · Class scheduling with conflict
detection · Attendance · Assignments and submissions · Examinations and invigilation ·
Results, configurable grading, GPA/CGPA, transcript · Fee and scholarship management ·
Notices and notifications · Real-time alerts via SignalR · Study materials ·
Role-based dashboards with analytics · Audit logging · Reporting with PDF/CSV export ·
REST API with OpenAPI · Unit and integration tests · Docker + CI/CD.

### Out of scope (deliberate)
Payroll, HR leave management, hostel/room allocation, library circulation,
admission entrance exams, video streaming, native mobile apps.

These are explicit exclusions, not oversights — each would dilute the focus from
"academic ERP core" to "everything a university does".

## 4. Complete feature list

### 4.1 Identity & access
- ASP.NET Core Identity on SQL Server
- 7 roles: SuperAdmin, Admin, Registrar, DepartmentAdmin, Teacher, Student, FinanceOfficer
- Cookie authentication (MVC) + JWT bearer (API) against one user store
- Register / Login / Logout / Forgot / Reset / Email confirm / Lockout
- Claims-based principal carrying role and permission claims
- Policy-based authorization (`AcademicRecords.Read`, `Fees.Manage`, …)
- Avatar upload, profile self-service
- JWT refresh-token rotation and revocation
- Rate limiting on auth endpoints, anti-forgery on MVC forms

### 4.2 Academic structure
- Departments (head of department, faculty/institute)
- Programs (level, duration, total credits required)
- Batches/cohorts (admission year → graduation year)
- Semesters with **academic calendar**: start/end, registration window, add/drop window, exam window
- Classrooms (building, capacity, room type)
- Courses (code, title, credits, contact hours, level, type, owning department)
- Course prerequisites (self-referencing many-to-many, minimum grade point)
- Curriculum mapping (course → program/semester, mandatory or elective)

### 4.3 Course registration
- Registration / add-drop inside the semester window
- Server-side rule engine returning **all** violations, not just the first:
  registration window · duplicate registration · prerequisite completion ·
  minimum grade point in prerequisite · credit limit · min/max credits ·
  curriculum match · academic probation block · hold block · offering capacity
- Section-level capacity and waitlisting
- Registration history with full audit trail

### 4.4 Scheduling
- Weekly timetable per offering: day, start/end time, room, section
- Conflict detection on three axes: **teacher**, **classroom**, **student section**
- Teacher workload report
- Student timetable and "today's classes" views

### 4.5 Attendance
- One attendance session per class meeting
- Bulk mark sheet (Present / Absent / Late / Excused)
- Per-course, per-semester and overall percentages
- Configurable low-attendance threshold with visual warning
- Eligibility rule: below threshold blocks exam sitting (registrar override)

### 4.6 Assignments
- Assignment with title, description, max marks, weightage, deadline, attachment
- Student submission with file upload, update-before-deadline, late flagging
- Status: NotSubmitted / Submitted / Late / Graded / Returned
- Teacher grading with marks and feedback
- Assignment analytics per course

### 4.7 Examinations
- Exam types: Midterm, Final, Quiz, Viva, Practical, Project
- Exam scheduling: date, window, duration, room, invigilator
- Invigilator conflict checks against class schedule
- Seat-allocation view per exam room

### 4.8 Results, grading, CGPA
- Assessment weightage model: attendance / assignment / midterm / final / presentation
- **Configurable** grade scale in the database (letter, min/max percentage, grade point) — never hardcoded in controllers
- Result computation: component marks → weighted total → percentage → grade band → grade point
- Result lifecycle: Draft → Published, with notification broadcast on publish
- Semester GPA and cumulative CGPA using `decimal` arithmetic (no floating point)
- Attempted / earned / failed / repeated credits
- Transcript with PDF export
- Degree progress tracker: required vs completed vs remaining credits, per-category breakdown, graduation eligibility

### 4.9 Finance
- Fee structures with itemized breakdown (tuition, lab, library, exam, transport, other)
- Per-student per-semester fee record with computed balance
- Payment recording with method, reference, receipt number, collector
- Status: Pending / PartiallyPaid / Paid / Overdue
- Scholarships, award, and automatic tuition waiver
- Finance reports: collection, outstanding, aging

### 4.10 Communication
- Notices with category, priority, audience targeting, publish and expiry dates
- Read/unread tracking per user
- In-app notification center with unread badge
- Real-time push via SignalR (result published, assignment posted, registration opening, payment received)

### 4.11 Study materials
- Teacher upload (PDF, DOCX, PPTX, XLSX, images) with size cap
- Validation by extension **and** MIME signature; randomized stored filename; stored outside `wwwroot`
- Authorized download through a controller action — never a direct path
- Browse by course/offering, search, download counter

### 4.12 Dashboards & analytics
- **Student:** CGPA, credits, attendance, current courses, upcoming exams, pending assignments, dues, notices
- **Teacher:** assigned courses, today's classes, student counts, pending grading, upcoming exams
- **Admin:** institution KPIs, enrollment trends, department distribution, grade distribution, fee collection, attendance health
- Chart.js visualizations; every widget backed by a query — no hardcoded numbers

### 4.13 Audit & reporting
- Audit interceptor capturing actor, action, entity, entity id, timestamp, IP, user agent, correlation id
- Audit log viewer with filters and CSV export
- Reports: students, attendance, registration, results, grade distribution, fee collection, outstanding fees, teacher workload, enrollment
- Export: PDF (QuestPDF), CSV

### 4.14 Platform
- REST API with JWT, DTO-only contracts, consistent envelope, OpenAPI with bearer auth
- Global exception handling middleware with correlation ids
- Serilog structured logging with a SQL sink
- Hangfire jobs (fee overdue reminders, notification digests, low-attendance alerts, audit retention)
- Cache abstraction for reference data (in-memory now, Redis-ready)
- xUnit unit + integration tests with Moq and WebApplicationFactory
- Dockerfiles, docker-compose with SQL Server, GitHub Actions CI

## 5. Module breakdown

| # | Module | Owns |
|---|---|---|
| M01 | Identity & Access | users, roles, tokens, lockout |
| M02 | Academic Structure | departments, programs, batches, semesters, classrooms |
| M03 | Course Catalog | courses, prerequisites, curriculum mapping |
| M04 | People | students, teachers |
| M05 | Enrollment | offerings, registrations, add/drop |
| M06 | Scheduling | class schedules, conflict detection |
| M07 | Attendance | sessions, records, percentage, eligibility |
| M08 | Assessment | assignments, submissions, grading |
| M09 | Examination | exams, invigilation, seats |
| M10 | Results & Grading | components, grade scale, results, GPA/CGPA |
| M11 | Transcript & Progress | transcript, degree progress |
| M12 | Finance | fee structures, fees, payments, scholarships |
| M13 | Communication | notices, notifications |
| M14 | Study Materials | materials, file storage |
| M15 | Dashboards & Analytics | KPIs, aggregates |
| M16 | Audit & Reporting | audit log, reports, exports |
| M17 | API Layer | REST controllers |
| M18 | Cross-cutting | logging, exceptions, caching, jobs, files |

## 6. Non-functional requirements

| Concern | Target |
|---|---|
| Performance | p95 page < 300 ms; paginated lists; `AsNoTracking` + projection on reads; no N+1 |
| Security | RBAC + policies, anti-forgery, secure cookies, JWT rotation, lockout, rate limiting, file validation, no secrets in source |
| Maintainability | thin controllers, business rules in services, DTOs at boundaries, SOLID, no duplicated rules |
| Testability | rule engines are pure and unit-testable; integration tests against a real SQL Server test DB |
| Scalability | stateless API, cached reference data, background jobs off the request thread, indexed queries |
| Accessibility | semantic HTML, labelled controls, keyboard navigable, visible focus, AA contrast |
| Responsiveness | sidebar collapses to off-canvas drawer; tables become stacked cards under 768 px |

## 7. Risks and mitigations

| Risk | Mitigation |
|---|---|
| Scope explosion | phased roadmap, strict in-scope list, each phase independently demonstrable |
| N+1 in dashboards | dedicated projection queries returning DTO shapes; integration tests asserting query counts |
| Rules scattered | one rule engine per domain: RegistrationRuleEngine, GradingEngine, ConflictDetector, AttendanceCalculator |
| Secrets in repo | `appsettings.Development.json` + user-secrets; connection strings and JWT keys from configuration/env |
| Weak demo credentials | seeded dev-only passwords, clearly labelled, excluded from production seeding |
| SQL Server unavailable locally | docker-compose SQL in CI; migrations run in the pipeline |

## 8. Demo accounts (development seed only)

| Role | Email |
|---|---|
| SuperAdmin | `superadmin@campusconnect.test` |
| Admin | `admin@campusconnect.test` |
| Registrar | `registrar@campusconnect.test` |
| DepartmentAdmin | `deptadmin@campusconnect.test` |
| Teacher | `teacher@campusconnect.test` |
| Student | `student@campusconnect.test` |
| FinanceOfficer | `finance@campusconnect.test` |

Passwords are **never committed**. Supply one via the environment variable and the
seeder creates the accounts on startup (Development only):

```powershell
$env:SeedOptions__DemoPassword = "<your-password>"
```

When that variable is absent the seeder creates only the **roles** and skips the demo
users entirely, so a clone without it has no shared credential.

## 9. Definition of done

- Build succeeds with zero warnings
- Migrations apply from an empty database with no manual SQL
- Seeded data lets you log in as every role and see a realistic dashboard
- Unit tests cover every business rule in Phase 15; integration tests cover auth and a full registration flow
- README complete: screenshots, ER diagram, install/deploy guide, demo accounts
- CI runs build + tests on every push