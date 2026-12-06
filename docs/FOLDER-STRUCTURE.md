# Folder Structure

Target layout, created progressively from Phase 1. `(…)` = illustrative subfolders.

```text
CampusConnect/
├── CampusConnect.sln
├── Directory.Build.props       (nullable, implicit usings, warnings-as-errors)
├── Directory.Packages.props    (central package management)
├── .editorconfig
├── .gitignore
├── global.json                 (pin SDK 10.0.103)
├── README.md
│
├── CampusConnect.Domain/                 ← zero dependencies
│   ├── Entities/
│   │   ├── Academics/       Course, CourseOffering, ClassSchedule, Semester, Program
│   │   ├── People/          Student, Teacher
│   │   ├── Enrollment/      CourseRegistration
│   │   ├── Assessment/      Assignment, AssignmentSubmission, Exam, ComponentScore
│   │   ├── Results/         Result, GradeScale, GradeBand, SemesterGpa
│   │   ├── Finance/         StudentFee, Payment, Scholarship
│   │   ├── Communication/   Notice, Notification
│   │   ├── Documents/       StudyMaterial, Document
│   │   └── System/          AuditLog, SystemSetting, BackgroundJobLog
│   ├── Enums/
│   ├── Common/              BaseEntity, AuditableEntity, SoftDeletableEntity, Result
│   ├── ValueObjects/        Money, GradePoint, Percentage, CreditHours
│   ├── Exceptions/          BusinessRuleException, EntityNotFoundException, ConflictException
│   └── Events/              DomainEvents (ResultPublished, FeeOverdue…)
│
├── CampusConnect.Application/
│   ├── Interfaces/          IRepositories, IUnitOfWork, ICurrentUser, IFileStorage,
│   │                        ICacheService, IEmailSender, INotificationService,
│   │                        IRealtimeNotifier, IPdfGenerator, ICsvExporter, IDateTimeProvider
│   ├── Services/
│   │   ├── Academic/        DepartmentService, ProgramService, CourseService, SemesterService
│   │   ├── People/           StudentService, TeacherService
│   │   ├── Enrollment/       RegistrationService
│   │   ├── Scheduling/       ScheduleService
│   │   ├── Attendance/       AttendanceService
│   │   ├── Assessment/       AssignmentService, ExamService
│   │   ├── Results/          ResultService, TranscriptService, ProgressService
│   │   ├── Finance/          FeeService, PaymentService, ScholarshipService
│   │   ├── Communication/    NoticeService, NotificationService
│   │   ├── Materials/        StudyMaterialService
│   │   ├── Analytics/        DashboardService, ReportService
│   │   └── Audit/            AuditService
│   ├── Rules/                ← pure, unit-testable rule engines
│   │   ├── RegistrationRuleEngine.cs
│   │   ├── ScheduleConflictDetector.cs
│   │   ├── GradingEngine.cs
│   │   ├── GpaCalculator.cs
│   │   ├── AttendanceCalculator.cs
│   │   ├── FeeBalanceCalculator.cs
│   │   └── DegreeProgressCalculator.cs
│   ├── DTOs/                 Shared/, Academics/, Students/, Teachers/, Enrollment/
│   ├── Validators/           FluentValidation validators per DTO
│   ├── Mapping/              AutoMapper profiles per module
│   ├── Common/               PagedResult, Sorting, FilterOptions, Result extensions
│   ├── Options/              RegistrationPolicyOptions, GradingPolicyOptions
│   └── DependencyInjection.cs
│
├── CampusConnect.Infrastructure/
│   ├── Data/
│   │   ├── AppDbContext.cs
│   │   ├── AppDbContextFactory.cs          (design-time factory)
│   │   ├── Configurations/                 IEntityTypeConfiguration per entity
│   │   ├── Interceptors/                   AuditSaveChangesInterceptor, SoftDeleteInterceptor
│   │   ├── Migrations/
│   │   └── Seeds/                          CampusConnectSeeder
│   ├── Repositories/         EfRepository<T>, StudentRepository, OfferingRepository
│   ├── Identity/             ApplicationUser, ApplicationRole, TokenService,
│   │                         CurrentUser, UserSeeder, authorization policies
│   ├── Services/             LocalFileStorage, MemoryCacheService, PdfGenerator,
│   │                         CsvExporter, EmailSender, HangfireJobs/
│   └── DependencyInjection.cs
│
├── CampusConnect.Web/
│   ├── Controllers/          Account, Dashboard, Students, Teachers, Departments,
│   │                         Programs, Courses, Semesters, Registration, Schedules,
│   │                         Attendance, Assignments, Exams, Results, Fees, Payments,
│   │                         Notices, Notifications, Materials, Reports, Audit, Profile
│   ├── Controllers/Api/      Auth, Students, Teachers, Departments, Programs, Courses,
│   │                         Semesters, Registrations, Attendance, Assignments, Exams,
│   │                         Results, Fees, Notifications
│   ├── Areas/Admin/          (optional admin area views)
│   ├── ViewModels/           Account/, Dashboard/, Academics/, Students/, Enrollment/
│   ├── Views/
│   │   ├── Shared/           _Layout, _Sidebar, _Topbar, _Pagination, _Toast,
│   │   │                     _EmptyState, _ConfirmModal, _ValidationScriptsPartial
│   │   ├── Account/, Dashboard/, Students/, Teachers/, Academics/, Registration/,
│   │   │  Scheduling/, Attendance/, Assignments/, Exams/, Results/, Finance/,
│   │   │  Notices/, Materials/, Reports/, Audit/, Errors/
│   ├── Hubs/                 NotificationHub.cs
│   ├── Middleware/           GlobalExceptionHandler, CorrelationId
│   ├── Filters/              AuditActionFilter
│   ├── Helpers/              PaginationTagHelper, BreadcrumbTagHelper, RoleGateTagHelper
│   ├── wwwroot/
│   │   ├── css/site.css, theme.css, print.css
│   │   ├── js/site.js, dashboard.js, registration.js, attendance.js, timetable.js
│   │   ├── lib/              bootstrap, jquery, chart.js, bootstrap-icons (libman/CDN)
│   │   └── images/
│   ├── appsettings.json
│   ├── appsettings.Development.json
│   ├── Program.cs
│   └── Dockerfile
│
├── CampusConnect.Tests/
│   ├── Unit/
│   │   ├── Rules/            RegistrationRuleEngineTests, GpaCalculatorTests,
│   │   │                     GradingEngineTests, ScheduleConflictDetectorTests,
│   │   │                     AttendanceCalculatorTests, FeeBalanceCalculatorTests,
│   │   │                     DegreeProgressCalculatorTests
│   │   ├── Services/         RegistrationServiceTests, ResultServiceTests, PaymentServiceTests
│   │   └── Validators/
│   ├── Integration/
│   │   ├── Auth/             LoginAndAuthorizationTests
│   │   ├── Registration/     RegistrationFlowTests
│   │   ├── Results/          ResultPublicationTests
│   │   ├── Infrastructure/   CustomWebApplicationFactory, TestDatabaseInitializer
│   │   └── Architecture/     CleanArchitectureTests (reference-rule enforcement)
│   └── Common/               TestDataBuilder, AuthHandler, TestConstants
│
├── db/                       migrate.sql, seed.sql (generated scripts)
├── docker/                   sql/init.sql
├── .github/workflows/        ci.yml, docker-publish.yml
└── docs/                     planning + documentation (this folder)
```

### Notes on conventions

- **`Student`/`Teacher` vs `ApplicationUser`**: Domain entities are academic records;
  `ApplicationUser` (Infrastructure) is the login record. Separating them means a student
  record survives a password reset, and Domain never references Identity.
- **`Rules/` is a separate folder on purpose** — it is the interview story of the project.
- **`wwwroot/uploads` is never used**; uploads live under `storage/uploads`, outside the web root.
- **`libman.json`** (or documented CDN refs) pins third-party front-end libraries for reproducibility.