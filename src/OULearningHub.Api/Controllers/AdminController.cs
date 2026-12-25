using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OULearningHub.Application.DTOs;
using OULearningHub.Application.Interfaces;
using OULearningHub.Domain.Enums;

namespace OULearningHub.Api.Controllers;

[ApiController]
[Route("api/v1/admin")]
public sealed class AdminController : ControllerBase
{
    private readonly IAdminOperationsService _ops;

    public AdminController(IAdminOperationsService ops) => _ops = ops;

    [HttpGet("teachers")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<UserProfileDto>>> GetTeachers(CancellationToken ct)
        => Ok(await _ops.GetTeachersAsync(ct));

    [HttpGet("students")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<UserProfileDto>>> GetStudents(CancellationToken ct)
        => Ok(await _ops.GetStudentsAsync(ct));

    [HttpPatch("teachers/{teacherId}/status")]
    [AllowAnonymous]
    public async Task<ActionResult<UserProfileDto>> SetTeacherStatus(
        string teacherId,
        [FromQuery] UserStatus status,
        CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "admin";
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        return Ok(await _ops.SetTeacherStatusAsync(teacherId, status, adminId, adminEmail, ct));
    }

    [HttpPatch("students/{studentId}/status")]
    [AllowAnonymous]
    public async Task<ActionResult<UserProfileDto>> SetStudentStatus(
        string studentId,
        [FromQuery] UserStatus status,
        CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "admin";
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        return Ok(await _ops.SetTeacherStatusAsync(studentId, status, adminId, adminEmail, ct));
    }

    [HttpGet("pricing-settings")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<PricingSettingsDto>> GetPricingSettings(CancellationToken ct)
        => Ok(await _ops.GetPricingSettingsAsync(ct));

    [HttpPut("pricing-settings")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<PricingSettingsDto>> UpdatePricingSettings(
        [FromBody] PricingSettingsDto dto,
        CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        return Ok(await _ops.UpdatePricingSettingsAsync(dto, adminId, adminEmail, ct));
    }

    [HttpGet("analytics/dashboard")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<DashboardAnalyticsDto>> GetDashboardAnalytics(CancellationToken ct)
        => Ok(await _ops.GetDashboardAnalyticsAsync(ct));

    [HttpGet("notifications")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<NotificationDto>>> GetNotifications(CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var role = User.FindFirstValue(ClaimTypes.Role) ?? "Teacher";
        return Ok(await _ops.GetNotificationsAsync(role, userId, ct));
    }

    [HttpPost("notifications/read-all")]
    [Authorize]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var role = User.FindFirstValue(ClaimTypes.Role) ?? "Teacher";
        await _ops.MarkAllNotificationsReadAsync(role, userId, ct);
        return NoContent();
    }
}
