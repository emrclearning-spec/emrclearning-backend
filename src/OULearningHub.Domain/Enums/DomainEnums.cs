namespace OULearningHub.Domain.Enums;

/// <summary>Platform supports ONLY Teacher (learner) and Admin roles.</summary>
public enum UserRole
{
    Teacher,
    Admin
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
