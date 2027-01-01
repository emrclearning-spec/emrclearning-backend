using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OULearningHub.Application.Common;
using OULearningHub.Application.DTOs;
using OULearningHub.Application.Interfaces;
using OULearningHub.Domain.Entities;
using OULearningHub.Domain.Enums;
using OULearningHub.Domain.Exceptions;
using OULearningHub.Infrastructure.Persistence;

namespace OULearningHub.Infrastructure.Services;

public sealed class AuthService : IAuthService
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private readonly OULearningHubDbContext _db;
    private readonly IPasswordHasherService _hasher;
    private readonly IJwtTokenService _jwt;
    private readonly IAuditLogger _audit;
    private readonly JwtOptions _jwtOptions;
    private readonly IPasswordTransportCryptoService? _transportCrypto;
    private readonly IZohoOtpService? _zohoOtp;
    private readonly ZohoEmailOptions _zohoOptions;

    public AuthService(
        OULearningHubDbContext db,
        IPasswordHasherService hasher,
        IJwtTokenService jwt,
        IAuditLogger audit,
        IOptions<JwtOptions> jwtOptions,
        IPasswordTransportCryptoService? transportCrypto = null,
        IZohoOtpService? zohoOtp = null,
        IOptions<ZohoEmailOptions>? zohoOptions = null)
    {
        _db = db;
        _hasher = hasher;
        _jwt = jwt;
        _audit = audit;
        _jwtOptions = jwtOptions.Value;
        _transportCrypto = transportCrypto;
        _zohoOtp = zohoOtp;
        _zohoOptions = zohoOptions?.Value ?? new ZohoEmailOptions();
    }

    public async Task<AuthResponse> LoginAsync(
        LoginRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Email.ToLower() == normalizedEmail,
            cancellationToken
        );

        if (user is null)
        {
            throw new UnauthorizedDomainException("Invalid email or password.");
        }

        if (user.Status == UserStatus.Blocked)
        {
            throw new ForbiddenDomainException("Your educator account has been suspended by an administrator.");
        }

        if (user.LockoutEndUtc is not null && user.LockoutEndUtc > DateTime.UtcNow)
        {
            throw new ForbiddenDomainException("Account temporarily locked due to repeated failed sign-in attempts.");
        }

        var plainPassword = _transportCrypto?.DecryptPassword(request.EncryptedPassword, request.Password) ?? request.Password ?? string.Empty;
        bool passwordValid;
        try
        {
            passwordValid = _hasher.VerifyPassword(plainPassword, user.PasswordHash);
        }
        catch (FormatException)
        {
            passwordValid = false;
        }

        if (!passwordValid)
        {
            user.FailedLoginAttempts++;
            if (user.FailedLoginAttempts >= MaxFailedAttempts)
            {
                user.LockoutEndUtc = DateTime.UtcNow.Add(LockoutDuration);
                user.FailedLoginAttempts = 0;
            }
            user.UpdatedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedDomainException("Invalid email or password.");
        }

        user.FailedLoginAttempts = 0;
        user.LockoutEndUtc = null;
        user.UpdatedAtUtc = DateTime.UtcNow;

        var response = await IssueTokensAsync(user, ipAddress, cancellationToken);
        await _audit.LogAsync("auth.login", "User", user.Id, user.Id, user.Email, user.Role.ToString(), null, ipAddress, cancellationToken);
        return response;
    }

    public async Task<(DateTime ExpiresAtUtc, string? DevPreviewOtp)> SendLoginOtpAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        if (_zohoOtp is null)
        {
            throw new DomainException("OTP service is not configured.", "otp_unavailable", 503);
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(
            u => u.Email.ToLower() == normalizedEmail,
            cancellationToken);

        if (user is null)
        {
            throw new UnauthorizedDomainException("No account found with this email address.");
        }

        if (user.Status == UserStatus.Blocked)
        {
            throw new ForbiddenDomainException("Your account has been suspended by an administrator.");
        }

        if (user.LockoutEndUtc is not null && user.LockoutEndUtc > DateTime.UtcNow)
        {
            throw new ForbiddenDomainException("Account temporarily locked due to repeated failed sign-in attempts.");
        }

        return await _zohoOtp.SendOtpAsync(normalizedEmail, user.Name, cancellationToken);
    }

    public async Task<AuthResponse> LoginWithOtpAsync(
        LoginWithOtpRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (_zohoOtp is null)
        {
            throw new DomainException("OTP service is not configured.", "otp_unavailable", 503);
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Email.ToLower() == normalizedEmail,
            cancellationToken)
            ?? throw new UnauthorizedDomainException("No account found with this email address.");

        if (user.Status == UserStatus.Blocked)
        {
            throw new ForbiddenDomainException("Your account has been suspended by an administrator.");
        }

        if (user.LockoutEndUtc is not null && user.LockoutEndUtc > DateTime.UtcNow)
        {
            throw new ForbiddenDomainException("Account temporarily locked due to repeated failed sign-in attempts.");
        }

        await _zohoOtp.VerifyOtpAsync(normalizedEmail, request.OtpCode, markConsumed: true, cancellationToken);

        user.FailedLoginAttempts = 0;
        user.LockoutEndUtc = null;
        user.UpdatedAtUtc = DateTime.UtcNow;

        var response = await IssueTokensAsync(user, ipAddress, cancellationToken);
        await _audit.LogAsync("auth.login_otp", "User", user.Id, user.Id, user.Email, user.Role.ToString(), null, ipAddress, cancellationToken);
        return response;
    }

    public async Task<(DateTime ExpiresAtUtc, string? DevPreviewOtp)> SendForgotPasswordOtpAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        if (_zohoOtp is null)
        {
            throw new DomainException("OTP service is not configured.", "otp_unavailable", 503);
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(
            u => u.Email.ToLower() == normalizedEmail,
            cancellationToken);

        if (user is null)
        {
            // Avoid leaking whether an email is registered
            return (DateTime.UtcNow.AddMinutes(10), null);
        }

        if (user.Status == UserStatus.Blocked)
        {
            throw new ForbiddenDomainException("Your account has been suspended by an administrator.");
        }

        return await _zohoOtp.SendOtpAsync(normalizedEmail, user.Name, cancellationToken);
    }

    public async Task ResetPasswordWithOtpAsync(
        ResetPasswordWithOtpRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (_zohoOtp is null)
        {
            throw new DomainException("OTP service is not configured.", "otp_unavailable", 503);
        }

        var plainNewPassword = _transportCrypto?.DecryptPassword(request.EncryptedNewPassword, request.NewPassword)
            ?? request.NewPassword
            ?? string.Empty;

        if (plainNewPassword.Length < 8)
        {
            throw new DomainException("New password must be at least 8 characters.", "weak_password", 400);
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Email.ToLower() == normalizedEmail,
            cancellationToken)
            ?? throw new UnauthorizedDomainException("Invalid email or verification OTP.");

        if (user.Status == UserStatus.Blocked)
        {
            throw new ForbiddenDomainException("Your account has been suspended by an administrator.");
        }

        await _zohoOtp.VerifyOtpAsync(normalizedEmail, request.OtpCode, markConsumed: true, cancellationToken);

        user.PasswordHash = _hasher.HashPassword(plainNewPassword);
        user.FailedLoginAttempts = 0;
        user.LockoutEndUtc = null;
        user.UpdatedAtUtc = DateTime.UtcNow;

        var activeTokens = await _db.RefreshTokens
            .Where(t => t.UserId == user.Id && t.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var t in activeTokens)
        {
            t.RevokedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("auth.password_reset", "User", user.Id, user.Id, user.Email, user.Role.ToString(), null, ipAddress, cancellationToken);
    }

    public async Task<AuthResponse> RegisterTeacherAsync(
        RegisterTeacherRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var plainPassword = _transportCrypto?.DecryptPassword(request.EncryptedPassword, request.Password) ?? request.Password ?? string.Empty;
        if (_zohoOtp is not null && (_zohoOptions.RequireOtpOnRegister || !string.IsNullOrWhiteSpace(request.OtpCode)))
        {
            await _zohoOtp.VerifyOtpAsync(request.Email, request.OtpCode ?? string.Empty, true, cancellationToken);
        }
        return await RegisterWithRoleAsync(
            request.Name,
            request.Email,
            plainPassword,
            request.School,
            request.Subject?.Trim() ?? string.Empty,
            UserRole.Teacher,
            ipAddress,
            cancellationToken);
    }

    public async Task<AuthResponse> RegisterStudentAsync(
        RegisterStudentRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var plainPassword = _transportCrypto?.DecryptPassword(request.EncryptedPassword, request.Password) ?? request.Password ?? string.Empty;
        if (_zohoOtp is not null && (_zohoOptions.RequireOtpOnRegister || !string.IsNullOrWhiteSpace(request.OtpCode)))
        {
            await _zohoOtp.VerifyOtpAsync(request.Email, request.OtpCode ?? string.Empty, true, cancellationToken);
        }
        return await RegisterWithRoleAsync(
            request.Name,
            request.Email,
            plainPassword,
            request.Institution?.Trim() ?? string.Empty,
            request.ProgramOrSubject?.Trim() ?? string.Empty,
            UserRole.Student,
            ipAddress,
            cancellationToken);
    }

    private async Task<AuthResponse> RegisterWithRoleAsync(
        string name,
        string email,
        string password,
        string school,
        string subject,
        UserRole role,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var exists = await _db.Users.AnyAsync(
            u => u.Email.ToLower() == normalizedEmail,
            cancellationToken
        );

        if (exists)
        {
            throw new ConflictDomainException("An account with this email already exists.");
        }

        var parts = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var initials = string.Concat(parts.Take(2).Select(p => char.ToUpperInvariant(p[0])));
        if (string.IsNullOrEmpty(initials)) initials = role == UserRole.Student ? "ST" : "ED";

        // Public registration strictly permits Teacher or Student only (never Admin)
        var prefix = role == UserRole.Student ? "usr-student" : "usr-teacher";
        var user = new User
        {
            Id = $"{prefix}-{Guid.NewGuid():N}"[..24],
            Name = name.Trim(),
            Email = normalizedEmail,
            PasswordHash = _hasher.HashPassword(password),
            Role = role,
            School = school.Trim(),
            Subject = subject.Trim(),
            Initials = initials,
            Bio = role == UserRole.Student
                ? "Student enrolled in Sanskrit Academy & EMRC Learning Hub subject tracks."
                : "Classroom educator pursuing accredited professional development on EMRC Learning Hub.",
            Status = UserStatus.Active,
            PdHoursTarget = 30m,
            JoinedAtUtc = DateTime.UtcNow,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        var response = await IssueTokensAsync(user, ipAddress, cancellationToken);
        await _audit.LogAsync("auth.register", "User", user.Id, user.Id, user.Email, user.Role.ToString(), null, ipAddress, cancellationToken);
        if (_zohoOtp is not null)
        {
            await _zohoOtp.SendRegistrationConfirmationEmailAsync(user.Email, user.Name, user.Role.ToString(), cancellationToken);
        }
        return response;
    }

    public async Task<AuthResponse> RefreshAsync(
        RefreshTokenRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = _jwt.HashTokenSha256(request.RefreshToken);
        var existing = await _db.RefreshTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

        if (existing?.User is null || !existing.IsActive)
        {
            throw new UnauthorizedDomainException("Invalid or expired refresh token.");
        }

        if (existing.User.Status == UserStatus.Blocked)
        {
            throw new ForbiddenDomainException("User account is suspended.");
        }

        var (accessToken, accessExp) = _jwt.GenerateAccessToken(existing.User);
        var newRawRefresh = _jwt.GenerateRefreshTokenRaw();
        var newHash = _jwt.HashTokenSha256(newRawRefresh);

        existing.RevokedAtUtc = DateTime.UtcNow;
        existing.ReplacedByTokenHash = newHash;

        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = existing.UserId,
            TokenHash = newHash,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenDays),
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByIp = ipAddress
        });

        await _db.SaveChangesAsync(cancellationToken);
        return new AuthResponse(accessToken, accessExp, newRawRefresh, MapUser(existing.User));
    }

    public async Task RevokeRefreshTokenAsync(string rawRefreshToken, CancellationToken cancellationToken = default)
    {
        var hash = _jwt.HashTokenSha256(rawRefreshToken);
        var token = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is not null && token.RevokedAtUtc is null)
        {
            token.RevokedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<UserProfileDto> GetProfileAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException("User not found.");
        return MapUser(user);
    }

    public async Task<UserProfileDto> UpdateProfileAsync(
        string userId,
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException("User not found.");

        user.Name = request.Name.Trim();
        user.School = request.School.Trim();
        user.Subject = request.Subject.Trim();
        user.Bio = request.Bio?.Trim() ?? string.Empty;
        user.PdHoursTarget = Math.Clamp(request.PdHoursTarget, 5m, 200m);
        user.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return MapUser(user);
    }

    private async Task<AuthResponse> IssueTokensAsync(User user, string? ipAddress, CancellationToken cancellationToken)
    {
        var (accessToken, accessExp) = _jwt.GenerateAccessToken(user);
        var rawRefresh = _jwt.GenerateRefreshTokenRaw();
        var hash = _jwt.HashTokenSha256(rawRefresh);

        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = hash,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenDays),
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByIp = ipAddress
        });

        await _db.SaveChangesAsync(cancellationToken);
        return new AuthResponse(accessToken, accessExp, rawRefresh, MapUser(user));
    }

    internal static UserProfileDto MapUser(User u) => new(
        u.Id,
        u.Name,
        u.Email,
        u.Role.ToString(),
        u.School,
        u.Subject,
        u.AvatarBlobUrl,
        u.Initials,
        u.Bio,
        u.Status.ToString(),
        u.PdHoursTarget,
        u.JoinedAtUtc
    );
}
