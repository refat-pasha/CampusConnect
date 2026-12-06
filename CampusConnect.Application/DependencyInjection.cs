using CampusConnect.Application.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CampusConnect.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registers application-layer services, validators and options.
    /// Deliberately contains no EF Core or ASP.NET Core registrations — those live
    /// in Infrastructure and Web respectively.
    /// </summary>
    public static IServiceCollection AddApplicationLayer(this IServiceCollection services, IConfiguration configuration)
    {
        // ValidateOnStart fails fast on invalid configuration instead of failing
        // later at the point of use. DataAnnotations validation is intentionally not
        // enabled because these options carry no attributes; they are validated by
        // unit tests and by the rules that consume them.
        services.AddOptions<RegistrationPolicyOptions>()
            .Bind(configuration.GetSection(RegistrationPolicyOptions.SectionName))
            .Validate(
                o => o.MinCredits >= 0 && o.MaxCredits >= o.MinCredits,
                "RegistrationPolicy requires MaxCredits >= MinCredits >= 0.")
            .Validate(
                o => o.ProbationMaxCredits >= o.MinCredits,
                "RegistrationPolicy requires ProbationMaxCredits >= MinCredits.")
            .ValidateOnStart();

        services.AddOptions<StorageOptions>()
            .Bind(configuration.GetSection(StorageOptions.SectionName))
            .Validate(
                o => o.MaxFileSizeInMb is > 0 and <= 200,
                "Storage MaxFileSizeInMb must be between 1 and 200.")
            .Validate(
                o => o.AllowedExtensions.Length > 0,
                "Storage must allow at least one file extension.")
            .ValidateOnStart();

        services.AddOptions<AttendancePolicyOptions>()
            .Bind(configuration.GetSection(AttendancePolicyOptions.SectionName))
            .Validate(
                o => o.MinimumRequiredPercentage is >= 0 and <= 100,
                "AttendancePolicy MinimumRequiredPercentage must be between 0 and 100.")
            .Validate(
                o => o.CriticalPercentage <= o.MinimumRequiredPercentage,
                "AttendancePolicy CriticalPercentage must be <= MinimumRequiredPercentage.")
            .Validate(
                o => o.ConsecutiveAbsenceWarning >= 1,
                "AttendancePolicy ConsecutiveAbsenceWarning must be at least 1.")
            .ValidateOnStart();

        // Academic master data. Each service implements CrudServiceBase, so only the
        // genuinely entity-specific rules live in a concrete class.
        services.AddScoped<Services.Academics.IDepartmentService, Services.Academics.DepartmentService>();
        services.AddScoped<Services.Academics.IProgramService, Services.Academics.ProgramService>();
        services.AddScoped<Services.Academics.ISemesterService, Services.Academics.SemesterService>();
        services.AddScoped<Services.Academics.ICourseService, Services.Academics.CourseService>();
        services.AddScoped<Services.Academics.IClassroomService, Services.Academics.ClassroomService>();
        services.AddScoped<Services.People.IStudentService, Services.People.StudentService>();
        services.AddScoped<Services.People.ITeacherService, Services.People.TeacherService>();

        // Reference lists for form dropdowns. Batches in particular had no reader before this,
        // so the student form's required batch picker had nothing to populate it.
        services.AddScoped<Services.Academics.ILookupService, Services.Academics.LookupService>();
        services.AddScoped<Services.Enrollment.IRegistrationService, Services.Enrollment.RegistrationService>();
        services.AddScoped<Services.Scheduling.IScheduleService, Services.Scheduling.ScheduleService>();
        services.AddScoped<Services.Teaching.IAttendanceService, Services.Teaching.AttendanceService>();
        services.AddScoped<Services.Teaching.IAssignmentService, Services.Teaching.AssignmentService>();
services.AddScoped<Services.Teaching.IMaterialService, Services.Teaching.MaterialService>();
        services.AddScoped<Services.Exams.IExamService, Services.Exams.ExamService>();
        services.AddScoped<Services.Exams.IResultService, Services.Exams.ResultService>();
services.AddScoped<Services.Fees.IFeeService, Services.Fees.FeeService>();
services.AddScoped<Services.Communication.INotificationService, Services.Communication.NotificationService>();
services.AddScoped<Services.Communication.INoticeService, Services.Communication.NoticeService>();

        // Dashboards. Read-only projections assembled per role; the controller chooses which
        // builder to call, because role names live in Infrastructure.
        services.AddScoped<Services.Analytics.IDashboardService, Services.Analytics.DashboardService>();

        // Audit trail. The repository and writer are registered by Infrastructure; this is the
        // query/export/retention service the web layer talks to.
        services.AddScoped<Services.Reporting.IAuditService, Services.Reporting.AuditService>();

        // Transcript and fee-statement PDF rendering. This is the caller IPdfGenerator never
        // had: the generator was written and tested, but nothing invoked it, so the export
        // buttons did not exist.
        services.AddScoped<Services.Reporting.IReportService, Services.Reporting.ReportService>();

        return services;
    }
}