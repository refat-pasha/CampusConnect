using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Domain.Entities.People;
using CampusConnect.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CampusConnect.Infrastructure.Data.Seeds;

/// <summary>
/// Seeds a small but coherent academic structure so a fresh clone has realistic data:
/// departments, programs, batches, courses with a real prerequisite chain, classrooms and
/// a semester whose calendar is derived from today rather than hardcoded.
/// </summary>
public sealed class AcademicSeeder(AppDbContext db, ILogger<AcademicSeeder> logger)
{
    /// <summary>
    /// Idempotent: each step is skipped when its own table already has rows.
    /// </summary>
    /// <remarks>
    /// The guard checks each table individually rather than bailing out on the first
    /// populated one. A single early return would mean that once Phase 3 had seeded
    /// departments, a later phase adding offerings could never contribute its own data.
    /// </remarks>
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Each step is independent so a new phase can add data to an existing database.
        if (!await db.Departments.AnyAsync(cancellationToken))
        {
            await SeedDepartmentsAndProgramsAsync(cancellationToken);
        }

        if (!await db.Courses.AnyAsync(cancellationToken))
        {
            var programId = await db.Programs.Select(p => p.Id).FirstOrDefaultAsync(cancellationToken);
            var departmentId = await db.Departments
                .Where(d => d.Code == "CSE")
                .Select(d => d.Id)
                .FirstOrDefaultAsync(cancellationToken);

            var program = await db.Programs
                .FirstOrDefaultAsync(p => p.Id == programId, cancellationToken);

            if (program is not null)
            {
                SeedCourses(departmentId, program);
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        if (!await db.Classrooms.AnyAsync(cancellationToken))
        {
            SeedClassrooms();
        }

        if (!await db.Semesters.AnyAsync(cancellationToken))
        {
            SeedSemester(today);
        }

        await db.SaveChangesAsync(cancellationToken);

        if (!await db.Teachers.AnyAsync(cancellationToken))
        {
            var departmentId = await db.Departments
                .Where(d => d.Code == "CSE")
                .Select(d => d.Id)
                .FirstOrDefaultAsync(cancellationToken);

            await SeedPeople(departmentId, today, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.CourseOfferings.AnyAsync(cancellationToken))
        {
            SeedOfferings();
            await db.SaveChangesAsync(cancellationToken);
        }

        // Phase 5 needs one laboratory course so the room-type rule in the schedule conflict
        // detector is observable against real data rather than only in unit tests. Guarded
        // per course code, so an existing database picks this up without being reseeded.
        var labCourse = await db.Courses
            .FirstOrDefaultAsync(c => c.Code == "CSE302", cancellationToken);

        if (labCourse is not null && !labCourse.IsLab)
        {
            labCourse.IsLab = true;
            await db.SaveChangesAsync(cancellationToken);
        }

        logger.LogInformation(
            "Academic data ready: {Departments} departments, {Courses} courses, {Offerings} offerings.",
            await db.Departments.CountAsync(cancellationToken),
            await db.Courses.CountAsync(cancellationToken),
            await db.CourseOfferings.CountAsync(cancellationToken));
    }

    /// <summary>Departments, programs and the intake batch.</summary>
    private async Task SeedDepartmentsAndProgramsAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var cse = new Department
        {
            Code = "CSE",
            Name = "Computer Science & Engineering",
            FacultyName = "Faculty of Science & Engineering",
            Description = "Software systems, algorithms, and computing theory."
        };

        var eee = new Department
        {
            Code = "EEE",
            Name = "Electrical & Electronic Engineering",
            FacultyName = "Faculty of Science & Engineering",
            Description = "Circuits, signals, and power systems."
        };

        var bba = new Department
        {
            Code = "BBA",
            Name = "Business Administration",
            FacultyName = "Faculty of Business Studies",
            Description = "Management, finance, and organisational behaviour."
        };

        db.Departments.AddRange(cse, eee, bba);
        await db.SaveChangesAsync(cancellationToken);

        var bscCse = new Program
        {
            Code = "BSC-CSE",
            Name = "BSc in Computer Science & Engineering",
            DepartmentId = cse.Id,
            Level = ProgramLevel.Undergraduate,
            DurationInSemesters = 8,
            TotalCreditsRequired = 148m
        };

        var bbaProgram = new Program
        {
            Code = "BBA",
            Name = "Bachelor of Business Administration",
            DepartmentId = bba.Id,
            Level = ProgramLevel.Undergraduate,
            DurationInSemesters = 8,
            TotalCreditsRequired = 130m
        };

        db.Programs.AddRange(bscCse, bbaProgram);
        await db.SaveChangesAsync(cancellationToken);

        var batch = new Batch
        {
            Code = $"F{today.Year}",
            Name = $"Fall {today.Year}",
            ProgramId = bscCse.Id,
            AdmissionDate = today.AddDays(-30),
            ExpectedGraduationDate = today.AddYears(4)
        };

        db.Batches.Add(batch);
        await db.SaveChangesAsync(cancellationToken);

        _ = bscCse;
        _ = bbaProgram;
        _ = cse;
        _ = eee;
        _ = bba;
    }

    private void SeedClassrooms()
    {
        db.Classrooms.AddRange(
            new Classroom
            {
                Code = "A-201",
                Building = "Main",
                RoomNumber = "201",
                Capacity = 60,
                RoomType = RoomType.Lecture,
                HasProjector = true
            },
            new Classroom
            {
                Code = "A-305",
                Building = "Main",
                RoomNumber = "305",
                Capacity = 40,
                RoomType = RoomType.Lecture,
                HasProjector = true
            },
            new Classroom
            {
                Code = "L-102",
                Building = "Science",
                RoomNumber = "102",
                Capacity = 30,
                RoomType = RoomType.Lab
            });
    }

    /// <summary>
    /// Course offerings for the current semester. Capacity is deliberately varied so the
    /// registration screen shows open sections and near-full sections.
    /// </summary>
    private void SeedOfferings()
    {
        var semester = db.Semesters.FirstOrDefault(s => s.IsCurrent);
        if (semester is null)
        {
            return;
        }

        var teacherOne = db.Teachers.FirstOrDefault(t => t.EmployeeNumber == "EMP-0001");
        var teacherTwo = db.Teachers.FirstOrDefault(t => t.EmployeeNumber == "EMP-0002");

        if (teacherOne is null || teacherTwo is null)
        {
            return;
        }

        foreach (var course in db.Courses.ToList())
        {
            var teacher = course.Level >= 300 ? teacherTwo : teacherOne;

            db.CourseOfferings.Add(new CourseOffering
            {
                CourseId = course.Id,
                SemesterId = semester.Id,
                TeacherId = teacher.Id,
                SectionCode = "A",

                // A small section on the advanced courses makes the capacity rule
                // observable rather than theoretical.
                Capacity = course.Level >= 300 ? 2 : 40,
                EnrolledCount = 0,
                DeliveryMode = DeliveryMode.InPerson,
                Status = OfferingStatus.Ongoing,
                IsActive = true
            });
        }
    }

    /// <summary>Creates the course catalog plus the prerequisite and curriculum links.</summary>
    private void SeedCourses(Guid cseDepartmentId, Program program)
    {
        var intro = NewCourse("CSE101", "Introduction to Programming", 100, cseDepartmentId);
        var dataStructures = NewCourse("CSE102", "Data Structures", 100, cseDepartmentId);
        var oop = NewCourse("CSE201", "Object-Oriented Programming", 200, cseDepartmentId);
        var database = NewCourse("CSE202", "Database Systems", 200, cseDepartmentId);
        var advancedDatabase = NewCourse("CSE302", "Advanced Database Systems", 300, cseDepartmentId);
        var softwareEngineering = NewCourse("CSE301", "Software Engineering", 300, cseDepartmentId);
        var machineLearning = NewCourse("CSE401", "Machine Learning", 400, cseDepartmentId);
        var operatingSystems = NewCourse("CSE304", "Operating Systems", 300, cseDepartmentId);

        db.Courses.AddRange(
            intro, dataStructures, oop, database,
            advancedDatabase, softwareEngineering, machineLearning, operatingSystems);

        db.SaveChanges();

        db.CoursePrerequisites.AddRange(
            Prerequisite(dataStructures, intro, 2.00m),
            Prerequisite(database, oop, 2.00m),

            // The chain Phase 4 will enforce: Advanced Database Systems requires
            // Database Systems with a C or better.
            Prerequisite(advancedDatabase, database, 3.00m),
            Prerequisite(machineLearning, dataStructures, 2.50m));

        db.ProgramCourses.AddRange(
            Curriculum(program, intro, 1, CourseCategory.Mandatory),
            Curriculum(program, oop, 2, CourseCategory.Mandatory),
            Curriculum(program, dataStructures, 2, CourseCategory.Mandatory),
            Curriculum(program, database, 3, CourseCategory.Mandatory),
            Curriculum(program, advancedDatabase, 5, CourseCategory.Elective),
            Curriculum(program, softwareEngineering, 6, CourseCategory.Mandatory),
            Curriculum(program, machineLearning, 7, CourseCategory.Elective),
            Curriculum(program, operatingSystems, 6, CourseCategory.Mandatory));
    }

    /// <summary>
    /// The current semester. Dates are relative to today, so registration is genuinely
    /// open on a fresh clone rather than hardcoded to a year that would go stale.
    /// </summary>
    private void SeedSemester(DateOnly today)
    {
        var semesterNumber = ((today.Month - 1) / 6) + 1;

        db.Semesters.Add(new Semester
        {
            Code = $"{today.Year}-S{semesterNumber}",
            Name = $"Semester {semesterNumber} {today.Year}",
            AcademicYear = today.Year,
            Term = semesterNumber switch { 1 or 2 => Term.Spring, 3 or 4 => Term.Summer, _ => Term.Fall },
            StartDate = today.AddDays(-45),
            EndDate = today.AddDays(45),
            RegistrationStart = today.AddDays(-40),

            // Closes a few days from now, so a fresh clone can actually register.
            RegistrationEnd = today.AddDays(5),
            DropStart = today.AddDays(5),
            DropEnd = today.AddDays(12),
            ExamStart = today.AddDays(38),
            ExamEnd = today.AddDays(45),
            IsCurrent = true,
            IsActive = true
        });
    }

    /// <summary>Staff and students, including the demo identities used for sign-in.</summary>
    private async Task SeedPeople(
        Guid departmentId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var program = await db.Programs.FirstOrDefaultAsync(cancellationToken);
        var batch = await db.Batches.FirstOrDefaultAsync(cancellationToken);

        if (program is null || batch is null)
        {
            return;
        }

        db.Teachers.AddRange(
            new Teacher
            {
                EmployeeNumber = "EMP-0001",
                FirstName = "Ayesha",
                LastName = "Rahman",
                Email = "teacher@campusconnect.test",
                Designation = "Associate Professor",
                Qualification = "PhD",
                Specialization = "Database Systems",
                DepartmentId = departmentId,
                MaxWeeklyLoadHours = 12m
            },
            new Teacher
            {
                EmployeeNumber = "EMP-0002",
                FirstName = "Karim",
                LastName = "Hassan",
                Designation = "Lecturer",
                Qualification = "MSc",
                Specialization = "Software Engineering",
                DepartmentId = departmentId,
                MaxWeeklyLoadHours = 12m
            });

        db.Students.AddRange(
            new Student
            {
                StudentNumber = $"S{today.Year}0001",
                FirstName = "Nadia",
                LastName = "Islam",
                Email = "student@campusconnect.test",
                Gender = Gender.Female,
                DepartmentId = departmentId,
                ProgramId = program.Id,
                BatchId = batch.Id,
                AdmissionDate = today.AddDays(-30),
                Status = StudentStatus.Active,
                CreditsEarned = 45m,
                CurrentCgpa = 3.65m
            },
            new Student
            {
                StudentNumber = $"S{today.Year}0002",
                FirstName = "Imran",
                LastName = "Kabir",
                Email = "imran.kabir@campusconnect.test",
                Gender = Gender.Male,
                DepartmentId = departmentId,
                ProgramId = program.Id,
                BatchId = batch.Id,
                AdmissionDate = today.AddDays(-30),

                // On probation: the Phase 4 credit limit rules treat this differently.
                Status = StudentStatus.OnProbation,
                CreditsEarned = 30m,
                CurrentCgpa = 2.80m
            });
    }

    private static Course NewCourse(string code, string title, int level, Guid departmentId) => new()
    {
        Code = code,
        Title = title,
        CreditHours = 3m,
        ContactHours = 3,
        Level = level,
        CourseType = CourseType.Core,
        DepartmentId = departmentId,
        IsActive = true
    };

    private static CoursePrerequisite Prerequisite(Course course, Course required, decimal minGradePoint) => new()
    {
        CourseId = course.Id,
        PrerequisiteCourseId = required.Id,
        MinimumGradePoint = minGradePoint,
        MinimumGradeRequired = true
    };

    private static ProgramCourse Curriculum(
        Program program, Course course, int semesterNumber, CourseCategory category) => new()
    {
        ProgramId = program.Id,
        CourseId = course.Id,
        SemesterNumber = semesterNumber,
        Category = category
    };
}
