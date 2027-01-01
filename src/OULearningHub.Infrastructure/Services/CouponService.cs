using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OULearningHub.Application.DTOs;
using OULearningHub.Application.Interfaces;
using OULearningHub.Domain.Entities;
using OULearningHub.Domain.Enums;
using OULearningHub.Domain.Exceptions;
using OULearningHub.Infrastructure.Persistence;

namespace OULearningHub.Infrastructure.Services;

public sealed class CouponService : ICouponService
{
    private readonly OULearningHubDbContext _db;
    private readonly IAuditLogger _audit;
    private readonly IZohoOtpService? _emailService;

    public CouponService(
        OULearningHubDbContext db,
        IAuditLogger audit,
        IZohoOtpService? emailService = null)
    {
        _db = db;
        _audit = audit;
        _emailService = emailService;
    }

    public async Task<IReadOnlyList<CouponDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var list = await _db.Coupons
            .AsNoTracking()
            .OrderByDescending(c => c.UpdatedAtUtc)
            .ToListAsync(cancellationToken);

        return list.Select(MapCoupon).ToList();
    }

    public async Task<CouponDto?> GetPortalBannerAsync(string audience, CancellationToken cancellationToken = default)
    {
        var normAudience = NormalizeAudience(audience);
        var now = DateTime.UtcNow;

        var candidates = await _db.Coupons
            .AsNoTracking()
            .Where(c => c.IsActive
                        && c.ShowOnPortal
                        && c.Scope == "global"
                        && (c.ExpiresAtUtc == null || c.ExpiresAtUtc > now)
                        && (c.Audience == normAudience || c.Audience == "all"))
            .OrderByDescending(c => c.UpdatedAtUtc)
            .ToListAsync(cancellationToken);

        // Enforce strictly 1 coupon shown on a landing page or portal (prefer audience-specific over "all")
        var selected = candidates.FirstOrDefault(c => c.Audience == normAudience)
            ?? candidates.FirstOrDefault(c => c.Audience == "all");

        return selected is null ? null : MapCoupon(selected);
    }

    public async Task<IReadOnlyList<CouponDto>> GetMyCouponsAsync(string userId, string userRole, CancellationToken cancellationToken = default)
    {
        var roleAudience = string.Equals(userRole, "Student", StringComparison.OrdinalIgnoreCase)
            ? "student"
            : "teacher";
        var now = DateTime.UtcNow;

        var active = await _db.Coupons
            .AsNoTracking()
            .Where(c => c.IsActive
                        && (c.ExpiresAtUtc == null || c.ExpiresAtUtc > now)
                        && (c.Audience == roleAudience || c.Audience == "all"))
            .OrderByDescending(c => c.DiscountPercent)
            .ThenByDescending(c => c.UpdatedAtUtc)
            .ToListAsync(cancellationToken);

        return active
            .Where(c => c.Scope == "global" || ParseUserIds(c.TargetUserIdsJson).Contains(userId))
            .Select(MapCoupon)
            .ToList();
    }

    public async Task<CouponValidationResultDto> ValidateForUserAsync(
        string code,
        string? userId,
        string? userRole,
        string? requestedAudience,
        CancellationToken cancellationToken = default)
    {
        var normalizedCode = code.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizedCode))
        {
            return new CouponValidationResultDto(false, string.Empty, string.Empty, 0, "Please enter a coupon code.");
        }

        var coupon = await _db.Coupons
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Code == normalizedCode, cancellationToken);

        if (coupon is null || !coupon.IsActive)
        {
            return new CouponValidationResultDto(false, normalizedCode, string.Empty, 0, "Coupon code is invalid or inactive.");
        }

        if (coupon.ExpiresAtUtc.HasValue && coupon.ExpiresAtUtc.Value <= DateTime.UtcNow)
        {
            return new CouponValidationResultDto(false, normalizedCode, coupon.Title, 0, "This coupon has expired.");
        }

        var effectiveAudience = !string.IsNullOrWhiteSpace(userRole)
            ? (string.Equals(userRole, "Student", StringComparison.OrdinalIgnoreCase) ? "student" : "teacher")
            : NormalizeAudience(requestedAudience);

        if (coupon.Audience != "all" && !string.Equals(coupon.Audience, effectiveAudience, StringComparison.OrdinalIgnoreCase))
        {
            var expectedLabel = coupon.Audience == "student" ? "Student Portal" : "Teacher Portal";
            return new CouponValidationResultDto(false, normalizedCode, coupon.Title, 0, $"This coupon is only valid for {expectedLabel} accounts.");
        }

        if (coupon.Scope == "targeted")
        {
            var allowedIds = ParseUserIds(coupon.TargetUserIdsJson);
            if (string.IsNullOrWhiteSpace(userId) || !allowedIds.Contains(userId))
            {
                return new CouponValidationResultDto(false, normalizedCode, coupon.Title, 0, "This coupon is restricted to selected users.");
            }
        }

        return new CouponValidationResultDto(
            true,
            coupon.Code,
            coupon.Title,
            coupon.DiscountPercent,
            $"{coupon.Code} applied ({coupon.DiscountPercent}% off)."
        );
    }

    public async Task<CouponDto> CreateAsync(
        UpsertCouponRequest request,
        string adminId,
        string adminEmail,
        CancellationToken cancellationToken = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await _db.Coupons.AnyAsync(c => c.Code == code, cancellationToken))
        {
            throw new ConflictDomainException($"Coupon code '{code}' already exists.");
        }

        var audience = NormalizeAudience(request.Audience);
        var scope = NormalizeScope(request.Scope);
        var showOnPortal = scope == "global" && request.ShowOnPortal;
        var targetIds = scope == "targeted"
            ? (request.TargetUserIds ?? Array.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList()
            : new List<string>();

        if (showOnPortal && request.IsActive)
        {
            await ClearOtherPortalBannersAsync(audience, null, cancellationToken);
        }

        var entity = new Coupon
        {
            Id = $"cpn-{Guid.NewGuid():N}"[..16],
            Code = code,
            Title = request.Title.Trim(),
            Description = (request.Description ?? string.Empty).Trim(),
            DiscountPercent = Math.Clamp(request.DiscountPercent, 1, 95),
            Audience = audience,
            Scope = scope,
            TargetUserIdsJson = JsonSerializer.Serialize(targetIds),
            ShowOnPortal = showOnPortal,
            IsActive = request.IsActive,
            ExpiresAtUtc = request.ExpiresAtUtc,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        _db.Coupons.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("coupon.create", "Coupon", entity.Id, adminId, adminEmail, "Admin", $"{entity.Code} ({entity.DiscountPercent}%)", null, cancellationToken);
        return MapCoupon(entity);
    }

    public async Task<CouponDto> UpdateAsync(
        string id,
        UpsertCouponRequest request,
        string adminId,
        string adminEmail,
        CancellationToken cancellationToken = default)
    {
        var entity = await _db.Coupons.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Coupon '{id}' was not found.");

        var code = request.Code.Trim().ToUpperInvariant();
        if (await _db.Coupons.AnyAsync(c => c.Id != id && c.Code == code, cancellationToken))
        {
            throw new ConflictDomainException($"Coupon code '{code}' already exists.");
        }

        var audience = NormalizeAudience(request.Audience);
        var scope = NormalizeScope(request.Scope);
        var showOnPortal = scope == "global" && request.ShowOnPortal;
        var targetIds = scope == "targeted"
            ? (request.TargetUserIds ?? Array.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList()
            : new List<string>();

        if (showOnPortal && request.IsActive)
        {
            await ClearOtherPortalBannersAsync(audience, id, cancellationToken);
        }

        entity.Code = code;
        entity.Title = request.Title.Trim();
        entity.Description = (request.Description ?? string.Empty).Trim();
        entity.DiscountPercent = Math.Clamp(request.DiscountPercent, 1, 95);
        entity.Audience = audience;
        entity.Scope = scope;
        entity.TargetUserIdsJson = JsonSerializer.Serialize(targetIds);
        entity.ShowOnPortal = showOnPortal;
        entity.IsActive = request.IsActive;
        entity.ExpiresAtUtc = request.ExpiresAtUtc;
        entity.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("coupon.update", "Coupon", entity.Id, adminId, adminEmail, "Admin", $"{entity.Code} ({entity.DiscountPercent}%)", null, cancellationToken);
        return MapCoupon(entity);
    }

    public async Task DeleteAsync(string id, string adminId, string adminEmail, CancellationToken cancellationToken = default)
    {
        var entity = await _db.Coupons.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Coupon '{id}' was not found.");

        _db.Coupons.Remove(entity);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("coupon.delete", "Coupon", id, adminId, adminEmail, "Admin", entity.Code, null, cancellationToken);
    }

    public async Task<SendCouponResultDto> SendCouponAsync(
        string id,
        SendCouponRequest request,
        string adminId,
        string adminEmail,
        CancellationToken cancellationToken = default)
    {
        var coupon = await _db.Coupons.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Coupon '{id}' was not found.");

        IQueryable<User> query = _db.Users.AsNoTracking().Where(u => u.Status == UserStatus.Active);

        var explicitIds = (request.UserIds ?? Array.Empty<string>())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct()
            .ToList();

        if (explicitIds.Count > 0)
        {
            query = query.Where(u => explicitIds.Contains(u.Id));
        }
        else if (!request.SendToAllAudience && coupon.Scope == "targeted")
        {
            var savedIds = ParseUserIds(coupon.TargetUserIdsJson);
            query = query.Where(u => savedIds.Contains(u.Id));
        }
        else
        {
            query = coupon.Audience switch
            {
                "teacher" => query.Where(u => u.Role == UserRole.Teacher),
                "student" => query.Where(u => u.Role == UserRole.Student),
                _ => query.Where(u => u.Role == UserRole.Teacher || u.Role == UserRole.Student),
            };
        }

        var recipients = await query.Select(u => new { u.Id, u.Email, u.Name }).ToListAsync(cancellationToken);
        int sentCount = 0;

        if (_emailService is not null)
        {
            var audienceLabel = coupon.Audience switch
            {
                "teacher" => "Educators & Teachers",
                "student" => "University Students",
                _ => "Teachers & Students",
            };

            foreach (var r in recipients)
            {
                var ok = await _emailService.SendCouponEmailAsync(
                    r.Email,
                    r.Name,
                    coupon.Code,
                    coupon.Title,
                    coupon.DiscountPercent,
                    audienceLabel,
                    coupon.ExpiresAtUtc,
                    cancellationToken);
                if (ok) sentCount++;
            }
        }

        await _audit.LogAsync("coupon.send", "Coupon", coupon.Id, adminId, adminEmail, "Admin", $"Targeted={recipients.Count}, Sent={sentCount}", null, cancellationToken);
        return new SendCouponResultDto(recipients.Count, sentCount);
    }

    private async Task ClearOtherPortalBannersAsync(string audience, string? excludeId, CancellationToken cancellationToken)
    {
        var others = await _db.Coupons
            .Where(c => c.ShowOnPortal && c.Scope == "global" && c.Audience == audience && (excludeId == null || c.Id != excludeId))
            .ToListAsync(cancellationToken);

        foreach (var other in others)
        {
            other.ShowOnPortal = false;
            other.UpdatedAtUtc = DateTime.UtcNow;
        }
    }

    private static string NormalizeAudience(string? audience)
        => (audience ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "teacher" => "teacher",
            "student" => "student",
            _ => "all",
        };

    private static string NormalizeScope(string? scope)
        => string.Equals(scope?.Trim(), "targeted", StringComparison.OrdinalIgnoreCase)
            ? "targeted"
            : "global";

    private static IReadOnlyList<string> ParseUserIds(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static CouponDto MapCoupon(Coupon c) => new(
        c.Id,
        c.Code,
        c.Title,
        c.Description,
        c.DiscountPercent,
        c.Audience,
        c.Scope,
        ParseUserIds(c.TargetUserIdsJson),
        c.ShowOnPortal,
        c.IsActive,
        c.ExpiresAtUtc,
        c.CreatedAtUtc,
        c.UpdatedAtUtc
    );
}
