using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OULearningHub.Application.DTOs;
using OULearningHub.Application.Interfaces;

namespace OULearningHub.Api.Controllers;

[ApiController]
[Route("api/v1/live-sessions")]
public sealed class LiveSessionsController : ControllerBase
{
    private readonly ILiveSessionService _sessions;

    public LiveSessionsController(ILiveSessionService sessions) => _sessions = sessions;

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<LiveSessionDto>>> GetAll(CancellationToken ct)
        => Ok(await _sessions.GetAllAsync(ct));

    [HttpPost]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<LiveSessionDto>> Create([FromBody] CreateLiveSessionRequest request, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        return Ok(await _sessions.CreateAsync(request, adminId, adminEmail, ct));
    }

    [HttpPatch("{id}/status")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<LiveSessionDto>> UpdateStatus(string id, [FromBody] UpdateLiveSessionStatusRequest request, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        return Ok(await _sessions.UpdateStatusAsync(id, request.Status, adminId, adminEmail, ct));
    }

    [HttpPost("{id}/booking")]
    [Authorize(Roles = "Teacher,Student")]
    public async Task<ActionResult<LiveSessionDto>> ToggleBooking(string id, CancellationToken ct)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Ok(await _sessions.ToggleBookingAsync(id, teacherId, ct));
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        await _sessions.DeleteAsync(id, adminId, adminEmail, ct);
        return NoContent();
    }
}
