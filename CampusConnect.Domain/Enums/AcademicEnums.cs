namespace CampusConnect.Domain.Enums;

/// <summary>Degree level. Drives credit requirements and graduation eligibility.</summary>
public enum ProgramLevel
{
    Undergraduate = 1,
    Postgraduate = 2,
    Doctoral = 3
}

public enum Term
{
    Spring = 1,
    Summer = 2,
    Fall = 3
}

/// <summary>How a course contributes to a program of study.</summary>
public enum CourseType
{
    Core = 1,
    Elective = 2,
    Lab = 3,
    Project = 4,
    Thesis = 5,
    Internship = 6
}

/// <summary>Requirement bucket a curriculum course falls into (used by the progress tracker).</summary>
public enum CourseCategory
{
    Mandatory = 1,
    Elective = 2,
    Optional = 3
}

public enum RoomType
{
    Lecture = 1,
    Lab = 2,
    Seminar = 3,
    Hall = 4,
    Auditorium = 5
}

public enum Gender
{
    Unspecified = 0,
    Male = 1,
    Female = 2,
    Other = 3
}