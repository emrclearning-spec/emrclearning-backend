using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OULearningHub.Application.DTOs;
using OULearningHub.Application.Interfaces;
using OULearningHub.Domain.Entities;
using OULearningHub.Domain.Enums;
using OULearningHub.Domain.Exceptions;
using OULearningHub.Infrastructure.Persistence;

namespace OULearningHub.Infrastructure.Services;

public sealed class CourseService : ICourseService
{
    private readonly OULearningHubDbContext _db;
    private readonly IAuditLogger _audit;
    private readonly IAzureBlobStorageService? _blobStorage;

    public CourseService(OULearningHubDbContext db, IAuditLogger audit, IAzureBlobStorageService? blobStorage = null)
    {
        _db = db;
        _audit = audit;
        _blobStorage = blobStorage;
    }

    public async Task<IReadOnlyList<CourseDto>> GetAllAsync(
        bool publishedOnly,
        string? categoryId,
        string? search,
        CourseAudienceRole? audienceRole = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Courses
            .AsNoTracking()
            .Include(c => c.Category)
            .Include(c => c.Modules.OrderBy(m => m.SortOrder))
                .ThenInclude(m => m.Lessons.OrderBy(l => l.SortOrder))
                    .ThenInclude(l => l.QuizQuestions.OrderBy(q => q.SortOrder))
            .Include(c => c.Materials)
            .AsQueryable();

        if (publishedOnly)
        {
            query = query.Where(c => c.Status == CourseStatus.Published);
        }

        if (audienceRole is not null)
        {
            query = audienceRole.Value switch
            {
                CourseAudienceRole.Teacher => query.Where(c => c.TargetAudienceRole == CourseAudienceRole.Teacher || c.TargetAudienceRole == CourseAudienceRole.Both),
                CourseAudienceRole.Student => query.Where(c => c.TargetAudienceRole == CourseAudienceRole.Student || c.TargetAudienceRole == CourseAudienceRole.Both),
                CourseAudienceRole.Both => query.Where(c => c.TargetAudienceRole == CourseAudienceRole.Both),
                _ => query
            };
        }

        if (!string.IsNullOrWhiteSpace(categoryId) && !categoryId.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(c => c.CategoryId == categoryId);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(c =>
                c.Title.ToLower().Contains(term)
                || c.Subtitle.ToLower().Contains(term)
                || c.TrainerName.ToLower().Contains(term));
        }

        var list = await query.OrderByDescending(c => c.UpdatedAtUtc).ToListAsync(cancellationToken);
        return list.Select(MapCourse).ToList();
    }

    public async Task<CourseDto> GetByIdAsync(
        string id,
        bool includeUnpublished,
        CancellationToken cancellationToken = default)
    {
        var course = await _db.Courses
            .AsNoTracking()
            .Include(c => c.Category)
            .Include(c => c.Modules.OrderBy(m => m.SortOrder))
                .ThenInclude(m => m.Lessons.OrderBy(l => l.SortOrder))
                    .ThenInclude(l => l.QuizQuestions.OrderBy(q => q.SortOrder))
            .Include(c => c.Materials)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Course '{id}' was not found.");

        if (!includeUnpublished && course.Status != CourseStatus.Published)
        {
            throw new NotFoundException($"Course '{id}' is not available.");
        }

        return MapCourse(course);
    }

    public async Task<CourseDto> CreateAsync(
        UpsertCourseRequest request,
        string adminUserId,
        string adminEmail,
        CancellationToken cancellationToken = default)
    {
        var categoryExists = await _db.Categories.AnyAsync(c => c.Id == request.CategoryId, cancellationToken);
        if (!categoryExists)
        {
            throw new DomainException("Selected category does not exist.", "invalid_category", 400);
        }

        var courseId = $"crs-{Guid.NewGuid():N}"[..16];
        await UploadCourseMediaAsync(request.CourseVideos, "videos", cancellationToken);
        await UploadCourseMediaAsync(request.CourseMaterials, "materials", cancellationToken);
        var totalMins = request.Modules.SelectMany(m => m.Lessons).Sum(l => Math.Max(1, l.DurationMinutes));
        var durationLabel = FormatDuration(totalMins, request.PdHours);

        var thumbnailBlobPath = request.ThumbnailBlobPath;
        var thumbnailUrl = request.ThumbnailUrl.Trim();
        if (thumbnailUrl.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            thumbnailBlobPath = await UploadIfDataUriAsync(thumbnailUrl, "thumbnails", $"{courseId}.jpg", "image/jpeg", cancellationToken);
            thumbnailUrl = string.Empty;
        }

        var course = new Course
        {
            Id = courseId,
            Title = request.Title.Trim(),
            Subtitle = request.Subtitle.Trim(),
            Description = request.Description.Trim(),
            CategoryId = request.CategoryId,
            Subcategory = request.Subcategory.Trim(),
            TrainerName = request.TrainerName.Trim(),
            TrainerTitle = request.TrainerTitle.Trim(),
            TrainerBio = request.TrainerBio.Trim(),
            TrainerAvatarUrl = "https://i.ytimg.com/vi/0QBxWMIfL5g/hqdefault.jpg",
            ThumbnailBlobPath = thumbnailBlobPath,
            ThumbnailUrl = thumbnailUrl,
            PromoVideoBlobPath = request.PromoVideoBlobPath,
            PromoVideoName = request.PromoVideoName.Trim(),
            YoutubePlaylistId = request.YoutubePlaylistId,
            YoutubePlaylistUrl = request.YoutubePlaylistUrl,
            DurationLabel = durationLabel,
            GradeLevel = request.GradeLevel.Trim(),
            Language = request.Language.Trim(),
            Difficulty = request.Difficulty.Trim(),
            PdHours = request.PdHours,
            Status = request.Status,
            TargetAudienceRole = request.TargetAudienceRole,
            TagsCsv = string.Join(',', request.Tags),
            BadgeLabel = request.Status == CourseStatus.Draft ? "Draft" : "Online · Offline · Live",
            BadgeTone = request.Status == CourseStatus.Pending ? "secondary" : "primary",
            OnlinePriceInr = request.Pricing.Online,
            OfflinePriceInr = request.Pricing.Offline,
            LivePriceInr = request.Pricing.Live,
            BasePriceInr = Math.Max(request.Pricing.BasePrice, request.Pricing.Online),
            CouponCode = request.Pricing.CouponCode?.Trim(),
            LearningObjectivesJson = JsonSerializer.Serialize(request.LearningObjectives),
            TargetAudienceJson = JsonSerializer.Serialize(request.TargetAudience),
            CreatedByUserId = adminUserId,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        await PopulateCurriculumAndMaterialsAsync(course, request, cancellationToken);
        _db.Courses.Add(course);
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync("course.create", "Course", course.Id, adminUserId, adminEmail, "Admin", null, null, cancellationToken);
        return await GetByIdAsync(course.Id, true, cancellationToken);
    }

    public async Task<CourseDto> UpdateAsync(
        string id,
        UpsertCourseRequest request,
        string adminUserId,
        string adminEmail,
        CancellationToken cancellationToken = default)
    {
        var course = await _db.Courses
            .Include(c => c.Modules)
                .ThenInclude(m => m.Lessons)
                    .ThenInclude(l => l.QuizQuestions)
            .Include(c => c.Materials)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Course '{id}' was not found.");

        var totalMins = request.Modules.SelectMany(m => m.Lessons).Sum(l => Math.Max(1, l.DurationMinutes));
        course.Title = request.Title.Trim();
        course.Subtitle = request.Subtitle.Trim();
        course.Description = request.Description.Trim();
        course.CategoryId = request.CategoryId;
        course.Subcategory = request.Subcategory.Trim();
        course.TrainerName = request.TrainerName.Trim();
        course.TrainerTitle = request.TrainerTitle.Trim();
        course.TrainerBio = request.TrainerBio.Trim();
        await UploadCourseMediaAsync(request.CourseVideos, "videos", cancellationToken);
        await UploadCourseMediaAsync(request.CourseMaterials, "materials", cancellationToken);

        var thumbnailBlobPath = request.ThumbnailBlobPath;
        var thumbnailUrl = request.ThumbnailUrl.Trim();
        if (thumbnailUrl.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            thumbnailBlobPath = await UploadIfDataUriAsync(thumbnailUrl, "thumbnails", $"{course.Id}.jpg", "image/jpeg", cancellationToken);
            thumbnailUrl = string.Empty;
        }

        course.ThumbnailBlobPath = thumbnailBlobPath;
        course.ThumbnailUrl = thumbnailUrl;
        course.PromoVideoBlobPath = request.PromoVideoBlobPath;
        course.PromoVideoName = request.PromoVideoName.Trim();
        course.YoutubePlaylistId = request.YoutubePlaylistId;
        course.YoutubePlaylistUrl = request.YoutubePlaylistUrl;
        course.DurationLabel = FormatDuration(totalMins, request.PdHours);
        course.GradeLevel = request.GradeLevel.Trim();
        course.Language = request.Language.Trim();
        course.Difficulty = request.Difficulty.Trim();
        course.PdHours = request.PdHours;
        course.Status = request.Status;
        course.TargetAudienceRole = request.TargetAudienceRole;
        course.TagsCsv = string.Join(',', request.Tags);
        course.OnlinePriceInr = request.Pricing.Online;
        course.OfflinePriceInr = request.Pricing.Offline;
        course.LivePriceInr = request.Pricing.Live;
        course.BasePriceInr = Math.Max(request.Pricing.BasePrice, request.Pricing.Online);
        course.CouponCode = request.Pricing.CouponCode?.Trim();
        course.LearningObjectivesJson = JsonSerializer.Serialize(request.LearningObjectives);
        course.TargetAudienceJson = JsonSerializer.Serialize(request.TargetAudience);
        course.UpdatedAtUtc = DateTime.UtcNow;

        _db.CourseModules.RemoveRange(course.Modules);
        _db.CourseMaterials.RemoveRange(course.Materials);
        course.Modules.Clear();
        course.Materials.Clear();

        await PopulateCurriculumAndMaterialsAsync(course, request, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync("course.update", "Course", course.Id, adminUserId, adminEmail, "Admin", null, null, cancellationToken);
        return await GetByIdAsync(course.Id, true, cancellationToken);
    }

    public async Task<CourseDto> UpdateStatusAsync(
        string id,
        CourseStatus status,
        string adminUserId,
        string adminEmail,
        CancellationToken cancellationToken = default)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Course '{id}' was not found.");

        course.Status = status;
        course.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync("course.status_change", "Course", id, adminUserId, adminEmail, "Admin", status.ToString(), null, cancellationToken);
        return await GetByIdAsync(id, true, cancellationToken);
    }

    public async Task DeleteAsync(string id, string adminUserId, string adminEmail, CancellationToken cancellationToken = default)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Course '{id}' was not found.");

        _db.Courses.Remove(course);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("course.delete", "Course", id, adminUserId, adminEmail, "Admin", course.Title, null, cancellationToken);
    }

    private async Task PopulateCurriculumAndMaterialsAsync(Course course, UpsertCourseRequest request, CancellationToken cancellationToken)
    {
        int mIdx = 0;
        foreach (var mod in request.Modules)
        {
            var moduleEntity = new CourseModule
            {
                Id = $"mod-{Guid.NewGuid():N}"[..16],
                CourseId = course.Id,
                Title = mod.Title.Trim(),
                SortOrder = mIdx++
            };

            int lIdx = 0;
            foreach (var les in mod.Lessons)
            {
                var parsedType = Enum.TryParse<LessonType>(les.Type, true, out var lt) ? lt : LessonType.Video;
                var videoBlobPath = await UploadIfDataUriAsync(les.VideoBlobUrl, "videos", $"{les.Title}.mp4", "video/mp4", cancellationToken);
                var pdfBlobPath = await UploadIfDataUriAsync(les.PdfBlobUrl, "materials", $"{les.Title}.pdf", "application/pdf", cancellationToken);

                var lessonEntity = new CourseLesson
                {
                    Id = $"les-{Guid.NewGuid():N}"[..16],
                    ModuleId = moduleEntity.Id,
                    Title = les.Title.Trim(),
                    LessonType = parsedType,
                    DurationLabel = les.Duration.Trim(),
                    DurationMinutes = Math.Max(1, les.DurationMinutes),
                    SortOrder = lIdx++,
                    IsFreePreview = les.IsFreePreview,
                    FileSizeLabel = les.FileSize,
                    Summary = les.Summary,
                    YoutubeVideoId = les.YoutubeVideoId,
                    VideoBlobPath = videoBlobPath,
                    PdfBlobPath = pdfBlobPath,
                    QuizUrl = les.QuizUrl,
                    PassingScorePercent = les.PassingScorePercent
                };

                if (les.QuizQuestions is not null)
                {
                    int qIdx = 0;
                    foreach (var q in les.QuizQuestions)
                    {
                        lessonEntity.QuizQuestions.Add(new QuizQuestion
                        {
                            Id = $"qq-{Guid.NewGuid():N}"[..16],
                            LessonId = lessonEntity.Id,
                            Prompt = q.Prompt.Trim(),
                            OptionsJson = JsonSerializer.Serialize(q.Options),
                            CorrectOptionIndex = Math.Max(0, q.CorrectOptionIndex),
                            Explanation = q.Explanation,
                            SortOrder = qIdx++
                        });
                    }
                }

                moduleEntity.Lessons.Add(lessonEntity);
            }

            course.Modules.Add(moduleEntity);
        }

        foreach (var mat in request.Materials)
        {
            course.Materials.Add(new CourseMaterial
            {
                Id = string.IsNullOrWhiteSpace(mat.Id) ? $"mat-{Guid.NewGuid():N}"[..16] : mat.Id,
                CourseId = course.Id,
                Title = mat.Title.Trim(),
                FileType = mat.FileType.Trim(),
                SizeLabel = mat.Size.Trim(),
                Description = mat.Description.Trim(),
                BlobPath = mat.DownloadUrl
            });
        }
    }

    private static string FormatDuration(int totalMinutes, decimal pdHours)
    {
        if (totalMinutes <= 0) return $"{pdHours:0.#}h 00m";
        var hrs = totalMinutes / 60;
        var mins = totalMinutes % 60;
        return hrs > 0 ? $"{hrs}h {mins:00}m" : $"{mins}m";
    }

    private CourseDto MapCourse(Course c)
    {
        var objectives = JsonSerializer.Deserialize<List<string>>(c.LearningObjectivesJson) ?? [];
        var audience = JsonSerializer.Deserialize<List<string>>(c.TargetAudienceJson) ?? [];
        var tags = c.TagsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var modules = c.Modules.OrderBy(m => m.SortOrder).Select(m => new CourseModuleDto(
            m.Id,
            m.Title,
            m.Lessons.OrderBy(l => l.SortOrder).Select(l => new CourseLessonDto(
                l.Id,
                l.Title,
                l.LessonType.ToString().ToLowerInvariant(),
                l.DurationLabel,
                l.DurationMinutes,
                l.IsFreePreview,
                l.FileSizeLabel,
                l.Summary,
                l.YoutubeVideoId,
                ResolveBlobUrl("videos", l.VideoBlobPath),
                ResolveBlobUrl("materials", l.PdfBlobPath),
                l.QuizUrl,
                l.PassingScorePercent,
                l.QuizQuestions.OrderBy(q => q.SortOrder).Select(q => new QuizQuestionDto(
                    q.Id,
                    q.Prompt,
                    JsonSerializer.Deserialize<List<string>>(q.OptionsJson) ?? [],
                    q.CorrectOptionIndex,
                    q.Explanation
                )).ToList()
            )).ToList()
        )).ToList();

        var materials = c.Materials.Select(mat => new CourseMaterialDto(
            mat.Id,
            mat.Title,
            mat.FileType,
            mat.SizeLabel,
            mat.Description,
            ResolveBlobUrl("materials", mat.BlobPath) ?? string.Empty
        )).ToList();

        return new CourseDto(
            c.Id,
            c.Title,
            c.Subtitle,
            c.Description,
            c.CategoryId,
            c.Category?.Name ?? string.Empty,
            c.Subcategory,
            c.TrainerName,
            c.TrainerTitle,
            c.TrainerBio,
            c.TrainerAvatarUrl,
            c.TrainerTrainedCount,
            string.IsNullOrWhiteSpace(c.ThumbnailBlobPath) ? c.ThumbnailUrl : (ResolveBlobUrl("thumbnails", c.ThumbnailBlobPath) ?? c.ThumbnailUrl),
            c.PromoVideoName,
            c.YoutubePlaylistId,
            c.YoutubePlaylistUrl,
            c.DurationLabel,
            c.Rating,
            c.ReviewCount,
            c.EnrolledCount,
            c.GradeLevel,
            c.Language,
            c.Difficulty,
            c.PdHours,
            c.Status.ToString().ToLowerInvariant(),
            c.TargetAudienceRole.ToString().ToLowerInvariant(),
            tags,
            c.BadgeLabel,
            c.BadgeTone,
            new CoursePricingDto(c.OnlinePriceInr, c.OfflinePriceInr, c.LivePriceInr, c.BasePriceInr, c.CouponCode),
            objectives,
            audience,
            modules,
            materials,
            c.UpdatedAtUtc
        );
    }

    private string? ResolveBlobUrl(string containerKey, string? blobPath)
    {
        if (string.IsNullOrWhiteSpace(blobPath)
            || blobPath.StartsWith("blob:", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        if (blobPath.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || blobPath.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || blobPath.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return blobPath;
        }

        if (_blobStorage is null) return blobPath;

        try
        {
            return _blobStorage.GenerateReadSasUrl(containerKey, blobPath, TimeSpan.FromMinutes(60));
        }
        catch
        {
            return blobPath;
        }
    }

    private async Task<string?> UploadIfDataUriAsync(
        string? value,
        string containerKey,
        string defaultFileName,
        string defaultContentType,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (value.StartsWith("blob:", StringComparison.OrdinalIgnoreCase)) return null;
        if (value.Contains(".blob.core.windows.net/", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(value, UriKind.Absolute, out var sasUri))
        {
            // Strip container prefix and SAS query token so DB always stores durable blobPath
            var segments = sasUri.AbsolutePath.Trim('/').Split('/', 2);
            if (segments.Length == 2 && !string.IsNullOrWhiteSpace(segments[1]))
            {
                return Uri.UnescapeDataString(segments[1]);
            }
        }
        if (_blobStorage is null || !value.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            return value;

        var commaIdx = value.IndexOf(',');
        if (commaIdx < 0) return value;

        var header = value[5..commaIdx];
        var semiIdx = header.IndexOf(';');
        var contentType = semiIdx > 0 ? header[..semiIdx] : defaultContentType;

        var bytes = Convert.FromBase64String(value[(commaIdx + 1)..]);
        await using var stream = new MemoryStream(bytes);
        var result = await _blobStorage.UploadValidatedBlobAsync(containerKey, stream, defaultFileName, contentType, bytes.LongLength, cancellationToken);
        return result.BlobPath;
    }

    private async Task UploadCourseMediaAsync(
        IReadOnlyList<CourseMediaUploadDto>? items,
        string containerKey,
        CancellationToken cancellationToken)
    {
        if (_blobStorage is null || items is null || items.Count == 0) return;

        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.Base64Data)) continue;

            var base64 = item.Base64Data;
            var commaIdx = base64.IndexOf(',');
            if (commaIdx >= 0) base64 = base64[(commaIdx + 1)..];

            var bytes = Convert.FromBase64String(base64);
            var fileName = !string.IsNullOrWhiteSpace(item.FileName)
                ? item.FileName
                : (!string.IsNullOrWhiteSpace(item.Title) ? item.Title : (containerKey == "videos" ? "video.mp4" : "material.pdf"));
            var contentType = !string.IsNullOrWhiteSpace(item.ContentType)
                ? item.ContentType
                : (containerKey == "videos" ? "video/mp4" : "application/pdf");

            await using var stream = new MemoryStream(bytes);
            await _blobStorage.UploadValidatedBlobAsync(containerKey, stream, fileName, contentType, bytes.LongLength, cancellationToken);
        }
    }
}
