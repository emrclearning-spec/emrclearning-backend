using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OULearningHub.Application.DTOs;
using OULearningHub.Application.Interfaces;
using OULearningHub.Domain.Enums;

namespace OULearningHub.Api.Controllers;

[ApiController]
[Route("api/v1/payments")]
public sealed class PaymentsController : ControllerBase
{
    private readonly IPaymentService _payments;

    public PaymentsController(IPaymentService payments) => _payments = payments;

    [HttpPost("razorpay/order")]
    [Authorize(Roles = "Teacher,Student")]
    [EnableRateLimiting("payments")]
    public async Task<ActionResult<RazorpayOrderResponse>> CreateRazorpayOrder(
        [FromBody] CreateRazorpayOrderRequest request,
        CancellationToken ct)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Ok(await _payments.CreateOrderAsync(teacherId, request, ct));
    }

    [HttpPost("razorpay/verify")]
    [Authorize(Roles = "Teacher,Student")]
    [EnableRateLimiting("payments")]
    public async Task<ActionResult<IReadOnlyList<PurchaseDto>>> VerifyRazorpayPayment(
        [FromBody] VerifyRazorpayPaymentRequest request,
        CancellationToken ct)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Ok(await _payments.VerifyAndCompletePaymentAsync(teacherId, request, ct));
    }

    /// <summary>
    /// Razorpay Webhook receiver. Signature verified via raw request body + X-Razorpay-Signature HMAC-SHA256.
    /// </summary>
    [HttpPost("razorpay/webhook")]
    [AllowAnonymous]
    public async Task<IActionResult> RazorpayWebhook(CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var rawBody = await reader.ReadToEndAsync(ct);

        var signature = Request.Headers["X-Razorpay-Signature"].FirstOrDefault() ?? string.Empty;
        var eventId = Request.Headers["X-Razorpay-Event-Id"].FirstOrDefault() ?? Guid.NewGuid().ToString("N");

        await _payments.ProcessWebhookAsync(rawBody, signature, eventId, ct);
        return Ok(new { status = "ok" });
    }

    [HttpGet("my")]
    [Authorize(Roles = "Teacher,Student")]
    public async Task<ActionResult<IReadOnlyList<PurchaseDto>>> GetMyPurchases(CancellationToken ct)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Ok(await _payments.GetPurchasesAsync(teacherId, ct));
    }

    [HttpGet("all")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<IReadOnlyList<PurchaseDto>>> GetAllPurchases(CancellationToken ct)
    {
        return Ok(await _payments.GetPurchasesAsync(null, ct));
    }

    [HttpPatch("{purchaseId}/status")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<PurchaseDto>> UpdateStatus(
        string purchaseId,
        [FromQuery] PurchaseStatus status,
        CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        return Ok(await _payments.UpdatePurchaseStatusAsync(purchaseId, status, adminId, adminEmail, ct));
    }
}
