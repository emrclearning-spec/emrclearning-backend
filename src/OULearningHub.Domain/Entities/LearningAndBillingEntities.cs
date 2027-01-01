using OULearningHub.Domain.Enums;

namespace OULearningHub.Domain.Entities;

public sealed class Enrollment
{
    public string Id { get; set; } = string.Empty;
    public string TeacherId { get; set; } = string.Empty;
    public string CourseId { get; set; } = string.Empty;
    public AccessFormat AccessFormat { get; set; } = AccessFormat.Online;
    public string? LastLessonId { get; set; }
    public int ProgressPercent { get; set; }
    public bool IsOfflinePackageDownloaded { get; set; }
    public string? OfflineBundleBlobPath { get; set; }
    public string? CertificateCode { get; set; }
    public DateTime EnrolledAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }

    public User? Teacher { get; set; }
    public Course? Course { get; set; }
    public ICollection<EnrollmentLessonProgress> LessonProgress { get; set; } =
        new List<EnrollmentLessonProgress>();
}

public sealed class EnrollmentLessonProgress
{
    public string EnrollmentId { get; set; } = string.Empty;
    public string LessonId { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public bool IsOfflineDownloaded { get; set; }
    public bool IsBookmarked { get; set; }
    public int LastPositionSeconds { get; set; }
    public int? LastQuizScorePercent { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public Enrollment? Enrollment { get; set; }
    public CourseLesson? Lesson { get; set; }
}

public sealed class Purchase
{
    public string Id { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty;
    public string TeacherId { get; set; } = string.Empty;
    public string CourseId { get; set; } = string.Empty;
    public AccessFormat AccessFormat { get; set; }
    public long AmountPaise { get; set; }
    public long PlatformFeePaise { get; set; }
    public string Currency { get; set; } = "INR";
    public PurchaseStatus Status { get; set; } = PurchaseStatus.Created;
    public string? RazorpayOrderId { get; set; }
    public string? RazorpayPaymentId { get; set; }
    public string? RazorpaySignature { get; set; }
    public string? IdempotencyKey { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? PaidAtUtc { get; set; }
    public byte[] RowVer { get; set; } = Array.Empty<byte>();

    public User? Teacher { get; set; }
    public Course? Course { get; set; }
}

public sealed class PaymentWebhookEvent
{
    public Guid Id { get; set; }
    public string EventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string? RazorpayOrderId { get; set; }
    public string? RazorpayPaymentId { get; set; }
    public string PayloadHash { get; set; } = string.Empty;
    public DateTime ProcessedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class LiveSession
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string CourseId { get; set; } = string.Empty;
    public string TrainerName { get; set; } = string.Empty;
    public string TrainerAvatarUrl { get; set; } = string.Empty;
    public DateTime ScheduledAtUtc { get; set; }
    public string TimeLabel { get; set; } = string.Empty;
    public int DurationMinutes { get; set; }
    public int Capacity { get; set; }
    public decimal SeatPriceInr { get; set; }
    public string MeetingRoomCode { get; set; } = string.Empty;
    public string? YoutubeVideoId { get; set; }
    public string StreamPlatform { get; set; } = "OU Live Room";
    public string? MeetingUrl { get; set; }
    public LiveSessionStatus Status { get; set; } = LiveSessionStatus.Upcoming;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Course? Course { get; set; }
    public ICollection<LiveSessionBooking> Bookings { get; set; } = new List<LiveSessionBooking>();
}

public sealed class LiveSessionBooking
{
    public string LiveSessionId { get; set; } = string.Empty;
    public string TeacherId { get; set; } = string.Empty;
    public DateTime BookedAtUtc { get; set; } = DateTime.UtcNow;

    public LiveSession? LiveSession { get; set; }
    public User? Teacher { get; set; }
}

public sealed class ReflectionNote
{
    public string Id { get; set; } = string.Empty;
    public string CourseId { get; set; } = string.Empty;
    public string LessonId { get; set; } = string.Empty;
    public string TeacherId { get; set; } = string.Empty;
    public string TimestampLabel { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class CourseQuestion
{
    public string Id { get; set; } = string.Empty;
    public string CourseId { get; set; } = string.Empty;
    public string LessonId { get; set; } = string.Empty;
    public string AuthorUserId { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string QuestionText { get; set; } = string.Empty;
    public string? AnswerText { get; set; }
    public string? AnsweredByName { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? AnsweredAtUtc { get; set; }
}

public sealed class NotificationItem
{
    public string Id { get; set; } = string.Empty;
    public string TargetRole { get; set; } = "Teacher";
    public string? TargetUserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public string? LinkPath { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class PricingSettings
{
    public int Id { get; set; } = 1;
    public decimal OfflineAddonInr { get; set; } = 800m;
    public decimal LiveSeatDefaultInr { get; set; } = 3999m;
    public decimal PlatformFeePercent { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class AuditLog
{
    public long Id { get; set; }
    public string? ActorUserId { get; set; }
    public string? ActorEmail { get; set; }
    public string? ActorRole { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string? DetailsJson { get; set; }
    public string? IpAddress { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class CourseReview
{
    public string Id { get; set; } = string.Empty;
    public string CourseId { get; set; } = string.Empty;
    public string AuthorUserId { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorRoleLabel { get; set; } = "Teacher";
    public int Rating { get; set; } = 5;
    public string Comment { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class Announcement
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Audience { get; set; } = "all";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class EmailOtpVerification
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string OtpHash { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public int AttemptCount { get; set; }
    public bool IsVerified { get; set; }
    public DateTime? ConsumedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class Coupon
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int DiscountPercent { get; set; }
    public string Audience { get; set; } = "all"; // teacher | student | all
    public string Scope { get; set; } = "global"; // global | targeted
    public string TargetUserIdsJson { get; set; } = "[]";
    public bool ShowOnPortal { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
