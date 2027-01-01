using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OULearningHub.Application.DTOs;

namespace OULearningHub.Api.Controllers;

[ApiController]
[Route("api/v1/coupons")]
public sealed class CouponsController : ControllerBase
{
    private readonly ICouponService _coupons;

    public CouponsController(ICouponService coupons) => _coupons = coupons;

    [HttpGet("portal")]
    [AllowAnonymous]
    public async Task<ActionResult<CouponDto?>> GetPortalBanner([FromQuery] string audience = "teacher", CancellationToken ct = default)
        => Ok(await _coupons.GetPortalBannerAsync(audience, ct));

    [HttpGet("my")]
    [Authorize(Roles = "Teacher,Student")]
    public async Task<ActionResult<IReadOnlyList<CouponDto>>> GetMyCoupons(CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var role = User.FindFirstValue(ClaimTypes.Role) ?? "Teacher";
        return Ok(await _coupons.GetMyCouponsAsync(userId, role, ct));
    }

    [HttpPost("validate")]
    [AllowAnonymous]
    public async Task<ActionResult<CouponValidationResultDto>> Validate([FromBody] ValidateCouponRequest request, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var role = User.FindFirstValue(ClaimTypes.Role);
        return Ok(await _coupons.ValidateForUserAsync(request.Code, userId, role, request.Audience, ct));
    }

    [HttpGet]
    [Authorize(Roles = "Admin,SuperAdmin,ContentManager")]
    public async Task<ActionResult<IReadOnlyList<CouponDto>>> GetAll(CancellationToken ct)
        => Ok(await _coupons.GetAllAsync(ct));

    [HttpPost]
    [Authorize(Roles = "Admin,SuperAdmin,ContentManager")]
    public async Task<ActionResult<CouponDto>> Create([FromBody] UpsertCouponRequest request, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin@emrc";
        return Ok(await _coupons.CreateAsync(request, adminId, adminEmail, ct));
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin,SuperAdmin,ContentManager")]
    public async Task<ActionResult<CouponDto>> Update(string id, [FromBody] UpsertCouponRequest request, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin@emrc";
        return Ok(await _coupons.UpdateAsync(id, request, adminId, adminEmail, ct));
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin,SuperAdmin,ContentManager")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin@emrc";
        await _coupons.DeleteAsync(id, adminId, adminEmail, ct);
        return NoContent();
    }

    [HttpPost("{id}/send")]
    [Authorize(Roles = "Admin,SuperAdmin,ContentManager")]
    public async Task<ActionResult<SendCouponResultDto>> Send(string id, [FromBody] SendCouponRequest request, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin@emrc";
        return Ok(await _coupons.SendCouponAsync(id, request, adminId, adminEmail, ct));
    }
}
