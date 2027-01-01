using OULearningHub.Application.DTOs;
using OULearningHub.Domain.Entities;
using OULearningHub.Domain.Enums;

namespace OULearningHub.Application.Interfaces;

public interface IPasswordHasherService
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string storedHash);
}

public interface IPasswordTransportCryptoService
{
    string GetPublicKeySpkiBase64();
    string DecryptPassword(string? encryptedPassword, string? fallbackPlainPassword);
}

public interface IZohoOtpService
{
    Task<(DateTime ExpiresAtUtc, string? DevPreviewOtp)> SendOtpAsync(
        string email,
        string? name,
        CancellationToken cancellationToken = default);

    Task<bool> VerifyOtpAsync(
        string email,
        string otpCode,
        bool markConsumed,
        CancellationToken cancellationToken = default);

    Task<bool> SendCredentialsEmailAsync(
        string email,
        string name,
        string role,
        string temporaryPassword,
        CancellationToken cancellationToken = default);

    Task<bool> SendRegistrationConfirmationEmailAsync(
        string email,
        string name,
        string role,
        CancellationToken cancellationToken = default);

    Task<bool> SendCouponEmailAsync(
        string email,
        string name,
        string code,
        string title,
        int discountPercent,
        string audienceLabel,
        DateTime? expiresAtUtc,
        CancellationToken cancellationToken = default);
}

public interface IJwtTokenService
{
    (string AccessToken, DateTime ExpiresAtUtc) GenerateAccessToken(User user);
    string GenerateRefreshTokenRaw();
    string HashTokenSha256(string rawToken);
}

public interface IAzureBlobStorageService
{
    Task<BlobUploadResultDto> UploadValidatedBlobAsync(
        string containerKey,
        Stream content,
        string fileName,
        string declaredContentType,
        long sizeBytes,
        CancellationToken cancellationToken = default);

    string GenerateReadSasUrl(string containerKey, string blobPath, TimeSpan lifetime);
    Task DeleteIfExistsAsync(string containerKey, string blobPath, CancellationToken cancellationToken = default);
}

public interface IRazorpayGatewayService
{
    Task<(string OrderId, string KeyId)> CreateOrderAsync(
        long amountPaise,
        string receipt,
        CancellationToken cancellationToken = default);

    bool VerifyPaymentSignature(string razorpayOrderId, string razorpayPaymentId, string signature);
    bool VerifyWebhookSignature(string rawPayload, string razorpayWebhookSignature);
}

public interface IAuditLogger
{
    Task LogAsync(
        string action,
        string entityType,
        string? entityId,
        string? actorUserId,
        string? actorEmail,
        string? actorRole,
        string? detailsJson = null,
        string? ipAddress = null,
        CancellationToken cancellationToken = default);
}

public interface IAuthService
{
    Task<AuthResponse> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task<(DateTime ExpiresAtUtc, string? DevPreviewOtp)> SendLoginOtpAsync(string email, CancellationToken cancellationToken = default);
    Task<AuthResponse> LoginWithOtpAsync(LoginWithOtpRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task<(DateTime ExpiresAtUtc, string? DevPreviewOtp)> SendForgotPasswordOtpAsync(string email, CancellationToken cancellationToken = default);
    Task ResetPasswordWithOtpAsync(ResetPasswordWithOtpRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task<AuthResponse> RegisterTeacherAsync(RegisterTeacherRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task<AuthResponse> RegisterStudentAsync(RegisterStudentRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task RevokeRefreshTokenAsync(string rawRefreshToken, CancellationToken cancellationToken = default);
    Task<UserProfileDto> GetProfileAsync(string userId, CancellationToken cancellationToken = default);
    Task<UserProfileDto> UpdateProfileAsync(string userId, UpdateProfileRequest request, CancellationToken cancellationToken = default);
}

public interface ICourseService
{
    Task<IReadOnlyList<CourseDto>> GetAllAsync(bool publishedOnly, string? categoryId, string? search, CourseAudienceRole? audienceRole = null, CancellationToken cancellationToken = default);
    Task<CourseDto> GetByIdAsync(string id, bool includeUnpublished, CancellationToken cancellationToken = default);
    Task<CourseDto> CreateAsync(UpsertCourseRequest request, string adminUserId, string adminEmail, CancellationToken cancellationToken = default);
    Task<CourseDto> UpdateAsync(string id, UpsertCourseRequest request, string adminUserId, string adminEmail, CancellationToken cancellationToken = default);
    Task<CourseDto> UpdateStatusAsync(string id, CourseStatus status, string adminUserId, string adminEmail, CancellationToken cancellationToken = default);
    Task DeleteAsync(string id, string adminUserId, string adminEmail, CancellationToken cancellationToken = default);
}

public interface IPaymentService
{
    Task<RazorpayOrderResponse> CreateOrderAsync(string teacherId, CreateRazorpayOrderRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PurchaseDto>> VerifyAndCompletePaymentAsync(string teacherId, VerifyRazorpayPaymentRequest request, CancellationToken cancellationToken = default);
    Task ProcessWebhookAsync(string rawBody, string webhookSignature, string eventId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PurchaseDto>> GetPurchasesAsync(string? teacherId, CancellationToken cancellationToken = default);
    Task<PurchaseDto> UpdatePurchaseStatusAsync(string purchaseId, PurchaseStatus status, string adminId, string adminEmail, CancellationToken cancellationToken = default);
}
