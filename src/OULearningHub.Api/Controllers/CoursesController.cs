using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OULearningHub.Application.DTOs;
using OULearningHub.Application.Interfaces;
using OULearningHub.Domain.Enums;

namespace OULearningHub.Api.Controllers;

[ApiController]
[Route("api/v1/courses")]
public sealed class CoursesController : ControllerBase
{
    private readonly ICourseService _courses;

    public CoursesController(ICourseService courses) => _courses = courses;

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<CourseDto>>> GetAll(
        [FromQuery] string? categoryId,
        [FromQuery] string? q,
        [FromQuery] CourseAudienceRole? audience,
        [FromQuery] bool includeAll = false,
        CancellationToken ct = default)
    {
        var isAdmin = User.IsInRole("Admin") || User.IsInRole("SuperAdmin");
        var publishedOnly = !(includeAll && isAdmin);
        return Ok(await _courses.GetAllAsync(publishedOnly, categoryId, q, audience, ct));
    }

    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<ActionResult<CourseDto>> GetById(string id, CancellationToken ct)
    {
        var isAdmin = User.IsInRole("Admin") || User.IsInRole("SuperAdmin");
        return Ok(await _courses.GetByIdAsync(id, isAdmin, ct));
    }

    [HttpPost]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<CourseDto>> Create([FromBody] UpsertCourseRequest request, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        var created = await _courses.CreateAsync(request, adminId, adminEmail, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<CourseDto>> Update(string id, [FromBody] UpsertCourseRequest request, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        return Ok(await _courses.UpdateAsync(id, request, adminId, adminEmail, ct));
    }

    [HttpPatch("{id}/status")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<CourseDto>> UpdateStatus(string id, [FromBody] UpdateCourseStatusRequest request, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        return Ok(await _courses.UpdateStatusAsync(id, request.Status, adminId, adminEmail, ct));
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        await _courses.DeleteAsync(id, adminId, adminEmail, ct);
        return NoContent();
    }
}
