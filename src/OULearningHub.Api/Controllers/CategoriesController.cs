using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OULearningHub.Application.Interfaces;

namespace OULearningHub.Api.Controllers;

[ApiController]
[Route("api/v1/categories")]
public sealed class CategoriesController : ControllerBase
{
    private readonly ICategoryService _categories;

    public CategoriesController(ICategoryService categories) => _categories = categories;

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> GetAll(CancellationToken ct)
        => Ok(await _categories.GetAllAsync(ct));

    [HttpPost]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<CategoryDto>> Create([FromBody] UpsertCategoryRequest request, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "admin";
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        return Ok(await _categories.CreateAsync(request, adminId, adminEmail, ct));
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<ActionResult<CategoryDto>> Update(string id, [FromBody] UpsertCategoryRequest request, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "admin";
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        return Ok(await _categories.UpdateAsync(id, request, adminId, adminEmail, ct));
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "admin";
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        await _categories.DeleteAsync(id, adminId, adminEmail, ct);
        return NoContent();
    }
}
