using OULearningHub.Domain.Enums;

namespace OULearningHub.Domain.Entities;

public sealed class Category
{
    public string Id { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public string ColorVariant { get; set; } = "primary";
    public int VideoCount { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<Course> Courses { get; set; } = new List<Course>();
}

public sealed class Course
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public string Subcategory { get; set; } = string.Empty;
    public string TrainerName { get; set; } = string.Empty;
    public string TrainerTitle { get; set; } = string.Empty;
    public string TrainerBio { get; set; } = string.Empty;
    public string TrainerAvatarUrl { get; set; } = string.Empty;
    public int TrainerTrainedCount { get; set; }
    public string? ThumbnailBlobPath { get; set; }
    public string ThumbnailUrl { get; set; } = string.Empty;
    public string? PromoVideoBlobPath { get; set; }
    public string PromoVideoName { get; set; } = string.Empty;
    public string? YoutubePlaylistId { get; set; }
    public string? YoutubePlaylistUrl { get; set; }
    public string DurationLabel { get; set; } = string.Empty;
    public decimal Rating { get; set; } = 4.90m;
    public int ReviewCount { get; set; }
    public int EnrolledCount { get; set; }
    public string GradeLevel { get; set; } = string.Empty;
    public string Language { get; set; } = "English";
    public string Difficulty { get; set; } = "Intermediate";
    public decimal PdHours { get; set; } = 4.00m;
    public CourseStatus Status { get; set; } = CourseStatus.Draft;
    public CourseAudienceRole TargetAudienceRole { get; set; } = CourseAudienceRole.Teacher;
    public string QaAdminGroupCsv { get; set; } = string.Empty;
    public string TagsCsv { get; set; } = string.Empty;
    public string BadgeLabel { get; set; } = string.Empty;
    public string BadgeTone { get; set; } = "primary";
    public decimal OnlinePriceInr { get; set; }
    public decimal OfflinePriceInr { get; set; }
    public decimal LivePriceInr { get; set; }
    public decimal BasePriceInr { get; set; }
    public string? CouponCode { get; set; }
    public string LearningObjectivesJson { get; set; } = "[]";
    public string TargetAudienceJson { get; set; } = "[]";
    public string? CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVer { get; set; } = Array.Empty<byte>();

    public Category? Category { get; set; }
    public ICollection<CourseModule> Modules { get; set; } = new List<CourseModule>();
    public ICollection<CourseMaterial> Materials { get; set; } = new List<CourseMaterial>();
}

public sealed class CourseModule
{
    public string Id { get; set; } = string.Empty;
    public string CourseId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int SortOrder { get; set; }

    public Course? Course { get; set; }
    public ICollection<CourseLesson> Lessons { get; set; } = new List<CourseLesson>();
}

public sealed class CourseLesson
{
    public string Id { get; set; } = string.Empty;
    public string ModuleId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public LessonType LessonType { get; set; } = LessonType.Video;
    public string DurationLabel { get; set; } = string.Empty;
    public int DurationMinutes { get; set; } = 15;
    public int SortOrder { get; set; }
    public bool IsFreePreview { get; set; }
    public string? FileSizeLabel { get; set; }
    public string? Summary { get; set; }
    public string? YoutubeVideoId { get; set; }
    public string? VideoBlobPath { get; set; }
    public string? PdfBlobPath { get; set; }
    public string? QuizUrl { get; set; }
    public int? PassingScorePercent { get; set; }

    public CourseModule? Module { get; set; }
    public ICollection<QuizQuestion> QuizQuestions { get; set; } = new List<QuizQuestion>();
}

public sealed class QuizQuestion
{
    public string Id { get; set; } = string.Empty;
    public string LessonId { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
    public string OptionsJson { get; set; } = "[]";
    public int CorrectOptionIndex { get; set; }
    public string? Explanation { get; set; }
    public int SortOrder { get; set; }

    public CourseLesson? Lesson { get; set; }
}

public sealed class CourseMaterial
{
    public string Id { get; set; } = string.Empty;
    public string CourseId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string FileType { get; set; } = "PDF";
    public string SizeLabel { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? BlobPath { get; set; }

    public Course? Course { get; set; }
}
