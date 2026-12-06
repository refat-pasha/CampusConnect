# Database Design

SQL Server · EF Core Code First · migrations only (no `EnsureCreated`).

## 1. Conventions

### Base entities

```text
AuditableEntity   → Id, CreatedAt, CreatedBy, UpdatedAt, UpdatedBy
SoftDeletableEntity → extends Auditable + IsDeleted, DeletedAt, DeletedBy
```

Applied where appropriate: `Auditable` on operational records, `SoftDeletable` on
business records where history matters (students, teachers, courses, programs,
registrations, fees, results, notices). **Never** soft-deleted: attendance records,
payments, audit logs, results.

### Data typing rules

| Data | Type | Reason |
|---|---|---|
| Credits | `decimal(3,2)` | allows 0.5 / 1.5 credit courses |
| GradePoint | `decimal(3,2)` | e.g. 3.75 |
| Money | `decimal(18,2)` | exact arithmetic |
| Percentage | `decimal(5,2)` | |
| Phone | `nvarchar(20)` | international format |
| Codes | `nvarchar(20)`, upper | indexed |
| Concurrency | `rowversion` on key tables | optimistic concurrency |

All `DateTime` values stored in UTC; displayed in campus local time.

### Delete behaviour

- Master data (departments, programs, courses, semesters) → `Restrict`
- Transactional history (registrations, results, payments) → `Restrict`
- Dependent detail (attendance rows, fee items) → `Cascade`
- Rule child rows (prerequisites, grade bands) → `Cascade`

Rationale: never orphan a financial or academic record, and never let a delete
silently cascade into history. Soft-deleted rows remain visible to audit queries
via `IgnoreQueryFilters()`.

## 2. Entity catalogue

### Identity (Identity tables, prefixed `Asp`)
| Entity | Notes |
|---|---|
| `ApplicationUser` | `IdentityUser<Guid>` + FullName, AvatarPath, StudentId?, TeacherId?, LastLoginAt, IsActive |
| `ApplicationRole` | `IdentityRole<Guid>`, 7 seeded roles |
| `RefreshToken` | Token, ExpiresAt, RevokedAt, CreatedByIp, ReplacedByTokenId |

### Academic structure
| Entity | Key fields |
|---|---|
| `Department` | Code, Name, FacultyName, HeadOfDepartmentId? → Teacher, IsActive |
| `Program` | Code, Name, Level (enum), DurationInSemesters, TotalCreditsRequired, DepartmentId |
| `Batch` | Name ("2022-2026"), ProgramId, AdmissionDate, ExpectedGraduationDate, IsActive |
| `Semester` | Name ("Fall 2026"), AcademicYear, Term (enum), StartDate, EndDate, RegistrationStart/End, DropStart/End, ExamStart/End, IsRegistrationOpen, IsCurrent, IsActive |
| `Classroom` | Code, Building, RoomNumber, Capacity, RoomType (enum), HasProjector, IsActive |
| `Course` | Code, Title, Description, CreditHours, ContactHours, Level (100/200/300/400), CourseType (enum), DepartmentId, IsLab, IsActive |
| `CoursePrerequisite` | CourseId, PrerequisiteCourseId, MinimumGradePoint, IsMandatoryToPass |
| `ProgramCourse` | ProgramId, CourseId, SemesterNumber, Category (enum), IsMandatory |

### People
| Entity | Key fields |
|---|---|
| `Student` | StudentNumber, UserId, DepartmentId, ProgramId, BatchId, AdmissionDate, DateOfBirth, Gender, Nationality, BloodGroup, Phone, Address, GuardianName/Phone, ProfileImagePath, AcademicStatus (enum), CurrentCGPA (cached decimal), IsActive |
| `Teacher` | EmployeeNumber, UserId, DepartmentId, Designation, Qualification, Specialization, JoiningDate, OfficeLocation, ProfileImagePath, MaxWeeklyLoadHours, IsActive |

### Offering & enrollment
| Entity | Key fields |
|---|---|
| `CourseOffering` | CourseId, SemesterId, TeacherId, SectionCode, Capacity, EnrolledCount, DeliveryMode (enum), Status (enum), AssessmentSchemeId? |
| `CourseRegistration` | StudentId, OfferingId, RegisteredAt, DroppedAt?, Status (enum), IsWaitlisted, WaitlistPosition |
| `ScheduleConflict` | OfferingId, ConflictType (enum), ConflictingScheduleId, DetectedAt, ResolvedAt? — records rejected/flagged conflicts |

Unique index: `(OfferingId, StudentId)`.

### Scheduling
| Entity | Key fields |
|---|---|
| `ClassSchedule` | OfferingId, DayOfWeek, StartTime, EndTime, ClassroomId, RoomType (enum), IsActive |

Conflict detection queries overlapping `[StartTime, EndTime)` on the same weekday.

### Attendance
| Entity | Key fields |
|---|---|
| `AttendanceSession` | OfferingId, ClassScheduleId?, ClassDate, TakenByUserId, TakenAt, TotalPresent, TotalAbsent, Notes |
| `StudentAttendance` | SessionId, StudentId, RegistrationId, Status (enum), Remarks, MarkedAt |

Unique index: `(SessionId, StudentId)`.

### Assignments
| Entity | Key fields |
|---|---|
| `Assignment` | OfferingId, Title, Description, MaxMarks, Weightage, DueDate, AllowLateSubmission, AttachmentPath, CreatedByUserId, PublishedAt, IsPublished |
| `AssignmentSubmission` | AssignmentId, StudentId, FilePath, FileName, FileSize, ContentType, SubmittedAt, IsLate, Status (enum), ObtainedMarks?, Feedback?, GradedByUserId, GradedAt |

Unique index: `(AssignmentId, StudentId)` — resubmission updates the existing row.

### Examination
| Entity | Key fields |
|---|---|
| `Exam` | OfferingId, Name, ExamType (enum), MaxMarks, Weightage, DurationMinutes, ExamDate, StartTime, EndTime, ClassroomId, InvigilatorId?, SeatCapacity, Status (enum), ResultPublishedAt |
| `ExamSeat` | ExamId, StudentId, SeatNumber, RoomId |

### Results & grading
| Entity | Key fields |
|---|---|
| `AssessmentScheme` | Name, ProgramId?, TotalMarks, IsActive |
| `AssessmentComponent` | SchemeId, ComponentType (enum), Name, MaxMarks, Weightage |
| `ComponentScore` | ExamId?, AssignmentId?, StudentId, ObtainedMarks |

Component scores are unified so attendance, assignments, midterm and final all
flow through **one** weighting algorithm.

| Entity | Key fields |
|---|---|
| `GradeScale` | Name, Description, IsActive |
| `GradeBand` | GradeScaleId, LetterGrade ("A+"), GradePoint, MinPercentage, MaxPercentage, GradePointDescription |

Unique index: `(GradeScaleId, LetterGrade)`. Bands must not overlap — enforced by a
validation rule and a unit test.

| Entity | Key fields |
|---|---|
| `Result` | StudentId, OfferingId, FinalTotalMarks, Percentage, LetterGrade, GradePoint, GradePointEarned (decimal), Status (enum), PublishedAt, PublishedByUserId, Remarks |
| `SemesterGpa` | StudentId, SemesterId, TotalCredits, TotalGradePoints, Gpa |

Unique index: `(StudentId, OfferingId)`. CGPA is **computed on demand** from
published results and cached on `Student.CurrentCGPA` for dashboard speed.

### Finance
| Entity | Key fields |
|---|---|
| `FeeStructure` | Name, ProgramId?, DepartmentId?, AcademicYear, IsActive |
| `FeeItem` | FeeStructureId, FeeType (enum), Amount, IsMandatory |
| `StudentFee` | StudentId, SemesterId, FeeStructureId, TotalAmount, DiscountAmount, PaidAmount, DueDate, Status (enum), WaivedAmount, ScholarshipId? |
| `Payment` | StudentFeeId, Amount, PaymentDate, Method (enum), TransactionReference, ReceiptNumber (unique), ReceivedByUserId, Remarks, Status (enum) |
| `Scholarship` | Name, Code, Description, Amount/Percentage, Type (enum), MinCgpaRequired, IsActive |
| `StudentScholarship` | StudentId, ScholarshipId, AwardedAmount, AwardedOn, DurationInSemesters, Status |

`Balance = TotalAmount − DiscountAmount − WaivedAmount − PaidAmount`, maintained by
`FeeBalanceCalculator` and validated against stored columns in a unit test.

### Communication
| Entity | Key fields |
|---|---|
| `Notice` | Title, Body, Category (enum), Priority (enum), TargetAudience (enum), DepartmentId?, ProgramId?, PublishDate, ExpiryDate, IsPinned, CreatedByUserId, IsActive |
| `NoticeRead` | NoticeId, UserId, ReadAt |
| `Notification` | UserId, Title, Message, Type (enum), Category, RelatedEntity, RelatedEntityId, ActionUrl, IsRead, ReadAt, CreatedAt |

### Documents
| Entity | Key fields |
|---|---|
| `StudyMaterial` | OfferingId, Title, Description, FileName, StoredPath, ContentType, FileSizeBytes, FileExtension, UploadedByUserId, UploadedAt, DownloadCount, IsVisibleToStudents |
| `Document` | OwnerUserId, DocumentType (enum), Title, FileName, StoredPath, ContentType, FileSizeBytes, RelatedEntity, RelatedEntityId, IssueDate, ExpiryDate, IsConfidential |

### Audit & system
| Entity | Key fields |
|---|---|
| `AuditLog` | UserId, UserName, Action (enum), EntityName, EntityId, Description, IpAddress, UserAgent, CorrelationId, Timestamp, ChangesJson |
| `SystemSetting` | Key (unique), Value, ValueType, Description, Category, IsPublic |
| `BackgroundJobLog` | JobName, JobId, Status, StartedAt, CompletedAt, ErrorMessage |

`SystemSetting` stores policy values that must not be hardcoded: registration credit
min/max, attendance threshold, late-submission grace period, payment grace days.

## 3. Core relationships

```text
Department ──┬──< Programs ──┬──< Students
             │               ├──< ProgramCourse >── Courses
             ├──< Teachers ──┘
             └──< Courses

Program ──< Batches ──< Students
Semester ──< CourseOfferings ──< CourseRegistrations >── Students
Semester   └──< Exams, StudentFees, SemesterGpa

CourseOffering ──┬── ClassSchedules >── Classrooms
                 ├── Assignments ──< AssignmentSubmissions >── Students
                 ├── Exams ──< ExamSeats
                 ├── AttendanceSessions ──< StudentAttendance
                 ├── Results
                 └── StudyMaterials

AssessmentScheme ──< AssessmentComponent
GradeScale ──< GradeBand
StudentFee ──< Payments
StudentFee ──> Scholarship
Notice ──< NoticeRead
ApplicationUser ──< Student / Teacher
```

## 4. ER diagram

```mermaid
erDiagram
    DEPARTMENT ||--o{ PROGRAM : offers
    DEPARTMENT ||--o{ TEACHER : employs
    DEPARTMENT ||--o{ COURSE : owns
    PROGRAM ||--o{ BATCH : has
    PROGRAM ||--o{ STUDENT : enrolls
    PROGRAM ||--o{ PROGRAM_COURSE : requires
    COURSE ||--o{ PROGRAM_COURSE : "is in"
    COURSE ||--o{ COURSE_PREREQUISITE : "requires"
    COURSE ||--o{ COURSE_OFFERING : "offered as"
    SEMESTER ||--o{ COURSE_OFFERING : "scheduled in"
    TEACHER ||--o{ COURSE_OFFERING : teaches
    COURSE_OFFERING ||--o{ COURSE_REGISTRATION : "open to"
    STUDENT ||--o{ COURSE_REGISTRATION : makes
    COURSE_OFFERING ||--o{ CLASS_SCHEDULE : meets
    CLASSROOM ||--o{ CLASS_SCHEDULE : "hosts"
    COURSE_OFFERING ||--o{ ATTENDANCE_SESSION : "has"
    ATTENDANCE_SESSION ||--o{ STUDENT_ATTENDANCE : records
    STUDENT ||--o{ STUDENT_ATTENDANCE : "is marked"
    COURSE_OFFERING ||--o{ ASSIGNMENT : "sets"
    ASSIGNMENT ||--o{ ASSIGNMENT_SUBMISSION : receives
    STUDENT ||--o{ ASSIGNMENT_SUBMISSION : submits
    COURSE_OFFERING ||--o{ EXAM : "schedules"
    EXAM ||--o{ EXAM_SEAT : seats
    COURSE_OFFERING ||--o{ RESULT : "produces"
    STUDENT ||--o{ RESULT : earns
    GRADE_SCALE ||--o{ GRADE_BAND : contains
    ASSESSMENT_SCHEME ||--o{ ASSESSMENT_COMPONENT : weights
    STUDENT ||--o{ STUDENT_FEE : owes
    STUDENT_FEE ||--o{ PAYMENT : receives
    SCHOLARSHIP ||--o{ STUDENT_SCHOLARSHIP : awards
    STUDENT ||--o{ STUDENT_SCHOLARSHIP : receives
    NOTICE ||--o{ NOTICE_READ : "read by"
    APPLICATION_USER ||--o| STUDENT : "is"
    APPLICATION_USER ||--o| TEACHER : "is"
```

## 5. Enums

```text
AcademicLevel        Bachelor, Master, PhD
ProgramLevel         Undergraduate, Postgraduate, Doctoral
CourseType           Core, Elective, Lab, Project, Thesis
CourseCategory       Mandatory, Elective, Optional          (ProgramCourse)
Term                 Spring, Summer, Fall
RoomType             Lecture, Lab, Seminar, Hall, Auditorium
StudentStatus        Active, OnProbation, Suspended, Graduated, Withdrawn, OnLeave
RegistrationStatus   Registered, Dropped, Completed, Failed, Waitlisted
OfferingStatus       Planned, Ongoing, Completed, Cancelled
DeliveryMode         InPerson, Online, Hybrid
AttendanceStatus     Present, Absent, Late, Excused
AssignmentSubmissionStatus  NotSubmitted, Submitted, Late, Graded, Returned
ExamType             Midterm, Final, Quiz, Viva, Practical, Project, Makeup
ExamStatus           Draft, Scheduled, Completed, Cancelled, ResultsPublished
AssessmentComponentType  Attendance, Assignment, Midterm, Final, Presentation, Quiz, Project, Viva
ResultStatus         Draft, Published, Failed, Incomplete
FeeType              Tuition, Lab, Library, Exam, Transport, Accommodation, Other
FeeStatus            Pending, PartiallyPaid, Paid, Overdue, Waived, Cancelled
PaymentMethod        Cash, Card, BankTransfer, MobileWallet, Cheque, Online
PaymentStatus        Pending, Completed, Failed, Refunded
ScholarshipType      Merit, NeedBased, Sports, Government, Institutional
ScholarshipStatus    Active, Expired, Revoked, Completed
NoticeCategory       General, Exam, Registration, Department, Emergency, Finance, Academic
NoticePriority       Low, Normal, High, Critical
NoticeAudience       All, Students, Teachers, Staff, Department, Program, Role
NotificationType     Info, Success, Warning, Error
AuditAction          Create, Update, Delete, Restore, Login, LoginFailed, Logout,
                     Publish, Unpublish, Export, Grant, Revoke
DocumentType         Transcript, Certificate, IDCard, AdmissionLetter, FeeReceipt, Other
```

## 6. Index strategy

| Table | Index | Why |
|---|---|---|
| `Student` | `StudentNumber` unique | login/lookup by admission number |
| `Student` | `(DepartmentId, ProgramId, BatchId)` | filtered admin lists |
| `Student` | `(AcademicStatus)` filtered on `IsActive` | probation lists |
| `Course` | `Code` unique | course lookup |
| `Course` | `(DepartmentId, Level, IsActive)` | catalog filtering |
| `CourseOffering` | `(SemesterId, CourseId)` | registration screen |
| `CourseOffering` | `(TeacherId, SemesterId)` | teacher timetable |
| `CourseRegistration` | `(OfferingId, StudentId)` unique | duplicate prevention at DB level |
| `CourseRegistration` | `(StudentId, Status)` | credit + transcript queries |
| `ClassSchedule` | `(ClassroomId, DayOfWeek, StartTime)` | room conflict detection |
| `ClassSchedule` | `(OfferingId, DayOfWeek)` | timetable build |
| `AttendanceSession` | `(OfferingId, ClassDate)` unique | duplicate session prevention |
| `StudentAttendance` | `(SessionId, StudentId)` unique | no duplicate marks |
| `StudentAttendance` | `(StudentId)` | percentage computation |
| `AssignmentSubmission` | `(AssignmentId, StudentId)` unique | one submission per student |
| `Exam` | `(ExamDate, ClassroomId)` | exam schedule + room clash |
| `Result` | `(StudentId, OfferingId)` unique | one result per offering |
| `Result` | `(StudentId, Status)` filtered `Status=Published` | CGPA computation |
| `Payment` | `ReceiptNumber` unique | receipt lookup |
| `StudentFee` | `(StudentId, SemesterId)` unique | one fee record per semester |
| `StudentFee` | `(Status, DueDate)` | overdue job scan |
| `Notification` | `(UserId, IsRead, CreatedAt)` | unread badge query |
| `Notice` | `(IsActive, PublishDate, ExpiryDate)` | active notice feed |
| `AuditLog` | `(Timestamp)`, `(UserId, Timestamp)` | audit browsing |
| `StudyMaterial` | `(OfferingId, UploadedAt)` | material listing |

Clustered PK on `Guid` (sequential `Guid` v7-style generation to avoid index
fragmentation); every FK indexed.

## 7. Seed plan

`CampusConnectSeeder` runs after migration in Development only:

1. Roles (7) + permissions
2. `SystemSetting` policy rows (credit min/max, attendance threshold, etc.)
3. Grade scale + bands (A+ … F)
4. Assessment schemes + components (weights summing to 100)
5. Fee structures (per program, per year)
6. Departments → Programs → Batches
7. Courses + prerequisites + `ProgramCourse` curriculum
8. Semesters (historical + current with registration window relative to `DateTime.UtcNow`)
9. Classrooms
10. Users (7 demo accounts) linked to Student/Teacher records
11. Teachers → course offerings → schedules → registrations
12. Attendance sessions (realistic percentages, some below threshold)
13. Assignments + submissions + grading
14. Exams + results + `SemesterGpa` (so CGPA is non-zero)
15. Fees + payments (some fully paid, some partial, some overdue)
16. Notices + notifications + study materials metadata

Seed data uses the current date for semester windows so registration is always open
on a fresh clone — never hardcoded 2026 dates. Demo passwords come from
`appsettings.Development.json` (`SeedOptions`) and are logged once at startup.

## 8. Migration strategy

```bash
dotnet ef migrations add InitialCreate \
  --project CampusConnect.Infrastructure --startup-project CampusConnect.Web
dotnet ef database update \
  --project CampusConnect.Infrastructure --startup-project CampusConnect.Web
dotnet ef migrations script --idempotent --output db/migrate.sql
```

Migrations are checked in; the database is never created with `EnsureCreated()`.
Seed data lives in a separate `Seed` migration so it never ships to production.