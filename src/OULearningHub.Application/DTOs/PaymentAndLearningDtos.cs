using System.ComponentModel.DataAnnotations;
using OULearningHub.Domain.Enums;

namespace OULearningHub.Application.DTOs;

public sealed record CreateRazorpayOrderRequest(
    [property: Required] IReadOnlyList<CheckoutItemInput> Items,
    string? CouponCode,
    string? IdempotencyKey
);

public sealed record CheckoutItemInput(
    [property: Required] string CourseId,
    [property: Required] AccessFormat Format
);

public sealed record RazorpayOrderResponse(
    string RazorpayKeyId,
    string RazorpayOrderId,
    long AmountPaise,
    string Currency,
    string Receipt,
    IReadOnlyList<string> PurchaseIds
);

public sealed record VerifyRazorpayPaymentRequest(
    [property: Required] string RazorpayOrderId,
    [property: Required] string RazorpayPaymentId,
    [property: Required] string RazorpaySignature
);

public sealed record PurchaseDto(
    string Id,
    string Reference,
    string TeacherId,
    string TeacherName,
    string CourseId,
    string CourseTitle,
    string Format,
    decimal AmountInr,
    string Currency,
    string Status,
    string? RazorpayOrderId,
    string? RazorpayPaymentId,
    DateTime CreatedAtUtc,
    DateTime? PaidAtUtc
);

public sealed record BlobUploadResultDto(
    string BlobPath,
    string ContainerName,
    string FileName,
    string ContentType,
    long SizeBytes,
    string ReadSasUrl
);

public sealed record CreateLiveSessionRequest(
    [property: Required, MaxLength(240)] string Title,
    [property: Required] string CourseId,
    [property: Required, MaxLength(160)] string TrainerName,
    DateTime ScheduledAtUtc,
    [property: Required, MaxLength(80)] string TimeLabel,
    int DurationMinutes,
    int Capacity,
    decimal SeatPriceInr,
    string? YoutubeVideoId,
    string StreamPlatform,
    string? MeetingUrl,
    LiveSessionStatus Status
);

public sealed record UpdateLiveSessionStatusRequest([property: Required] LiveSessionStatus Status);

public sealed record LiveSessionDto(
    string Id,
    string Title,
    string CourseId,
    string CourseTitle,
    string TrainerName,
    string TrainerAvatar,
    DateTime ScheduledAtUtc,
    string TimeLabel,
    int DurationMinutes,
    int Capacity,
    IReadOnlyList<string> BookedTeacherIds,
    decimal SeatPriceInr,
    string MeetingRoomCode,
    string? YoutubeVideoId,
    string StreamPlatform,
    string? MeetingUrl,
    string Status
);

public sealed record SubmitQuizAttemptRequest(
    [property: Required] Dictionary<string, int> SelectedOptionByQuestionId
);

public sealed record QuizAttemptResultDto(
    int CorrectCount,
    int TotalQuestions,
    int ScorePercent,
    int PassingScorePercent,
    bool Passed
);
