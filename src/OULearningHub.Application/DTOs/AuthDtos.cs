using System.ComponentModel.DataAnnotations;
using OULearningHub.Domain.Enums;

namespace OULearningHub.Application.DTOs;

public sealed record LoginRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(6), MaxLength(128)] string Password
);

public sealed record RegisterTeacherRequest(
    [Required, MinLength(2), MaxLength(160)] string Name,
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8), MaxLength(128)] string Password,
    [Required, MinLength(2), MaxLength(240)] string School,
    [MaxLength(160)] string? Subject = null
);

public sealed record RegisterStudentRequest(
    [Required, MinLength(2), MaxLength(160)] string Name,
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8), MaxLength(128)] string Password,
    [MaxLength(240)] string? Institution = null,
    [MaxLength(160)] string? ProgramOrSubject = null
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

public sealed record UpdateProfileRequest(
    [property: Required, MinLength(2), MaxLength(160)] string Name,
    [property: Required, MaxLength(240)] string School,
    [property: Required, MaxLength(160)] string Subject,
    [property: MaxLength(1000)] string Bio,
    decimal PdHoursTarget
);
