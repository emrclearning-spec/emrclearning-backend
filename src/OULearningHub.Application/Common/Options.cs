namespace OULearningHub.Application.Common;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}

public sealed class AzureBlobOptions
{
    public const string SectionName = "AzureBlob";
    public string ConnectionString { get; set; } = string.Empty;
    public string ThumbnailsContainer { get; set; } = "course-thumbnails";
    public string VideosContainer { get; set; } = "course-videos";
    public string MaterialsContainer { get; set; } = "course-materials";
    public string OfflinePackagesContainer { get; set; } = "offline-packages";
    public int SasExpirationMinutes { get; set; } = 15;
}

public sealed class RazorpayOptions
{
    public const string SectionName = "Razorpay";
    public string KeyId { get; set; } = string.Empty;
    public string KeySecret { get; set; } = string.Empty;
    public string WebhookSecret { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.razorpay.com/v1/";
}

public sealed class ZohoEmailOptions
{
    public const string SectionName = "ZohoEmail";
    public string ApiUrl { get; set; } = "https://api.zeptomail.in/v1.1/email";
    public string SendMailToken { get; set; } = string.Empty;
    public string SmtpHost { get; set; } = string.Empty;
    public int SmtpPort { get; set; } = 587;
    public string SmtpUser { get; set; } = string.Empty;
    public string SmtpPass { get; set; } = string.Empty;
    public string FromAddress { get; set; } = "noreply@emrc-learning-hub.osmania.ac.in";
    public string FromName { get; set; } = "EMRC Learning Hub";
    public int OtpExpirationMinutes { get; set; } = 10;
    public bool RequireOtpOnRegister { get; set; } = false;
}
