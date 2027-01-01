using System.ComponentModel.DataAnnotations;

namespace OULearningHub.Application.DTOs;

public sealed record CouponDto(
    string Id,
    string Code,
    string Title,
    string Description,
    int DiscountPercent,
    string Audience,
    string Scope,
    IReadOnlyList<string> TargetUserIds,
    bool ShowOnPortal,
    bool IsActive,
    DateTime? ExpiresAtUtc,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc
);

public sealed record UpsertCouponRequest(
    [Required, MinLength(2), MaxLength(40)] string Code,
    [Required, MaxLength(160)] string Title,
    [MaxLength(600)] string? Description,
    [Range(1, 95)] int DiscountPercent,
    [Required] string Audience,
    [Required] string Scope,
    IReadOnlyList<string>? TargetUserIds,
    bool ShowOnPortal,
    bool IsActive,
    DateTime? ExpiresAtUtc
);

public sealed record ValidateCouponRequest(
    [Required] string Code,
    string? Audience
);

public sealed record CouponValidationResultDto(
    bool Valid,
    string Code,
    string Title,
    int DiscountPercent,
    string Message
);

public sealed record SendCouponRequest(
    IReadOnlyList<string>? UserIds,
    bool SendToAllAudience
);

public sealed record SendCouponResultDto(
    int TargetedCount,
    int SentCount
);

public interface ICouponService
{
    Task<IReadOnlyList<CouponDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<CouponDto?> GetPortalBannerAsync(string audience, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CouponDto>> GetMyCouponsAsync(string userId, string userRole, CancellationToken cancellationToken = default);
    Task<CouponValidationResultDto> ValidateForUserAsync(string code, string? userId, string? userRole, string? requestedAudience, CancellationToken cancellationToken = default);
    Task<CouponDto> CreateAsync(UpsertCouponRequest request, string adminId, string adminEmail, CancellationToken cancellationToken = default);
    Task<CouponDto> UpdateAsync(string id, UpsertCouponRequest request, string adminId, string adminEmail, CancellationToken cancellationToken = default);
    Task DeleteAsync(string id, string adminId, string adminEmail, CancellationToken cancellationToken = default);
    Task<SendCouponResultDto> SendCouponAsync(string id, SendCouponRequest request, string adminId, string adminEmail, CancellationToken cancellationToken = default);
}
