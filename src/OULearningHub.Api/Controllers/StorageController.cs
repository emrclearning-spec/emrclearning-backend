using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OULearningHub.Application.DTOs;
using OULearningHub.Application.Interfaces;

namespace OULearningHub.Api.Controllers;

[ApiController]
[Route("api/v1/storage")]
public sealed class StorageController : ControllerBase
{
    private readonly IAzureBlobStorageService _blobStorage;
    private readonly IEnrollmentService _enrollments;
    private readonly IAuditLogger _audit;

    public StorageController(
        IAzureBlobStorageService blobStorage,
        IEnrollmentService enrollments,
        IAuditLogger audit)
    {
        _blobStorage = blobStorage;
        _enrollments = enrollments;
        _audit = audit;
    }

    [HttpPost("upload/{containerKey}")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    [RequestSizeLimit(524_288_000)]
    public async Task<ActionResult<BlobUploadResultDto>> UploadBlob(
        string containerKey,
        IFormFile file,
        CancellationToken ct)
    {
        if (file is null || file.Length <= 0)
        {
            return BadRequest(new { message = "A non-empty file is required." });
        }

        using var stream = file.OpenReadStream();
        var result = await _blobStorage.UploadValidatedBlobAsync(
            containerKey,
            stream,
            file.FileName,
            file.ContentType,
            file.Length,
            ct
        );

        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var adminEmail = User.FindFirstValue(ClaimTypes.Email);
        await _audit.LogAsync("blob.upload", "BlobAsset", result.BlobPath, adminId, adminEmail, "Admin", containerKey, null, ct);
        return Ok(result);
    }

    [HttpGet("sas/{courseId}/{lessonId}")]
    [Authorize]
    public async Task<ActionResult<object>> GetLessonSasUrl(
        string courseId,
        string lessonId,
        CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var role = User.FindFirstValue(ClaimTypes.Role) ?? "Teacher";
        var sasUrl = await _enrollments.GetProtectedContentSasUrlAsync(userId, role, courseId, lessonId, ct);
        return Ok(new { sasUrl });
    }
}
