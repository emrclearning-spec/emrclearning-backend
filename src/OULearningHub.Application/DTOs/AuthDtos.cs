using System.ComponentModel.DataAnnotations;
using OULearningHub.Domain.Enums;

namespace OULearningHub.Application.DTOs;

public sealed record LoginRequest(
    [property: Required, EmailAddress, MaxLength(256)] string Email,
    [property: Required, MinLength(6), MaxLength(128)] string Password
);

public sealed record RegisterTeacherRequest(
    [property: Required, MinLength(2), MaxLength(160)] string Name,
    [property: Required, EmailAddress, MaxLength(256)] string Email,
    [property: Required, MinLength(8), MaxLength(128)] string Password,
    [property: Required, MinLength(2), MaxLength(240)] string School,
    [property: Required, MinLength(2), MaxLength(160)] string Subject
);

public sealed record RegisterStudentRequest(
    [property: Required, MinLength(2), MaxLength(160)] string Name,
    [property: Required, EmailAddress, MaxLength(256)] string Email,
    [property: Required, MinLength(8), MaxLength(128)] string Password,
    [property: Required, MinLength(2), MaxLength(240)] string Institution,
    [property: Required, MinLength(2), MaxLength(160)] string ProgramOrSubject
);

public sealed record RefreshTokenRequest(
    [property: Required] string RefreshToken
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
