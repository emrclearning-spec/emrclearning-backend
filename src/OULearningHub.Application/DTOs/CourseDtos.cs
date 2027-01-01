using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using OULearningHub.Domain.Enums;

namespace OULearningHub.Application.DTOs;

public sealed record QuizQuestionDto(
    string Id,
    string Prompt,
    IReadOnlyList<string> Options,
    int CorrectOptionIndex,
    string? Explanation
);

public sealed record CourseLessonDto(
    string Id,
    string Title,
    string Type,
    string Duration,
    int DurationMinutes,
    bool IsFreePreview,
    string? FileSize,
    string? Summary,
    string? YoutubeVideoId,
    string? VideoBlobUrl,
    string? PdfBlobUrl,
    string? QuizUrl,
    int? PassingScorePercent,
    IReadOnlyList<QuizQuestionDto>? QuizQuestions
);

public sealed record CourseModuleDto(
    string Id,
    string Title,
    IReadOnlyList<CourseLessonDto> Lessons
);

public sealed record CourseMaterialDto(
    string Id,
    string Title,
    string FileType,
    string Size,
    string Description,
    string? DownloadUrl
);

public sealed record CoursePricingDto(
    decimal Online,
    decimal Offline,
    decimal Live,
    decimal BasePrice,
    string? CouponCode
);

public sealed record CourseDto(
    string Id,
    string Title,
    string Subtitle,
    string Description,
    string CategoryId,
    string CategoryName,
    string Subcategory,
    string TrainerName,
    string TrainerTitle,
    string TrainerBio,
    string TrainerAvatar,
    int TrainerTrainedCount,
    string Thumbnail,
    string PromoVideoName,
    string? YoutubePlaylistId,
    string? YoutubePlaylistUrl,
    string DurationLabel,
    decimal Rating,
    int ReviewCount,
    int EnrolledCount,
    string GradeLevel,
    string Language,
    string Difficulty,
    decimal PdHours,
    string Status,
    string TargetAudienceRole,
    IReadOnlyList<string> Tags,
    string BadgeLabel,
    string BadgeTone,
    CoursePricingDto Pricing,
    IReadOnlyList<string> LearningObjectives,
    IReadOnlyList<string> TargetAudience,
    IReadOnlyList<CourseModuleDto> Modules,
    IReadOnlyList<CourseMaterialDto> Materials,
    DateTime UpdatedAtUtc
);

public sealed record CourseMediaUploadDto(
    string? LessonId,
    string? ModuleId,
    string? MaterialId,
    string? Title,
    string? FileName,
    string? ContentType,
    string? Base64Data,
    string? BlobPath
);

public sealed record UpsertCourseRequest(
    [Required, MinLength(3), MaxLength(240)] string Title,
    [Required, MaxLength(360)] string Subtitle,
    [Required, MinLength(15)] string Description,
    [Required] string CategoryId,
    string Subcategory,
    [Required] string TrainerName,
    string TrainerTitle,
    string TrainerBio,
    string ThumbnailUrl,
    string? ThumbnailBlobPath,
    string? PromoVideoBlobPath,
    string PromoVideoName,
    string? YoutubePlaylistId,
    string? YoutubePlaylistUrl,
    string GradeLevel,
    string Language,
    string Difficulty,
    decimal PdHours,
    CourseStatus Status,
    CourseAudienceRole TargetAudienceRole,
    IReadOnlyList<string> Tags,
    CoursePricingDto Pricing,
    IReadOnlyList<string> LearningObjectives,
    IReadOnlyList<string> TargetAudience,
    IReadOnlyList<CourseModuleDto> Modules,
    IReadOnlyList<CourseMaterialDto> Materials,
    [property: JsonPropertyName("course-videos")] IReadOnlyList<CourseMediaUploadDto>? CourseVideos = null,
    [property: JsonPropertyName("course-materials")] IReadOnlyList<CourseMediaUploadDto>? CourseMaterials = null
);

public sealed record UpdateCourseStatusRequest([Required] CourseStatus Status);
