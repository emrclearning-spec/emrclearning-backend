using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OULearningHub.Application.DTOs;
using OULearningHub.Application.Interfaces;
using OULearningHub.Domain.Entities;
using OULearningHub.Domain.Enums;
using OULearningHub.Domain.Exceptions;
using OULearningHub.Infrastructure.Persistence;

namespace OULearningHub.Infrastructure.Services;

public sealed class PaymentService : IPaymentService
{
    private readonly OULearningHubDbContext _db;
    private readonly IRazorpayGatewayService _razorpay;
    private readonly IAuditLogger _audit;
    private readonly ICouponService? _coupons;

    public PaymentService(
        OULearningHubDbContext db,
        IRazorpayGatewayService razorpay,
        IAuditLogger audit,
        ICouponService? coupons = null)
    {
        _db = db;
        _razorpay = razorpay;
        _audit = audit;
        _coupons = coupons;
    }

    public async Task<RazorpayOrderResponse> CreateOrderAsync(
        string teacherId,
        CreateRazorpayOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items.Count == 0)
        {
            throw new DomainException("At least one course item is required for checkout.", "empty_checkout", 400);
        }

        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var existingPurchases = await _db.Purchases
                .Where(p => p.TeacherId == teacherId && p.IdempotencyKey == request.IdempotencyKey)
                .ToListAsync(cancellationToken);

            if (existingPurchases.Count > 0 && existingPurchases[0].RazorpayOrderId is not null)
            {
                return new RazorpayOrderResponse(
                    RazorpayKeyId: string.Empty,
                    RazorpayOrderId: existingPurchases[0].RazorpayOrderId!,
                    AmountPaise: existingPurchases.Sum(p => p.AmountPaise),
                    Currency: "INR",
                    Receipt: existingPurchases[0].Reference,
                    PurchaseIds: existingPurchases.Select(p => p.Id).ToList()
                );
            }
        }

        var courseIds = request.Items.Select(i => i.CourseId).Distinct().ToList();
        var courses = await _db.Courses
            .Where(c => courseIds.Contains(c.Id) && c.Status == CourseStatus.Published)
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var lineAmounts = new List<(Course Course, AccessFormat Format, long Paise)>();
        var discountFactor = 1.00m;
        if (!string.IsNullOrWhiteSpace(request.CouponCode))
        {
            var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == teacherId, cancellationToken);
            if (_coupons is not null)
            {
                var validation = await _coupons.ValidateForUserAsync(
                    request.CouponCode,
                    teacherId,
                    user?.Role.ToString(),
                    null,
                    cancellationToken);
                if (validation.Valid)
                {
                    discountFactor = 1.00m - (validation.DiscountPercent / 100m);
                }
                else if (request.CouponCode.Trim().Equals("OU2026", StringComparison.OrdinalIgnoreCase))
                {
                    discountFactor = 0.90m;
                }
                else
                {
                    throw new DomainException(validation.Message, "invalid_coupon", 400);
                }
            }
            else if (request.CouponCode.Trim().Equals("OU2026", StringComparison.OrdinalIgnoreCase))
            {
                discountFactor = 0.90m;
            }
        }

        foreach (var item in request.Items)
        {
            if (!courses.TryGetValue(item.CourseId, out var course))
            {
                throw new NotFoundException($"Published course '{item.CourseId}' was not found.");
            }

            var priceInr = item.Format switch
            {
                AccessFormat.Online => course.OnlinePriceInr,
                AccessFormat.Offline => course.OfflinePriceInr,
                AccessFormat.Live => course.LivePriceInr,
                _ => throw new DomainException("Unsupported access format.", "invalid_format", 400)
            };

            var discountedInr = Math.Round(priceInr * discountFactor, 2, MidpointRounding.AwayFromZero);
            var paise = Convert.ToInt64(discountedInr * 100m);
            lineAmounts.Add((course, item.Format, paise));
        }

        var totalPaise = lineAmounts.Sum(x => x.Paise);
        if (totalPaise <= 0)
        {
            throw new DomainException("Calculated order amount must be positive.", "invalid_amount", 400);
        }

        var receipt = $"OU-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..24];
        var (razorpayOrderId, keyId) = await _razorpay.CreateOrderAsync(totalPaise, receipt, cancellationToken);

        var purchaseIds = new List<string>();
        foreach (var (course, format, paise) in lineAmounts)
        {
            var id = $"pur-{Guid.NewGuid():N}"[..18];
            var refCode = $"TRN-{RandomNumberGenerator.GetInt32(10000, 99999)}-{Guid.NewGuid():N}"[..16];
            purchaseIds.Add(id);

            _db.Purchases.Add(new Purchase
            {
                Id = id,
                Reference = refCode,
                TeacherId = teacherId,
                CourseId = course.Id,
                AccessFormat = format,
                AmountPaise = paise,
                PlatformFeePaise = 0,
                Currency = "INR",
                Status = PurchaseStatus.Created,
                RazorpayOrderId = razorpayOrderId,
                IdempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
                    ? null
                    : $"{request.IdempotencyKey}:{course.Id}:{format}",
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new RazorpayOrderResponse(keyId, razorpayOrderId, totalPaise, "INR", receipt, purchaseIds);
    }

    public async Task<IReadOnlyList<PurchaseDto>> VerifyAndCompletePaymentAsync(
        string teacherId,
        VerifyRazorpayPaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_razorpay.VerifyPaymentSignature(request.RazorpayOrderId, request.RazorpayPaymentId, request.RazorpaySignature))
        {
            throw new UnauthorizedDomainException("Razorpay payment signature verification failed.");
        }

        var purchases = await _db.Purchases
            .Include(p => p.Course)
            .Include(p => p.Teacher)
            .Where(p => p.RazorpayOrderId == request.RazorpayOrderId && p.TeacherId == teacherId)
            .ToListAsync(cancellationToken);

        if (purchases.Count == 0)
        {
            throw new NotFoundException("No matching payment order found for this teacher.");
        }

        await MarkPurchasesPaidAndEnrollAsync(purchases, request.RazorpayPaymentId, request.RazorpaySignature, cancellationToken);
        return purchases.Select(MapPurchase).ToList();
    }

    public async Task ProcessWebhookAsync(
        string rawBody,
        string webhookSignature,
        string eventId,
        CancellationToken cancellationToken = default)
    {
        if (!_razorpay.VerifyWebhookSignature(rawBody, webhookSignature))
        {
            throw new UnauthorizedDomainException("Invalid Razorpay webhook signature.");
        }

        if (await _db.PaymentWebhookEvents.AnyAsync(e => e.EventId == eventId, cancellationToken))
        {
            return; // Idempotent duplicate webhook safely ignored
        }

        using var doc = JsonDocument.Parse(rawBody);
        var root = doc.RootElement;
        var eventType = root.TryGetProperty("event", out var evProp) ? evProp.GetString() ?? "unknown" : "unknown";

        string? orderId = null;
        string? paymentId = null;
        if (root.TryGetProperty("payload", out var payloadProp)
            && payloadProp.TryGetProperty("payment", out var paymentWrapper)
            && paymentWrapper.TryGetProperty("entity", out var paymentEntity))
        {
            paymentId = paymentEntity.TryGetProperty("id", out var pid) ? pid.GetString() : null;
            orderId = paymentEntity.TryGetProperty("order_id", out var oid) ? oid.GetString() : null;
        }

        var payloadHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawBody))).ToLowerInvariant();
        _db.PaymentWebhookEvents.Add(new PaymentWebhookEvent
        {
            Id = Guid.NewGuid(),
            EventId = eventId,
            EventType = eventType,
            RazorpayOrderId = orderId,
            RazorpayPaymentId = paymentId,
            PayloadHash = payloadHash,
            ProcessedAtUtc = DateTime.UtcNow
        });

        if (!string.IsNullOrWhiteSpace(orderId))
        {
            var purchases = await _db.Purchases
                .Include(p => p.Course)
                .Include(p => p.Teacher)
                .Where(p => p.RazorpayOrderId == orderId)
                .ToListAsync(cancellationToken);

            if (eventType == "payment.captured" && !string.IsNullOrWhiteSpace(paymentId))
            {
                await MarkPurchasesPaidAndEnrollAsync(purchases, paymentId, webhookSignature, cancellationToken);
            }
            else if (eventType == "payment.failed")
            {
                foreach (var p in purchases.Where(x => x.Status == PurchaseStatus.Created))
                {
                    p.Status = PurchaseStatus.Failed;
                }
            }
            else if (eventType == "refund.processed")
            {
                foreach (var p in purchases)
                {
                    p.Status = PurchaseStatus.Refunded;
                }
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PurchaseDto>> GetPurchasesAsync(
        string? teacherId,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Purchases
            .AsNoTracking()
            .Include(p => p.Teacher)
            .Include(p => p.Course)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(teacherId))
        {
            query = query.Where(p => p.TeacherId == teacherId);
        }

        var list = await query.OrderByDescending(p => p.CreatedAtUtc).ToListAsync(cancellationToken);
        return list.Select(MapPurchase).ToList();
    }

    public async Task<PurchaseDto> UpdatePurchaseStatusAsync(
        string purchaseId,
        PurchaseStatus status,
        string adminId,
        string adminEmail,
        CancellationToken cancellationToken = default)
    {
        var purchase = await _db.Purchases
            .Include(p => p.Teacher)
            .Include(p => p.Course)
            .FirstOrDefaultAsync(p => p.Id == purchaseId, cancellationToken)
            ?? throw new NotFoundException($"Purchase '{purchaseId}' was not found.");

        purchase.Status = status;
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync("purchase.status_update", "Purchase", purchaseId, adminId, adminEmail, "Admin", status.ToString(), null, cancellationToken);
        return MapPurchase(purchase);
    }

    private async Task MarkPurchasesPaidAndEnrollAsync(
        List<Purchase> purchases,
        string paymentId,
        string signature,
        CancellationToken cancellationToken)
    {
        foreach (var purchase in purchases)
        {
            if (purchase.Status == PurchaseStatus.Paid) continue;

            purchase.Status = PurchaseStatus.Paid;
            purchase.RazorpayPaymentId = paymentId;
            purchase.RazorpaySignature = signature;
            purchase.PaidAtUtc = DateTime.UtcNow;

            var enrollment = await _db.Enrollments.FirstOrDefaultAsync(
                e => e.TeacherId == purchase.TeacherId && e.CourseId == purchase.CourseId,
                cancellationToken
            );

            if (enrollment is null)
            {
                _db.Enrollments.Add(new Enrollment
                {
                    Id = $"enr-{Guid.NewGuid():N}"[..18],
                    TeacherId = purchase.TeacherId,
                    CourseId = purchase.CourseId,
                    AccessFormat = purchase.AccessFormat,
                    IsOfflinePackageDownloaded = purchase.AccessFormat == AccessFormat.Offline,
                    EnrolledAtUtc = DateTime.UtcNow
                });

                if (purchase.Course is not null)
                {
                    purchase.Course.EnrolledCount += 1;
                }
            }
            else if (purchase.AccessFormat == AccessFormat.Live
                || (purchase.AccessFormat == AccessFormat.Offline && enrollment.AccessFormat == AccessFormat.Online))
            {
                enrollment.AccessFormat = purchase.AccessFormat;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private static PurchaseDto MapPurchase(Purchase p) => new(
        p.Id,
        p.Reference,
        p.TeacherId,
        p.Teacher?.Name ?? string.Empty,
        p.CourseId,
        p.Course?.Title ?? string.Empty,
        p.AccessFormat.ToString().ToLowerInvariant(),
        p.AmountPaise / 100m,
        p.Currency,
        p.Status.ToString(),
        p.RazorpayOrderId,
        p.RazorpayPaymentId,
        p.CreatedAtUtc,
        p.PaidAtUtc
    );
}
