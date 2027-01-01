using System.ComponentModel.DataAnnotations;
using OULearningHub.Domain.Enums;

namespace OULearningHub.Application.DTOs;

public sealed record LoginRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [MaxLength(128)] string? Password = null,
    [MaxLength(2048)] string? EncryptedPassword = null
);

public sealed record RegisterTeacherRequest(
    [Required, MinLength(2), MaxLength(160)] string Name,
    [Required, EmailAddress, MaxLength(256)] string Email,
    [MaxLength(128)] string? Password = null,
    [Required, MinLength(2), MaxLength(240)] string School = "",
    [MaxLength(160)] string? Subject = null,
    [MaxLength(2048)] string? EncryptedPassword = null,
    [MaxLength(12)] string? OtpCode = null
);

public sealed record RegisterStudentRequest(
    [Required, MinLength(2), MaxLength(160)] string Name,
    [Required, EmailAddress, MaxLength(256)] string Email,
    [MaxLength(128)] string? Password = null,
    [MaxLength(240)] string? Institution = null,
    [MaxLength(160)] string? ProgramOrSubject = null,
    [MaxLength(2048)] string? EncryptedPassword = null,
    [MaxLength(12)] string? OtpCode = null
);

public sealed record SendOtpRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [MaxLength(160)] string? Name = null
);

public sealed record VerifyOtpRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(6), MaxLength(12)] string OtpCode
);

public sealed record LoginWithOtpRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(6), MaxLength(12)] string OtpCode
);

public sealed record ResetPasswordWithOtpRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(6), MaxLength(12)] string OtpCode,
    [MaxLength(128)] string? NewPassword = null,
    [MaxLength(2048)] string? EncryptedNewPassword = null
);

public sealed record PublicKeyResponse(
    string Algorithm,
    string PublicKeySpkiBase64
);

public sealed record RefreshTokenRequest(
    [Required] string RefreshToken
);

public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    UserProfileDto User
);

public sealed record UserProfileDto(
    string Id,
    string Name,
    string Email,
    string Role,
    string School,
    string Subject,
    string? AvatarUrl,
    string Initials,
    string Bio,
    string Status,
    decimal PdHoursTarget,
    DateTime JoinedAtUtc
);

public sealed record StaffTrainerDto(
    string Name,
    string Subject
);

public sealed record StudentEnrolledCourseDto(
    string CourseId,
    string CourseTitle,
    string Format,
    int ProgressPercent,
    DateTime EnrolledAtUtc,
    DateTime? CompletedAtUtc
);

public sealed record StudentDirectoryDto(
    string Id,
    string Name,
    string Email,
    string Role,
    string School,
    string Subject,
    string? AvatarUrl,
    string Initials,
    string Bio,
    string Status,
    decimal PdHoursTarget,
    DateTime JoinedAtUtc,
    int EnrollmentCount,
    int AvgProgressPercent,
    IReadOnlyList<StudentEnrolledCourseDto> Enrollments
);

public sealed record UpdateProfileRequest(
    [Required, MinLength(2), MaxLength(160)] string Name,
    [Required, MaxLength(240)] string School,
    [Required, MaxLength(160)] string Subject,
    [MaxLength(1000)] string Bio,
    decimal PdHoursTarget
);
