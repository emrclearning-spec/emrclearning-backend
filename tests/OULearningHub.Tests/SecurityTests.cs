using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using OULearningHub.Application.Common;
using OULearningHub.Domain.Entities;
using OULearningHub.Domain.Enums;
using OULearningHub.Domain.Exceptions;
using OULearningHub.Infrastructure.Payments;
using OULearningHub.Infrastructure.Security;
using OULearningHub.Infrastructure.Storage;
using Xunit;

namespace OULearningHub.Tests;

public sealed class SecurityTests
{
    [Fact]
    public void PasswordHasher_Should_Hash_And_Verify_Correctly()
    {
        var hasher = new Pbkdf2PasswordHasherService();
        var hash = hasher.HashPassword("StrongFacultyPass#2026");

        Assert.NotEqual("StrongFacultyPass#2026", hash);
        Assert.True(hasher.VerifyPassword("StrongFacultyPass#2026", hash));
        Assert.False(hasher.VerifyPassword("WrongPassword", hash));
    }

    [Fact]
    public void JwtTokenService_Should_Emit_Role_And_Subject_Claims()
    {
        var options = Options.Create(new JwtOptions
        {
            Issuer = "https://api.oulearninghub.in",
            Audience = "https://oulearninghub.in",
            SigningKey = "TEST_ONLY_SIGNING_KEY_WITH_AT_LEAST_32_BYTES_1234",
            AccessTokenMinutes = 15
        });
        var jwtService = new JwtTokenService(options);

        var teacher = new User
        {
            Id = "usr-teacher-1",
            Name = "Dr. Kavitha Rao",
            Email = "kavitha.rao@osmania.ac.in",
            Role = UserRole.Teacher
        };

        var (tokenString, _) = jwtService.GenerateAccessToken(teacher);
        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(tokenString);

        Assert.Equal("usr-teacher-1", parsed.Claims.First(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
        Assert.Equal("Teacher", parsed.Claims.First(c => c.Type == ClaimTypes.Role).Value);
    }

    [Fact]
    public void RazorpayGateway_Should_Verify_Hmac_Signatures_TimingSafely()
    {
        const string keySecret = "rzp_test_secret_123456";
        const string webhookSecret = "webhook_secret_987654";
        const string orderId = "order_OU2026001";
        const string paymentId = "pay_OU2026999";

        var gateway = new RazorpayGatewayService(
            new HttpClient(),
            Options.Create(new RazorpayOptions
            {
                KeyId = "rzp_test_key",
                KeySecret = keySecret,
                WebhookSecret = webhookSecret
            }));

        var validSig = ComputeHmac($"{orderId}|{paymentId}", keySecret);
        Assert.True(gateway.VerifyPaymentSignature(orderId, paymentId, validSig));
        Assert.False(gateway.VerifyPaymentSignature(orderId, paymentId, validSig + "0"));

        const string webhookBody = "{\"event\":\"payment.captured\"}";
        var validWebhookSig = ComputeHmac(webhookBody, webhookSecret);
        Assert.True(gateway.VerifyWebhookSignature(webhookBody, validWebhookSig));
        Assert.False(gateway.VerifyWebhookSignature(webhookBody, "deadbeef"));
    }

    [Fact]
    public async Task AzureBlobStorage_Should_Reject_Executable_Extensions()
    {
        var blobService = new AzureBlobStorageService(Options.Create(new AzureBlobOptions()));
        await using var ms = new MemoryStream(Encoding.UTF8.GetBytes("MZ_FAKE_EXE"));

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            blobService.UploadValidatedBlobAsync("materials", ms, "../../evil.exe", "application/octet-stream", ms.Length));

        Assert.Equal("invalid_file_type", ex.Code);
    }

    private static string ComputeHmac(string payload, string secret)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
