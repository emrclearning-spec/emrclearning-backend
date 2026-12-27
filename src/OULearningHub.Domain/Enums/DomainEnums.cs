namespace OULearningHub.Domain.Enums;

/// <summary>Platform supports Teacher, TeacherAdmin (Q&A), Student, Admin, and SuperAdmin roles.</summary>
public enum UserRole
{
    Teacher,
    TeacherAdmin,
    Student,
    Admin,
    SuperAdmin
}

public enum CourseAudienceRole
{
    Teacher,
    Student,
    Both
}

public enum UserStatus
{
    Active,
    Blocked
}

public enum AccessFormat
{
    Online,
    Offline,
    Live
}

public enum CourseStatus
{
    Published,
    Pending,
    Draft,
    Archived
}

public enum LessonType
{
    Video,
    Pdf,
    Quiz
}

public enum PurchaseStatus
{
    Created,
    Paid,
    Pending,
    Failed,
    RefundRequested,
    Refunded
}

public enum LiveSessionStatus
{
    Upcoming,
    Live,
    Completed
}
