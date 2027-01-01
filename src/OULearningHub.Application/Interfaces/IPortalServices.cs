using System.ComponentModel.DataAnnotations;
using OULearningHub.Application.DTOs;
using OULearningHub.Domain.Enums;

namespace OULearningHub.Application.Interfaces;

public sealed record CategoryDto(
    string Id,
    string Slug,
    string Name,
    string Description,
    string Icon,
    string ColorVariant,
    int VideoCount
);

public sealed record UpsertCategoryRequest(
    [Required, MaxLength(120)] string Name,
    [Required, MaxLength(500)] string Description,
    [Required, MaxLength(64)] string Icon,
    [Required] string ColorVariant,
    int VideoCount = 12
);

public sealed record EnrollmentDto(
    string Id,
    string TeacherId,
    string CourseId,
    string Format,
    string? LastLessonId,
    int ProgressPercent,
    bool IsOfflinePackageDownloaded,
    string? CertificateCode,
    DateTime EnrolledAtUtc,
    DateTime? CompletedAtUtc,
    IReadOnlyList<string> CompletedLessonIds,
    IReadOnlyList<string> OfflineDownloadedLessonIds,
    IReadOnlyList<string> BookmarkedLessonIds,
    IReadOnlyDictionary<string, int>? LessonPositionSeconds = null
);

public sealed record ReflectionNoteDto(
    string Id,
    string CourseId,
    string LessonId,
    string TeacherId,
    string TimestampLabel,
    string Content,
    DateTime CreatedAtUtc
);

public sealed record CourseQuestionDto(
    string Id,
    string CourseId,
    string LessonId,
    string AuthorUserId,
    string AuthorName,
    string QuestionText,
    string? AnswerText,
    string? AnsweredByName,
    DateTime CreatedAtUtc,
    DateTime? AnsweredAtUtc
);

public sealed record NotificationDto(
    string Id,
    string TargetRole,
    string Title,
    string Message,
    bool IsRead,
    string? LinkPath,
    DateTime CreatedAtUtc
);

public sealed record PricingSettingsDto(
    decimal OfflineAddonInr,
    decimal LiveSeatDefaultInr,
    decimal PlatformFeePercent
);

public sealed record DashboardAnalyticsDto(
    int ActiveTeachers,
    int PublishedCourses,
    int PendingCourses,
    decimal GrossRevenueInr,
    int ActiveLiveSessions,
    decimal OnlineRevenueInr,
    decimal OfflineRevenueInr,
    decimal LiveRevenueInr
);

public sealed record CourseReviewDto(
    string Id,
    string CourseId,
    string AuthorName,
    string AuthorRoleLabel,
    int Rating,
    string Comment,
    DateTime CreatedAtUtc
);

public sealed record CreateCourseReviewRequest(
    [Range(1, 5)] int Rating,
    [Required, MaxLength(1200)] string Comment
);

public sealed record CampusPassDto(
    string PassId,
    string HolderName,
    string Role,
    string Institution,
    string CourseId,
    string CourseTitle,
    string Venue,
    string ValidHours
);

public sealed record AnnouncementDto(
    string Id,
    string Title,
    string Message,
    string Audience,
    bool IsActive,
    DateTime CreatedAtUtc
);

public sealed record CreateAnnouncementRequest(
    [Required, MaxLength(200)] string Title,
    [Required, MaxLength(1200)] string Message,
    [Required] string Audience
);

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<CategoryDto> CreateAsync(UpsertCategoryRequest request, string adminId, string adminEmail, CancellationToken cancellationToken = default);
    Task<CategoryDto> UpdateAsync(string id, UpsertCategoryRequest request, string adminId, string adminEmail, CancellationToken cancellationToken = default);
    Task DeleteAsync(string id, string adminId, string adminEmail, CancellationToken cancellationToken = default);
}

public interface IEnrollmentService
{
    Task<IReadOnlyList<EnrollmentDto>> GetTeacherEnrollmentsAsync(string teacherId, CancellationToken cancellationToken = default);
    Task<EnrollmentDto> ToggleLessonCompletionAsync(string teacherId, string courseId, string lessonId, CancellationToken cancellationToken = default);
    Task<EnrollmentDto> ToggleLessonOfflineAsync(string teacherId, string courseId, string lessonId, CancellationToken cancellationToken = default);
    Task<EnrollmentDto> ToggleBookmarkAsync(string teacherId, string courseId, string lessonId, CancellationToken cancellationToken = default);
    Task<EnrollmentDto> SaveLessonPositionAsync(string teacherId, string courseId, string lessonId, int positionSeconds, CancellationToken cancellationToken = default);
    Task<QuizAttemptResultDto> SubmitQuizAttemptAsync(string teacherId, string courseId, string lessonId, SubmitQuizAttemptRequest request, CancellationToken cancellationToken = default);
    Task<string> GetProtectedContentSasUrlAsync(string userId, string userRole, string courseId, string lessonId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ReflectionNoteDto>> GetNotesAsync(string courseId, string teacherId, CancellationToken cancellationToken = default);
    Task<ReflectionNoteDto> AddNoteAsync(string courseId, string lessonId, string teacherId, string timestampLabel, string content, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CourseQuestionDto>> GetQuestionsAsync(string courseId, CancellationToken cancellationToken = default);
    Task<CourseQuestionDto> AskQuestionAsync(string courseId, string lessonId, string userId, string authorName, string questionText, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CourseQuestionDto>> GetAllQuestionsAsync(CancellationToken cancellationToken = default);
    Task<CourseQuestionDto> AnswerQuestionAsync(string questionId, string answerText, string answeredByName, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CourseReviewDto>> GetReviewsAsync(string courseId, CancellationToken cancellationToken = default);
    Task<CourseReviewDto> AddReviewAsync(string courseId, string userId, string authorName, string authorRole, CreateCourseReviewRequest request, CancellationToken cancellationToken = default);
    Task<CampusPassDto> GetCampusPassAsync(string userId, string courseId, CancellationToken cancellationToken = default);
}

public interface ILiveSessionService
{
    Task<IReadOnlyList<LiveSessionDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<LiveSessionDto> CreateAsync(CreateLiveSessionRequest request, string adminId, string adminEmail, CancellationToken cancellationToken = default);
    Task<LiveSessionDto> UpdateStatusAsync(string id, LiveSessionStatus status, string adminId, string adminEmail, CancellationToken cancellationToken = default);
    Task<LiveSessionDto> ToggleBookingAsync(string sessionId, string teacherId, CancellationToken cancellationToken = default);
    Task DeleteAsync(string id, string adminId, string adminEmail, CancellationToken cancellationToken = default);
}

public sealed record AdminCreateUserRequest(
    [Required, MinLength(2), MaxLength(160)] string Name,
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required] UserRole Role,
    [MaxLength(240)] string? School = null,
    [MaxLength(160)] string? Subject = null,
    [MaxLength(128)] string? Password = null,
    bool GeneratePassword = true,
    bool SendCredentialsEmail = true
);

public sealed record AdminCreateUserResultDto(
    UserProfileDto User,
    string? GeneratedPassword,
    bool EmailSent
);

public interface IAdminOperationsService
{
    Task<IReadOnlyList<UserProfileDto>> GetTeachersAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StaffTrainerDto>> GetStaffTrainersAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StudentDirectoryDto>> GetStudentsAsync(CancellationToken cancellationToken = default);
    Task<UserProfileDto> SetTeacherStatusAsync(string teacherId, UserStatus status, string adminId, string adminEmail, CancellationToken cancellationToken = default);
    Task<UserProfileDto> SetUserRoleAsync(string userId, UserRole role, string adminId, string adminEmail, bool callerIsSuperAdmin = false, CancellationToken cancellationToken = default);
    Task<AdminCreateUserResultDto> CreateUserAsync(AdminCreateUserRequest request, string adminId, string adminEmail, bool callerIsSuperAdmin = false, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AnnouncementDto>> GetAnnouncementsAsync(string? audience = null, CancellationToken cancellationToken = default);
    Task<AnnouncementDto> CreateAnnouncementAsync(CreateAnnouncementRequest request, string adminId, string adminEmail, CancellationToken cancellationToken = default);
    Task<AnnouncementDto> ToggleAnnouncementAsync(string id, string adminId, string adminEmail, CancellationToken cancellationToken = default);
    Task DeleteAnnouncementAsync(string id, string adminId, string adminEmail, CancellationToken cancellationToken = default);
    Task<PricingSettingsDto> GetPricingSettingsAsync(CancellationToken cancellationToken = default);
    Task<PricingSettingsDto> UpdatePricingSettingsAsync(PricingSettingsDto dto, string adminId, string adminEmail, CancellationToken cancellationToken = default);
    Task<DashboardAnalyticsDto> GetDashboardAnalyticsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<NotificationDto>> GetNotificationsAsync(string role, string userId, CancellationToken cancellationToken = default);
    Task MarkAllNotificationsReadAsync(string role, string userId, CancellationToken cancellationToken = default);
}
