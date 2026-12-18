using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OULearningHub.Application.Common;
using OULearningHub.Application.Interfaces;
using OULearningHub.Domain.Exceptions;

namespace OULearningHub.Infrastructure.Payments;

/// <summary>
/// Razorpay Orders API client + constant-time HMAC-SHA256 payment and webhook signature verification.
/// </summary>
public sealed class RazorpayGatewayService : IRazorpayGatewayService
{
    private readonly HttpClient _httpClient;
    private readonly RazorpayOptions _options;

    public RazorpayGatewayService(HttpClient httpClient, IOptions<RazorpayOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<(string OrderId, string KeyId)> CreateOrderAsync(
        long amountPaise,
        string receipt,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.KeyId) || string.IsNullOrWhiteSpace(_options.KeySecret))
        {
            throw new DomainException("Razorpay API credentials are not configured.", "payment_not_configured", 503);
        }

        var credentials = Convert.ToBase64String(
            Encoding.ASCII.GetBytes($"{_options.KeyId}:{_options.KeySecret}")
        );

        using var request = new HttpRequestMessage(HttpMethod.Post, "orders");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        request.Content = JsonContent.Create(new
        {
            amount = amountPaise,
            currency = "INR",
            receipt,
            payment_capture = 1
        });

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var json = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new DomainException("Failed to create Razorpay payment order.", "razorpay_order_failed", 502);
        }

        using var doc = JsonDocument.Parse(json);
        var orderId = doc.RootElement.GetProperty("id").GetString()
            ?? throw new DomainException("Invalid Razorpay order response.", "razorpay_invalid_response", 502);

        return (orderId, _options.KeyId);
    }

    public bool VerifyPaymentSignature(string razorpayOrderId, string razorpayPaymentId, string signature)
    {
        if (string.IsNullOrWhiteSpace(_options.KeySecret)
            || string.IsNullOrWhiteSpace(razorpayOrderId)
            || string.IsNullOrWhiteSpace(razorpayPaymentId)
            || string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        var payload = $"{razorpayOrderId}|{razorpayPaymentId}";
        return ConstantTimeHmacEquals(payload, _options.KeySecret, signature);
    }

    public bool VerifyWebhookSignature(string rawPayload, string razorpayWebhookSignature)
    {
        if (string.IsNullOrWhiteSpace(_options.WebhookSecret)
            || string.IsNullOrWhiteSpace(rawPayload)
            || string.IsNullOrWhiteSpace(razorpayWebhookSignature))
        {
            return false;
        }

        return ConstantTimeHmacEquals(rawPayload, _options.WebhookSecret, razorpayWebhookSignature);
    }

    private static bool ConstantTimeHmacEquals(string payload, string secret, string providedHexSignature)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var dataBytes = Encoding.UTF8.GetBytes(payload);
        var computedHash = HMACSHA256.HashData(keyBytes, dataBytes);
        var expectedHex = Convert.ToHexString(computedHash).ToLowerInvariant();

        var expectedBytes = Encoding.UTF8.GetBytes(expectedHex);
        var providedBytes = Encoding.UTF8.GetBytes(providedHexSignature.Trim().ToLowerInvariant());

        return expectedBytes.Length == providedBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }
}
