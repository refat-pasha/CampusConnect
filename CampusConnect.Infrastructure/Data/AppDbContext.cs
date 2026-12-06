using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Domain.Entities.Enrollment;
using CampusConnect.Domain.Entities.Identity;
using CampusConnect.Domain.Entities.People;
using CampusConnect.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CampusConnect.Infrastructure.Data;

/// <summary>
/// The application's EF Core context. Inherits IdentityDbContext so ASP.NET Core Identity
/// and the academic entities share one unit of work and one connection.
/// </summary>
public class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>, IUnitOfWork
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    // Academic structure
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Program> Programs => Set<Program>();
    public DbSet<Batch> Batches => Set<Batch>();
    public DbSet<Semester> Semesters => Set<Semester>();
    public DbSet<Classroom> Classrooms => Set<Classroom>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<CoursePrerequisite> CoursePrerequisites => Set<CoursePrerequisite>();
    public DbSet<ProgramCourse> ProgramCourses => Set<ProgramCourse>();
    public DbSet<CourseOffering> CourseOfferings => Set<CourseOffering>();
    public DbSet<ClassSchedule> ClassSchedules => Set<ClassSchedule>();

    // Enrollment
    public DbSet<CourseRegistration> CourseRegistrations => Set<CourseRegistration>();

    // Teaching
    public DbSet<Domain.Entities.Teaching.AttendanceSession> AttendanceSessions =>
        Set<Domain.Entities.Teaching.AttendanceSession>();
    public DbSet<Domain.Entities.Teaching.StudentAttendance> StudentAttendances =>
        Set<Domain.Entities.Teaching.StudentAttendance>();
    public DbSet<Domain.Entities.Teaching.Assignment> Assignments =>
        Set<Domain.Entities.Teaching.Assignment>();
    public DbSet<Domain.Entities.Teaching.AssignmentSubmission> AssignmentSubmissions =>
        Set<Domain.Entities.Teaching.AssignmentSubmission>();
    public DbSet<Domain.Entities.Teaching.StudyMaterial> StudyMaterials =>
        Set<Domain.Entities.Teaching.StudyMaterial>();

    // Exams and results
    public DbSet<Domain.Entities.Academics.GradeScale> GradeScales =>
        Set<Domain.Entities.Academics.GradeScale>();
    public DbSet<Domain.Entities.Academics.GradeBand> GradeBands =>
        Set<Domain.Entities.Academics.GradeBand>();
    public DbSet<Domain.Entities.Academics.Exam> Exams => Set<Domain.Entities.Academics.Exam>();
    public DbSet<Domain.Entities.Academics.CourseResult> CourseResults =>
        Set<Domain.Entities.Academics.CourseResult>();

    // Finance
    public DbSet<Domain.Entities.Finance.FeeStructure> FeeStructures =>
        Set<Domain.Entities.Finance.FeeStructure>();
    public DbSet<Domain.Entities.Finance.FeeItem> FeeItems =>
        Set<Domain.Entities.Finance.FeeItem>();
    public DbSet<Domain.Entities.Finance.StudentFee> StudentFees =>
        Set<Domain.Entities.Finance.StudentFee>();
    public DbSet<Domain.Entities.Finance.Payment> Payments =>
        Set<Domain.Entities.Finance.Payment>();
    public DbSet<Domain.Entities.Finance.Scholarship> Scholarships =>
        Set<Domain.Entities.Finance.Scholarship>();
    public DbSet<Domain.Entities.Finance.StudentScholarship> StudentScholarships =>
        Set<Domain.Entities.Finance.StudentScholarship>();

    // Communication
    public DbSet<Domain.Entities.Communication.Notice> Notices =>
        Set<Domain.Entities.Communication.Notice>();
    public DbSet<Domain.Entities.Communication.NoticeRead> NoticeReads =>
        Set<Domain.Entities.Communication.NoticeRead>();
    public DbSet<Domain.Entities.Communication.Notification> Notifications =>
        Set<Domain.Entities.Communication.Notification>();

    // People
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Teacher> Teachers => Set<Teacher>();

    // System
    public DbSet<Domain.Entities.System.SystemSetting> SystemSettings => Set<Domain.Entities.System.SystemSetting>();
    public DbSet<Domain.Entities.System.BackgroundJobLog> BackgroundJobLogs => Set<Domain.Entities.System.BackgroundJobLog>();
    public DbSet<Domain.Entities.System.AuditLog> AuditLogs => Set<Domain.Entities.System.AuditLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    // SaveChangesAsync is inherited from DbContext and satisfies IUnitOfWork directly,
    // so it is deliberately not redeclared here.

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Apply every IEntityTypeConfiguration<T> in this assembly, grouped by folder.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        ApplyGlobalQueryFilters(modelBuilder);
    }

    /// <summary>
    /// Hides soft-deleted rows from every normal query. Audit and admin tooling can
    /// still reach them explicitly with IgnoreQueryFilters().
    /// </summary>
    private static void ApplyGlobalQueryFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(ISoftDeletable).IsAssignableFrom(entityType.ClrType))
            {
                continue;
            }

            var parameter = System.Linq.Expressions.Expression.Parameter(entityType.ClrType, "e");
            var property = System.Linq.Expressions.Expression.Property(parameter, nameof(SoftDeletableEntity.IsDeleted));
            var body = System.Linq.Expressions.Expression.Not(property);
            var lambda = System.Linq.Expressions.Expression.Lambda(body, parameter);

            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(lambda);
        }
    }
}