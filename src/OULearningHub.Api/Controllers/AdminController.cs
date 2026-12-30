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
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<IReadOnlyList<UserProfileDto>>> GetTeachers(CancellationToken ct)
        => Ok(await _ops.GetTeachersAsync(ct));

    [HttpGet("trainers")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<StaffTrainerDto>>> GetStaffTrainers(CancellationToken ct)
        => Ok(await _ops.GetStaffTrainersAsync(ct));

    [HttpGet("students")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<IReadOnlyList<StudentDirectoryDto>>> GetStudents(CancellationToken ct)
        => Ok(await _ops.GetStudentsAsync(ct));

    [HttpPatch("teachers/{teacherId}/status")]
    [Authorize(Roles = "Admin,SuperAdmin")]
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
    [Authorize(Roles = "Admin,SuperAdmin")]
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
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<PricingSettingsDto>> GetPricingSettings(CancellationToken ct)
        => Ok(await _ops.GetPricingSettingsAsync(ct));

    [HttpPut("pricing-settings")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<PricingSettingsDto>> UpdatePricingSettings(
        [FromBody] PricingSettingsDto dto,
        CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        return Ok(await _ops.UpdatePricingSettingsAsync(dto, adminId, adminEmail, ct));
    }

    [HttpGet("analytics/dashboard")]
    [AllowAnonymous]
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

    [HttpPatch("users/{userId}/role")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<UserProfileDto>> SetUserRole(string userId, [FromQuery] UserRole role, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        return Ok(await _ops.SetUserRoleAsync(userId, role, adminId, adminEmail, User.IsInRole("SuperAdmin"), ct));
    }

    [HttpPost("users")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<AdminCreateUserResultDto>> CreateUser([FromBody] AdminCreateUserRequest request, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        return Ok(await _ops.CreateUserAsync(request, adminId, adminEmail, User.IsInRole("SuperAdmin"), ct));
    }

    [HttpGet("announcements")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<AnnouncementDto>>> GetAnnouncements([FromQuery] string? audience, CancellationToken ct)
        => Ok(await _ops.GetAnnouncementsAsync(audience, ct));

    [HttpPost("announcements")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<AnnouncementDto>> CreateAnnouncement([FromBody] CreateAnnouncementRequest request, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        return Ok(await _ops.CreateAnnouncementAsync(request, adminId, adminEmail, ct));
    }

    [HttpPatch("announcements/{id}/toggle")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<AnnouncementDto>> ToggleAnnouncement(string id, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        return Ok(await _ops.ToggleAnnouncementAsync(id, adminId, adminEmail, ct));
    }

    [HttpDelete("announcements/{id}")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<IActionResult> DeleteAnnouncement(string id, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        await _ops.DeleteAnnouncementAsync(id, adminId, adminEmail, ct);
        return NoContent();
    }
}
