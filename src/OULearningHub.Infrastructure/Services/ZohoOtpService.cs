using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using OULearningHub.Application.Common;
using OULearningHub.Application.Interfaces;
using OULearningHub.Domain.Entities;
using OULearningHub.Domain.Exceptions;
using OULearningHub.Infrastructure.Persistence;

namespace OULearningHub.Infrastructure.Services;

public sealed class ZohoOtpService : IZohoOtpService
{
    private const int MaxOtpAttempts = 5;
    private readonly OULearningHubDbContext _db;
    private readonly HttpClient _http;
    private readonly ZohoEmailOptions _options;
    private readonly ILogger<ZohoOtpService> _logger;

    public ZohoOtpService(
        OULearningHubDbContext db,
        HttpClient http,
        IOptions<ZohoEmailOptions> options,
        ILogger<ZohoOtpService> logger)
    {
        _db = db;
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<(DateTime ExpiresAtUtc, string? DevPreviewOtp)> SendOtpAsync(
        string email,
        string? name,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var rawOtp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        var otpHash = HashOtp(normalizedEmail, rawOtp);
        var expiresAt = DateTime.UtcNow.AddMinutes(Math.Clamp(_options.OtpExpirationMinutes, 3, 30));

        var record = new EmailOtpVerification
        {
            Id = $"otp-{Guid.NewGuid():N}"[..16],
            Email = normalizedEmail,
            OtpHash = otpHash,
            ExpiresAtUtc = expiresAt,
            AttemptCount = 0,
            IsVerified = false,
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.EmailOtpVerifications.Add(record);
        await _db.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(_options.SendMailToken))
        {
            await SendViaZohoApiAsync(
                normalizedEmail,
                name ?? "Learner",
                "EMRC Learning Hub — Email Verification OTP",
                $"<div style='font-family:Inter,sans-serif;padding:24px'><h2>EMRC Learning Hub Verification</h2><p>Hello {WebUtility.HtmlEncode(name ?? "Learner")},</p><p>Your one-time email verification code is:</p><p style='font-size:28px;font-weight:700;letter-spacing:4px;color:#0F4C81'>{rawOtp}</p><p>This code expires in {_options.OtpExpirationMinutes} minutes. Never share it with anyone.</p></div>",
                cancellationToken);
            return (expiresAt, null);
        }

        if (!string.IsNullOrWhiteSpace(_options.SmtpHost)
            && !string.IsNullOrWhiteSpace(_options.SmtpUser)
            && !string.IsNullOrWhiteSpace(_options.SmtpPass))
        {
            await SendViaSmtpAsync(
                normalizedEmail,
                name ?? "Learner",
                "EMRC Learning Hub — Email Verification OTP",
                $"<div style='font-family:Inter,sans-serif;padding:24px'><h2>EMRC Learning Hub Verification</h2><p>Hello {WebUtility.HtmlEncode(name ?? "Learner")},</p><p>Your verification code is <strong style='font-size:24px;color:#0F4C81'>{rawOtp}</strong>.</p><p>Valid for {_options.OtpExpirationMinutes} minutes.</p></div>",
                cancellationToken);
            return (expiresAt, null);
        }

        _logger.LogInformation(
            "No external email provider configured; returning instant OTP preview for {Email}.",
            normalizedEmail);

        return (expiresAt, rawOtp);
    }

    public async Task<bool> VerifyOtpAsync(
        string email,
        string otpCode,
        bool markConsumed,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var trimmedOtp = otpCode.Trim();
        if (string.IsNullOrWhiteSpace(trimmedOtp)) return false;

        var record = await _db.EmailOtpVerifications
            .Where(o => o.Email == normalizedEmail && o.ConsumedAtUtc == null)
            .OrderByDescending(o => o.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (record is null || record.ExpiresAtUtc < DateTime.UtcNow)
        {
            throw new DomainException("OTP has expired or was not requested. Please request a new code.", "otp_expired", 400);
        }

        if (record.AttemptCount >= MaxOtpAttempts)
        {
            throw new ForbiddenDomainException("Too many invalid OTP attempts. Please request a new OTP.");
        }

        var expectedHash = HashOtp(normalizedEmail, trimmedOtp);
        var match = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(record.OtpHash),
            Encoding.UTF8.GetBytes(expectedHash));

        if (!match)
        {
            record.AttemptCount++;
            await _db.SaveChangesAsync(cancellationToken);
            throw new DomainException("Invalid verification OTP.", "invalid_otp", 400);
        }

        record.IsVerified = true;
        if (markConsumed)
        {
            record.ConsumedAtUtc = DateTime.UtcNow;
        }
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> SendCredentialsEmailAsync(
        string email,
        string name,
        string role,
        string temporaryPassword,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var subject = "EMRC Learning Hub — Your Account Credentials";
        var htmlBody =
            $"<div style='font-family:Inter,sans-serif;padding:24px;max-width:560px'>" +
            $"<h2 style='color:#0F4C81'>Welcome to EMRC Learning Hub</h2>" +
            $"<p>Hello {WebUtility.HtmlEncode(name)},</p>" +
            $"<p>An administrator has created your <strong>{WebUtility.HtmlEncode(role)}</strong> account.</p>" +
            $"<div style='background:#f8fafc;border:1px solid #e2e8f0;border-radius:8px;padding:16px;margin:16px 0'>" +
            $"<p style='margin:4px 0'><strong>Email:</strong> {WebUtility.HtmlEncode(normalizedEmail)}</p>" +
            $"<p style='margin:4px 0'><strong>Temporary Password:</strong> <code style='font-size:15px;font-weight:700;color:#0F4C81'>{WebUtility.HtmlEncode(temporaryPassword)}</code></p>" +
            $"</div>" +
            $"<p>Please sign in and update your password from your profile settings.</p>" +
            $"</div>";

        return await TrySendHtmlEmailAsync(normalizedEmail, name, subject, htmlBody, "credentials email", cancellationToken);
    }

    public async Task<bool> SendRegistrationConfirmationEmailAsync(
        string email,
        string name,
        string role,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var portalLabel = string.Equals(role, "Student", StringComparison.OrdinalIgnoreCase)
            ? "Student Portal"
            : "Teacher Portal";
        var subject = "EMRC Learning Hub — Registration Confirmed";
        var htmlBody =
            $"<div style='font-family:Inter,sans-serif;padding:24px;max-width:560px'>" +
            $"<h2 style='color:#0F4C81'>Welcome to EMRC Learning Hub!</h2>" +
            $"<p>Hello {WebUtility.HtmlEncode(name)},</p>" +
            $"<p>Your <strong>{WebUtility.HtmlEncode(role)}</strong> account has been successfully registered and verified.</p>" +
            $"<div style='background:#f8fafc;border:1px solid #e2e8f0;border-radius:8px;padding:16px;margin:16px 0'>" +
            $"<p style='margin:4px 0'><strong>Registered Email:</strong> {WebUtility.HtmlEncode(normalizedEmail)}</p>" +
            $"<p style='margin:4px 0'><strong>Portal:</strong> {portalLabel}</p>" +
            $"</div>" +
            $"<p>You can now sign in to explore accredited courses, live sessions, and learning tracks.</p>" +
            $"<p style='color:#64748b;font-size:13px;margin-top:20px'>EMRC Learning Hub · Osmania University</p>" +
            $"</div>";

        return await TrySendHtmlEmailAsync(normalizedEmail, name, subject, htmlBody, "registration confirmation email", cancellationToken);
    }

    public async Task<bool> SendCouponEmailAsync(
        string email,
        string name,
        string code,
        string title,
        int discountPercent,
        string audienceLabel,
        DateTime? expiresAtUtc,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var expiryText = expiresAtUtc.HasValue
            ? $"Valid until {expiresAtUtc.Value:dd MMM yyyy}"
            : "Limited-time offer";
        var subject = $"EMRC Learning Hub — {discountPercent}% Off ({code})";
        var htmlBody =
            $"<div style='font-family:Inter,sans-serif;padding:24px;max-width:560px'>" +
            $"<h2 style='color:#0F4C81'>{WebUtility.HtmlEncode(title)}</h2>" +
            $"<p>Hello {WebUtility.HtmlEncode(name)},</p>" +
            $"<p>You have received an exclusive <strong>{discountPercent}% discount</strong> for <strong>{WebUtility.HtmlEncode(audienceLabel)}</strong> on EMRC Learning Hub.</p>" +
            $"<div style='background:#f8fafc;border:1px dashed #0F4C81;border-radius:8px;padding:16px;margin:16px 0;text-align:center'>" +
            $"<p style='margin:0 0 6px;font-size:12px;color:#64748b;text-transform:uppercase;letter-spacing:1px'>Use Promo Code at Checkout</p>" +
            $"<p style='margin:0;font-size:24px;font-weight:700;letter-spacing:3px;color:#0F4C81'>{WebUtility.HtmlEncode(code)}</p>" +
            $"<p style='margin:8px 0 0;font-size:12px;color:#64748b'>{expiryText}</p>" +
            $"</div>" +
            $"<p>Apply this code in your cart before completing payment.</p>" +
            $"</div>";

        return await TrySendHtmlEmailAsync(normalizedEmail, name, subject, htmlBody, "coupon email", cancellationToken);
    }

    private async Task<bool> TrySendHtmlEmailAsync(
        string normalizedEmail,
        string name,
        string subject,
        string htmlBody,
        string emailKind,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(_options.SendMailToken))
            {
                await SendViaZohoApiAsync(normalizedEmail, name, subject, htmlBody, cancellationToken);
                return true;
            }

            if (!string.IsNullOrWhiteSpace(_options.SmtpHost)
                && !string.IsNullOrWhiteSpace(_options.SmtpUser)
                && !string.IsNullOrWhiteSpace(_options.SmtpPass))
            {
                await SendViaSmtpAsync(normalizedEmail, name, subject, htmlBody, cancellationToken);
                return true;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to deliver {EmailKind} to {Email}.", emailKind, normalizedEmail);
            return false;
        }

        _logger.LogInformation("No email provider configured; skipping {EmailKind} delivery for {Email}.", emailKind, normalizedEmail);
        return false;
    }

    private async Task SendViaZohoApiAsync(string toEmail, string toName, string subject, string htmlBody, CancellationToken ct)
    {
        var payload = new
        {
            from = new { address = _options.FromAddress, name = _options.FromName },
            to = new[]
            {
                new { email_address = new { address = toEmail, name = toName } }
            },
            subject,
            htmlbody = htmlBody
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, _options.ApiUrl);
        req.Headers.TryAddWithoutValidation("Authorization", $"Zoho-enczapikey {_options.SendMailToken}");
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var resp = await _http.SendAsync(req, ct);
        if (!resp.IsSuccessStatusCode)
        {
            var body = await resp.Content.ReadAsStringAsync(ct);
            _logger.LogError("Zoho Mail API returned {Status}: {Body}", resp.StatusCode, body);
            throw new DomainException("Unable to send email via Zoho.", "email_delivery_failed", 502);
        }
    }

    private async Task SendViaSmtpAsync(string toEmail, string toName, string subject, string htmlBody, CancellationToken ct)
    {
        var fromAddress = string.IsNullOrWhiteSpace(_options.FromAddress)
            || _options.SmtpHost.Contains("gmail.com", StringComparison.OrdinalIgnoreCase)
            ? _options.SmtpUser
            : _options.FromAddress;

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_options.FromName, fromAddress));
        message.To.Add(new MailboxAddress(toName, toEmail));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

        var socketOptions = _options.SmtpPort == 465
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;

        var smtpPass = _options.SmtpPass.Replace(" ", string.Empty).Trim();

        try
        {
            using var client = new SmtpClient { Timeout = 15000 };
            await client.ConnectAsync(_options.SmtpHost, _options.SmtpPort, socketOptions, ct);
            await client.AuthenticateAsync(_options.SmtpUser.Trim(), smtpPass, ct);
            await client.SendAsync(message, ct);
            await client.DisconnectAsync(true, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "SMTP email delivery failed via {Host}:{Port} for {ToEmail}.", _options.SmtpHost, _options.SmtpPort, toEmail);
            throw new DomainException("Unable to send email via SMTP. Please verify SMTP settings.", "email_delivery_failed", 502);
        }
    }

    private static string HashOtp(string email, string otp)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{email}:{otp}"));
        return Convert.ToHexString(bytes);
    }
}
