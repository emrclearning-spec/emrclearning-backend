using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OULearningHub.Application.Common;
using OULearningHub.Application.DTOs;
using OULearningHub.Application.Interfaces;
using OULearningHub.Domain.Entities;
using OULearningHub.Domain.Enums;
using OULearningHub.Domain.Exceptions;
using OULearningHub.Infrastructure.Persistence;

namespace OULearningHub.Infrastructure.Services;

public sealed class CategoryService : ICategoryService
{
    private readonly OULearningHubDbContext _db;
    private readonly IAuditLogger _audit;

    public CategoryService(OULearningHubDbContext db, IAuditLogger audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var items = await _db.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync(cancellationToken);
        return items.Select(c => new CategoryDto(c.Id, c.Slug, c.Name, c.Description, c.Icon, c.ColorVariant, c.VideoCount)).ToList();
    }

    public async Task<CategoryDto> CreateAsync(UpsertCategoryRequest request, string adminId, string adminEmail, CancellationToken cancellationToken = default)
    {
        var slug = request.Name.Trim().ToLowerInvariant().Replace(' ', '-');
        var category = new Category
        {
            Id = $"cat-{Guid.NewGuid():N}"[..16],
            Slug = $"{slug}-{RandomNumberGenerator.GetInt32(100, 999)}",
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            Icon = request.Icon.Trim(),
            ColorVariant = request.ColorVariant,
            VideoCount = Math.Max(0, request.VideoCount)
        };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("category.create", "Category", category.Id, adminId, adminEmail, "Admin", category.Name, null, cancellationToken);
        return new CategoryDto(category.Id, category.Slug, category.Name, category.Description, category.Icon, category.ColorVariant, category.VideoCount);
    }

    public async Task<CategoryDto> UpdateAsync(string id, UpsertCategoryRequest request, string adminId, string adminEmail, CancellationToken cancellationToken = default)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Category '{id}' was not found.");

        category.Name = request.Name.Trim();
        category.Description = request.Description.Trim();
        category.Icon = request.Icon.Trim();
        category.ColorVariant = request.ColorVariant;
        if (request.VideoCount > 0) category.VideoCount = request.VideoCount;
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("category.update", "Category", id, adminId, adminEmail, "Admin", category.Name, null, cancellationToken);
        return new CategoryDto(category.Id, category.Slug, category.Name, category.Description, category.Icon, category.ColorVariant, category.VideoCount);
    }

    public async Task DeleteAsync(string id, string adminId, string adminEmail, CancellationToken cancellationToken = default)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Category '{id}' was not found.");

        if (await _db.Courses.AnyAsync(c => c.CategoryId == id, cancellationToken))
        {
            throw new ConflictDomainException("Cannot delete a category that still has courses assigned.");
        }

        _db.Categories.Remove(category);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("category.delete", "Category", id, adminId, adminEmail, "Admin", category.Name, null, cancellationToken);
    }
}

public sealed class EnrollmentService : IEnrollmentService
{
    private readonly OULearningHubDbContext _db;
    private readonly IAzureBlobStorageService _blobStorage;
    private readonly AzureBlobOptions _blobOptions;

    public EnrollmentService(
        OULearningHubDbContext db,
        IAzureBlobStorageService blobStorage,
        IOptions<AzureBlobOptions> blobOptions)
    {
        _db = db;
        _blobStorage = blobStorage;
        _blobOptions = blobOptions.Value;
    }

    public async Task<IReadOnlyList<EnrollmentDto>> GetTeacherEnrollmentsAsync(string teacherId, CancellationToken cancellationToken = default)
    {
        var list = await _db.Enrollments
            .AsNoTracking()
            .Include(e => e.LessonProgress)
            .Where(e => e.TeacherId == teacherId)
            .OrderByDescending(e => e.EnrolledAtUtc)
            .ToListAsync(cancellationToken);

        return list.Select(MapEnrollment).ToList();
    }

    public async Task<EnrollmentDto> ToggleLessonCompletionAsync(string teacherId, string courseId, string lessonId, CancellationToken cancellationToken = default)
        => await UpdateProgressFlagAsync(teacherId, courseId, lessonId, lp => lp.IsCompleted = !lp.IsCompleted, recalculatePercent: true, cancellationToken);

    public async Task<EnrollmentDto> ToggleLessonOfflineAsync(string teacherId, string courseId, string lessonId, CancellationToken cancellationToken = default)
        => await UpdateProgressFlagAsync(teacherId, courseId, lessonId, lp => lp.IsOfflineDownloaded = !lp.IsOfflineDownloaded, recalculatePercent: false, cancellationToken);

    public async Task<EnrollmentDto> ToggleBookmarkAsync(string teacherId, string courseId, string lessonId, CancellationToken cancellationToken = default)
        => await UpdateProgressFlagAsync(teacherId, courseId, lessonId, lp => lp.IsBookmarked = !lp.IsBookmarked, recalculatePercent: false, cancellationToken);

    public async Task<EnrollmentDto> SaveLessonPositionAsync(string teacherId, string courseId, string lessonId, int positionSeconds, CancellationToken cancellationToken = default)
        => await UpdateProgressFlagAsync(teacherId, courseId, lessonId, lp => lp.LastPositionSeconds = Math.Max(0, positionSeconds), recalculatePercent: false, cancellationToken);

    public async Task<QuizAttemptResultDto> SubmitQuizAttemptAsync(
        string teacherId,
        string courseId,
        string lessonId,
        SubmitQuizAttemptRequest request,
        CancellationToken cancellationToken = default)
    {
        var enrollment = await _db.Enrollments
            .Include(e => e.LessonProgress)
            .FirstOrDefaultAsync(e => e.TeacherId == teacherId && e.CourseId == courseId, cancellationToken)
            ?? throw new ForbiddenDomainException("You must be enrolled in this training course to take assessments.");

        var lesson = await _db.CourseLessons
            .Include(l => l.QuizQuestions)
            .FirstOrDefaultAsync(l => l.Id == lessonId && l.LessonType == LessonType.Quiz, cancellationToken)
            ?? throw new NotFoundException("Quiz lesson was not found.");

        var questions = lesson.QuizQuestions.ToList();
        if (questions.Count == 0)
        {
            throw new DomainException("Quiz does not contain any graded questions.", "empty_quiz", 400);
        }

        var correct = questions.Count(q =>
            request.SelectedOptionByQuestionId.TryGetValue(q.Id, out var selected) && selected == q.CorrectOptionIndex);

        var scorePercent = (int)Math.Round(correct * 100.0 / questions.Count);
        var passingPercent = lesson.PassingScorePercent ?? 70;
        var passed = scorePercent >= passingPercent;

        var lp = enrollment.LessonProgress.FirstOrDefault(x => x.LessonId == lessonId);
        if (lp is null)
        {
            lp = new EnrollmentLessonProgress { EnrollmentId = enrollment.Id, LessonId = lessonId };
            _db.EnrollmentLessonProgress.Add(lp);
            enrollment.LessonProgress.Add(lp);
        }

        lp.LastQuizScorePercent = scorePercent;
        lp.UpdatedAtUtc = DateTime.UtcNow;
        if (passed)
        {
            lp.IsCompleted = true;
            await RecalculateEnrollmentProgressAsync(enrollment, cancellationToken);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new QuizAttemptResultDto(correct, questions.Count, scorePercent, passingPercent, passed);
    }

    public async Task<string> GetProtectedContentSasUrlAsync(
        string userId,
        string userRole,
        string courseId,
        string lessonId,
        CancellationToken cancellationToken = default)
    {
        var lesson = await _db.CourseLessons
            .Include(l => l.Module)
            .FirstOrDefaultAsync(l => l.Id == lessonId && l.Module!.CourseId == courseId, cancellationToken)
            ?? throw new NotFoundException("Course lesson not found.");

        var authorized = userRole.Equals("Admin", StringComparison.OrdinalIgnoreCase)
            || lesson.IsFreePreview
            || await _db.Enrollments.AnyAsync(e => e.TeacherId == userId && e.CourseId == courseId, cancellationToken);

        if (!authorized)
        {
            throw new ForbiddenDomainException("Purchase or enroll in this course to access full Azure Blob content.");
        }

        var (containerKey, blobPath) = lesson.LessonType switch
        {
            LessonType.Pdf when !string.IsNullOrWhiteSpace(lesson.PdfBlobPath) => ("materials", lesson.PdfBlobPath!),
            LessonType.Video when !string.IsNullOrWhiteSpace(lesson.VideoBlobPath) => ("videos", lesson.VideoBlobPath!),
            _ => throw new NotFoundException("No private Azure Blob asset is linked to this lesson.")
        };

        return _blobStorage.GenerateReadSasUrl(containerKey, blobPath, TimeSpan.FromMinutes(_blobOptions.SasExpirationMinutes));
    }

    public async Task<IReadOnlyList<ReflectionNoteDto>> GetNotesAsync(string courseId, string teacherId, CancellationToken cancellationToken = default)
    {
        var notes = await _db.ReflectionNotes
            .AsNoTracking()
            .Where(n => n.CourseId == courseId && n.TeacherId == teacherId)
            .OrderByDescending(n => n.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return notes.Select(n => new ReflectionNoteDto(n.Id, n.CourseId, n.LessonId, n.TeacherId, n.TimestampLabel, n.Content, n.CreatedAtUtc)).ToList();
    }

    public async Task<ReflectionNoteDto> AddNoteAsync(string courseId, string lessonId, string teacherId, string timestampLabel, string content, CancellationToken cancellationToken = default)
    {
        var note = new ReflectionNote
        {
            Id = $"note-{Guid.NewGuid():N}"[..16],
            CourseId = courseId,
            LessonId = lessonId,
            TeacherId = teacherId,
            TimestampLabel = timestampLabel.Trim(),
            Content = content.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };
        _db.ReflectionNotes.Add(note);
        await _db.SaveChangesAsync(cancellationToken);
        return new ReflectionNoteDto(note.Id, note.CourseId, note.LessonId, note.TeacherId, note.TimestampLabel, note.Content, note.CreatedAtUtc);
    }

    public async Task<IReadOnlyList<CourseQuestionDto>> GetQuestionsAsync(string courseId, CancellationToken cancellationToken = default)
    {
        var list = await _db.CourseQuestions
            .AsNoTracking()
            .Where(q => q.CourseId == courseId)
            .OrderByDescending(q => q.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return list.Select(q => new CourseQuestionDto(q.Id, q.CourseId, q.LessonId, q.AuthorUserId, q.AuthorName, q.QuestionText, q.AnswerText, q.AnsweredByName, q.CreatedAtUtc, q.AnsweredAtUtc)).ToList();
    }

    public async Task<CourseQuestionDto> AskQuestionAsync(string courseId, string lessonId, string userId, string authorName, string questionText, CancellationToken cancellationToken = default)
    {
        var qa = new CourseQuestion
        {
            Id = $"qa-{Guid.NewGuid():N}"[..16],
            CourseId = courseId,
            LessonId = lessonId,
            AuthorUserId = userId,
            AuthorName = authorName,
            QuestionText = questionText.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };
        _db.CourseQuestions.Add(qa);
        await _db.SaveChangesAsync(cancellationToken);
        return new CourseQuestionDto(qa.Id, qa.CourseId, qa.LessonId, qa.AuthorUserId, qa.AuthorName, qa.QuestionText, qa.AnswerText, qa.AnsweredByName, qa.CreatedAtUtc, qa.AnsweredAtUtc);
    }

    public async Task<IReadOnlyList<CourseQuestionDto>> GetAllQuestionsAsync(CancellationToken cancellationToken = default)
    {
        var list = await _db.CourseQuestions.AsNoTracking().OrderByDescending(q => q.CreatedAtUtc).ToListAsync(cancellationToken);
        return list.Select(q => new CourseQuestionDto(q.Id, q.CourseId, q.LessonId, q.AuthorUserId, q.AuthorName, q.QuestionText, q.AnswerText, q.AnsweredByName, q.CreatedAtUtc, q.AnsweredAtUtc)).ToList();
    }

    public async Task<CourseQuestionDto> AnswerQuestionAsync(string questionId, string answerText, string answeredByName, CancellationToken cancellationToken = default)
    {
        var qa = await _db.CourseQuestions.FirstOrDefaultAsync(q => q.Id == questionId, cancellationToken) ?? throw new NotFoundException("Question not found.");
        qa.AnswerText = answerText.Trim();
        qa.AnsweredByName = answeredByName.Trim();
        qa.AnsweredAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return new CourseQuestionDto(qa.Id, qa.CourseId, qa.LessonId, qa.AuthorUserId, qa.AuthorName, qa.QuestionText, qa.AnswerText, qa.AnsweredByName, qa.CreatedAtUtc, qa.AnsweredAtUtc);
    }

    public async Task<IReadOnlyList<CourseReviewDto>> GetReviewsAsync(string courseId, CancellationToken cancellationToken = default)
    {
        var list = await _db.CourseReviews.AsNoTracking().Where(r => r.CourseId == courseId).OrderByDescending(r => r.CreatedAtUtc).ToListAsync(cancellationToken);
        return list.Select(r => new CourseReviewDto(r.Id, r.CourseId, r.AuthorName, r.AuthorRoleLabel, r.Rating, r.Comment, r.CreatedAtUtc)).ToList();
    }

    public async Task<CourseReviewDto> AddReviewAsync(string courseId, string userId, string authorName, string authorRole, CreateCourseReviewRequest request, CancellationToken cancellationToken = default)
    {
        var review = new CourseReview { Id = $"rev-{Guid.NewGuid():N}"[..16], CourseId = courseId, AuthorUserId = userId, AuthorName = authorName, AuthorRoleLabel = authorRole, Rating = Math.Clamp(request.Rating, 1, 5), Comment = request.Comment.Trim(), CreatedAtUtc = DateTime.UtcNow };
        _db.CourseReviews.Add(review);
        await _db.SaveChangesAsync(cancellationToken);
        return new CourseReviewDto(review.Id, review.CourseId, review.AuthorName, review.AuthorRoleLabel, review.Rating, review.Comment, review.CreatedAtUtc);
    }

    public async Task<CampusPassDto> GetCampusPassAsync(string userId, string courseId, CancellationToken cancellationToken = default)
    {
        _ = await _db.Enrollments.AsNoTracking().FirstOrDefaultAsync(e => e.TeacherId == userId && e.CourseId == courseId, cancellationToken) ?? throw new ForbiddenDomainException("Offline enrollment not found for this course.");
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken) ?? throw new NotFoundException("User not found.");
        var course = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == courseId, cancellationToken) ?? throw new NotFoundException("Course not found.");
        var suffix = user.Id.Length >= 4 ? user.Id[^4..].ToUpperInvariant() : user.Id.ToUpperInvariant();
        return new CampusPassDto($"OU-PASS-{course.Id.ToUpperInvariant()}-{suffix}", user.Name, user.Role.ToString(), user.School, course.Id, course.Title, "EMRC Building & Academic Media Lab, Osmania University Main Campus, Hyderabad - 500007", "Mon-Sat, 09:00-17:30 IST");
    }

    private async Task<EnrollmentDto> UpdateProgressFlagAsync(
        string teacherId,
        string courseId,
        string lessonId,
        Action<EnrollmentLessonProgress> mutate,
        bool recalculatePercent,
        CancellationToken cancellationToken)
    {
        var enrollment = await _db.Enrollments
            .Include(e => e.LessonProgress)
            .FirstOrDefaultAsync(e => e.TeacherId == teacherId && e.CourseId == courseId, cancellationToken)
            ?? throw new ForbiddenDomainException("Enrollment not found for this teacher.");

        var lp = enrollment.LessonProgress.FirstOrDefault(x => x.LessonId == lessonId);
        if (lp is null)
        {
            lp = new EnrollmentLessonProgress { EnrollmentId = enrollment.Id, LessonId = lessonId };
            _db.EnrollmentLessonProgress.Add(lp);
            enrollment.LessonProgress.Add(lp);
        }

        mutate(lp);
        lp.UpdatedAtUtc = DateTime.UtcNow;
        enrollment.LastLessonId = lessonId;

        if (recalculatePercent)
        {
            await RecalculateEnrollmentProgressAsync(enrollment, cancellationToken);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return MapEnrollment(enrollment);
    }

    private async Task RecalculateEnrollmentProgressAsync(Enrollment enrollment, CancellationToken cancellationToken)
    {
        var totalLessons = await _db.CourseLessons
            .CountAsync(l => l.Module!.CourseId == enrollment.CourseId, cancellationToken);

        var completedCount = enrollment.LessonProgress.Count(lp => lp.IsCompleted);
        enrollment.ProgressPercent = totalLessons > 0
            ? Math.Clamp((int)Math.Round(completedCount * 100.0 / totalLessons), 0, 100)
            : 0;

        if (enrollment.ProgressPercent == 100 && enrollment.CompletedAtUtc is null)
        {
            enrollment.CompletedAtUtc = DateTime.UtcNow;
            enrollment.CertificateCode ??= $"OU-EMRC-{DateTime.UtcNow:yyyy}-{RandomNumberGenerator.GetInt32(1000, 9999)}";
        }
    }

    private static EnrollmentDto MapEnrollment(Enrollment e) => new(
        e.Id,
        e.TeacherId,
        e.CourseId,
        e.AccessFormat.ToString().ToLowerInvariant(),
        e.LastLessonId,
        e.ProgressPercent,
        e.IsOfflinePackageDownloaded,
        e.CertificateCode,
        e.EnrolledAtUtc,
        e.CompletedAtUtc,
        e.LessonProgress.Where(x => x.IsCompleted).Select(x => x.LessonId).ToList(),
        e.LessonProgress.Where(x => x.IsOfflineDownloaded).Select(x => x.LessonId).ToList(),
        e.LessonProgress.Where(x => x.IsBookmarked).Select(x => x.LessonId).ToList(),
        e.LessonProgress.Where(x => x.LastPositionSeconds > 0).ToDictionary(x => x.LessonId, x => x.LastPositionSeconds)
    );
}

public sealed class LiveSessionService : ILiveSessionService
{
    private readonly OULearningHubDbContext _db;
    private readonly IAuditLogger _audit;

    public LiveSessionService(OULearningHubDbContext db, IAuditLogger audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<IReadOnlyList<LiveSessionDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var list = await _db.LiveSessions
            .AsNoTracking()
            .Include(s => s.Course)
            .Include(s => s.Bookings)
            .OrderByDescending(s => s.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return list.Select(MapSession).ToList();
    }

    public async Task<LiveSessionDto> CreateAsync(CreateLiveSessionRequest request, string adminId, string adminEmail, CancellationToken cancellationToken = default)
    {
        var course = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.CourseId, cancellationToken)
            ?? throw new NotFoundException($"Course '{request.CourseId}' was not found.");

        var session = new LiveSession
        {
            Id = $"live-{Guid.NewGuid():N}"[..16],
            Title = request.Title.Trim(),
            CourseId = course.Id,
            TrainerName = request.TrainerName.Trim(),
            TrainerAvatarUrl = course.TrainerAvatarUrl,
            ScheduledAtUtc = request.ScheduledAtUtc,
            TimeLabel = request.TimeLabel.Trim(),
            DurationMinutes = Math.Max(15, request.DurationMinutes),
            Capacity = Math.Max(1, request.Capacity),
            SeatPriceInr = Math.Max(0, request.SeatPriceInr),
            MeetingRoomCode = $"OU-EMRC-{RandomNumberGenerator.GetInt32(1000, 9999)}",
            YoutubeVideoId = request.YoutubeVideoId,
            StreamPlatform = string.IsNullOrWhiteSpace(request.StreamPlatform) ? "OU Live Room" : request.StreamPlatform.Trim(),
            MeetingUrl = request.MeetingUrl,
            Status = request.Status,
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.LiveSessions.Add(session);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("live_session.create", "LiveSession", session.Id, adminId, adminEmail, "Admin", session.Title, null, cancellationToken);
        session.Course = course;
        return MapSession(session);
    }

    public async Task<LiveSessionDto> UpdateStatusAsync(string id, LiveSessionStatus status, string adminId, string adminEmail, CancellationToken cancellationToken = default)
    {
        var session = await _db.LiveSessions.Include(s => s.Course).Include(s => s.Bookings).FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Live session '{id}' not found.");

        session.Status = status;
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("live_session.status", "LiveSession", id, adminId, adminEmail, "Admin", status.ToString(), null, cancellationToken);
        return MapSession(session);
    }

    public async Task<LiveSessionDto> ToggleBookingAsync(string sessionId, string teacherId, CancellationToken cancellationToken = default)
    {
        var session = await _db.LiveSessions.Include(s => s.Course).Include(s => s.Bookings).FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken)
            ?? throw new NotFoundException($"Live session '{sessionId}' not found.");

        var existing = session.Bookings.FirstOrDefault(b => b.TeacherId == teacherId);
        if (existing is not null)
        {
            _db.LiveSessionBookings.Remove(existing);
            session.Bookings.Remove(existing);
        }
        else
        {
            if (session.Bookings.Count >= session.Capacity)
            {
                throw new ConflictDomainException("Live session capacity has been reached.");
            }
            var booking = new LiveSessionBooking { LiveSessionId = sessionId, TeacherId = teacherId };
            _db.LiveSessionBookings.Add(booking);
            session.Bookings.Add(booking);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return MapSession(session);
    }

    public async Task DeleteAsync(string id, string adminId, string adminEmail, CancellationToken cancellationToken = default)
    {
        var session = await _db.LiveSessions.FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Live session '{id}' not found.");
        _db.LiveSessions.Remove(session);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("live_session.delete", "LiveSession", id, adminId, adminEmail, "Admin", session.Title, null, cancellationToken);
    }

    private static LiveSessionDto MapSession(LiveSession s) => new(
        s.Id,
        s.Title,
        s.CourseId,
        s.Course?.Title ?? string.Empty,
        s.TrainerName,
        s.TrainerAvatarUrl,
        s.ScheduledAtUtc,
        s.TimeLabel,
        s.DurationMinutes,
        s.Capacity,
        s.Bookings.Select(b => b.TeacherId).ToList(),
        s.SeatPriceInr,
        s.MeetingRoomCode,
        s.YoutubeVideoId,
        s.StreamPlatform,
        s.MeetingUrl,
        s.Status.ToString().ToLowerInvariant()
    );
}

public sealed class AdminOperationsService : IAdminOperationsService
{
    private readonly OULearningHubDbContext _db;
    private readonly IAuditLogger _audit;
    private readonly IZohoOtpService? _emailService;
    private readonly IPasswordHasherService _passwordHasher;

    public AdminOperationsService(
        OULearningHubDbContext db,
        IAuditLogger audit,
        IZohoOtpService? emailService = null,
        IPasswordHasherService? passwordHasher = null)
    {
        _db = db;
        _audit = audit;
        _emailService = emailService;
        _passwordHasher = passwordHasher ?? new Security.Pbkdf2PasswordHasherService();
    }

    public async Task<IReadOnlyList<UserProfileDto>> GetTeachersAsync(CancellationToken cancellationToken = default)
    {
        var list = await _db.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Teacher || u.Role == UserRole.TeacherAdmin || u.Role == UserRole.Admin || u.Role == UserRole.SuperAdmin)
            .OrderBy(u => u.Name)
            .ToListAsync(cancellationToken);
        return list.Select(AuthService.MapUser).ToList();
    }

    public async Task<IReadOnlyList<StaffTrainerDto>> GetStaffTrainersAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Users
            .AsNoTracking()
            .Where(u => u.Role != UserRole.Teacher && u.Role != UserRole.Student)
            .OrderBy(u => u.Name)
            .Select(u => new StaffTrainerDto(u.Name, u.Subject))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StudentDirectoryDto>> GetStudentsAsync(CancellationToken cancellationToken = default)
    {
        var students = await _db.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Student)
            .OrderBy(u => u.Name)
            .ToListAsync(cancellationToken);

        var studentIds = students.Select(s => s.Id).ToList();
        var enrollments = await _db.Enrollments
            .AsNoTracking()
            .Include(e => e.Course)
            .Where(e => studentIds.Contains(e.TeacherId))
            .OrderByDescending(e => e.EnrolledAtUtc)
            .ToListAsync(cancellationToken);

        var byStudent = enrollments
            .GroupBy(e => e.TeacherId)
            .ToDictionary(g => g.Key, g => g.ToList());

        return students.Select(s =>
        {
            var profile = AuthService.MapUser(s);
            var list = byStudent.TryGetValue(s.Id, out var items) ? items : [];
            var courses = list.Select(e => new StudentEnrolledCourseDto(
                e.CourseId,
                e.Course?.Title ?? e.CourseId,
                e.AccessFormat.ToString().ToLowerInvariant(),
                e.ProgressPercent,
                e.EnrolledAtUtc,
                e.CompletedAtUtc
            )).ToList();
            var avgProgress = courses.Count > 0 ? (int)Math.Round(courses.Average(c => c.ProgressPercent)) : 0;

            return new StudentDirectoryDto(
                profile.Id,
                profile.Name,
                profile.Email,
                profile.Role,
                profile.School,
                profile.Subject,
                profile.AvatarUrl,
                profile.Initials,
                profile.Bio,
                profile.Status,
                profile.PdHoursTarget,
                profile.JoinedAtUtc,
                courses.Count,
                avgProgress,
                courses
            );
        }).ToList();
    }

    public async Task<UserProfileDto> SetTeacherStatusAsync(string teacherId, UserStatus status, string adminId, string adminEmail, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(
                u => u.Id == teacherId,
                cancellationToken)
            ?? throw new NotFoundException($"Learner '{teacherId}' not found.");
        if (user.Role == UserRole.SuperAdmin)
        {
            throw new ForbiddenDomainException("SuperAdmin account cannot be suspended or blocked.");
        }
        user.Status = status;
        user.UpdatedAtUtc = DateTime.UtcNow;

        if (status == UserStatus.Blocked)
        {
            var tokens = await _db.RefreshTokens.Where(t => t.UserId == teacherId && t.RevokedAtUtc == null).ToListAsync(cancellationToken);
            foreach (var t in tokens) t.RevokedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("teacher.status_change", "User", teacherId, adminId, adminEmail, "Admin", status.ToString(), null, cancellationToken);
        return AuthService.MapUser(user);
    }

    public async Task<UserProfileDto> SetUserRoleAsync(string userId, UserRole role, string adminId, string adminEmail, bool callerIsSuperAdmin = false, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken) ?? throw new NotFoundException("User not found.");
        if ((user.Role == UserRole.SuperAdmin || role == UserRole.SuperAdmin) && !callerIsSuperAdmin)
        {
            throw new ForbiddenDomainException("Only SuperAdmin can assign or modify SuperAdmin privileges.");
        }
        user.Role = role;
        user.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("user.role_change", "User", userId, adminId, adminEmail, "Admin", role.ToString(), null, cancellationToken);
        return AuthService.MapUser(user);
    }

    public async Task<IReadOnlyList<AnnouncementDto>> GetAnnouncementsAsync(string? audience = null, CancellationToken cancellationToken = default)
    {
        var query = _db.Announcements.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(audience)) { var norm = audience.Trim().ToLowerInvariant(); query = query.Where(a => a.Audience == norm || a.Audience == "all"); }
        var list = await query.OrderByDescending(a => a.CreatedAtUtc).ToListAsync(cancellationToken);
        return list.Select(a => new AnnouncementDto(a.Id, a.Title, a.Message, a.Audience, a.IsActive, a.CreatedAtUtc)).ToList();
    }

    public async Task<AdminCreateUserResultDto> CreateUserAsync(AdminCreateUserRequest request, string adminId, string adminEmail, bool callerIsSuperAdmin = false, CancellationToken cancellationToken = default)
    {
        if (request.Role == UserRole.SuperAdmin && !callerIsSuperAdmin)
        {
            throw new ForbiddenDomainException("Only SuperAdmin can create another SuperAdmin account.");
        }
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail, cancellationToken))
        {
            throw new ConflictDomainException("An account with this email already exists.");
        }

        var parts = request.Name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var initials = string.Concat(parts.Take(2).Select(p => char.ToUpperInvariant(p[0])));
        if (string.IsNullOrEmpty(initials)) initials = "US";

        var plainPassword = (!request.GeneratePassword && !string.IsNullOrWhiteSpace(request.Password))
            ? request.Password.Trim()
            : GenerateSecurePassword();

        var user = new User
        {
            Id = $"usr-{Guid.NewGuid():N}"[..16],
            Name = request.Name.Trim(),
            Email = normalizedEmail,
            PasswordHash = _passwordHasher.HashPassword(plainPassword),
            Role = request.Role,
            School = string.IsNullOrWhiteSpace(request.School) ? "Osmania University, Hyderabad" : request.School.Trim(),
            Subject = string.IsNullOrWhiteSpace(request.Subject) ? request.Role.ToString() : request.Subject.Trim(),
            Initials = initials,
            Bio = $"{request.Role} account created by Admin.",
            Status = UserStatus.Active,
            JoinedAtUtc = DateTime.UtcNow,
            PdHoursTarget = 30m
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("user.create", "User", user.Id, adminId, adminEmail, "Admin", user.Role.ToString(), null, cancellationToken);

        var emailSent = false;
        if (request.SendCredentialsEmail && _emailService is not null)
        {
            emailSent = await _emailService.SendCredentialsEmailAsync(
                user.Email,
                user.Name,
                user.Role.ToString(),
                plainPassword,
                cancellationToken);
        }

        return new AdminCreateUserResultDto(AuthService.MapUser(user), plainPassword, emailSent);
    }

    private static string GenerateSecurePassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string symbols = "@#$%&*";
        var all = upper + lower + digits + symbols;
        var chars = new char[12];
        chars[0] = upper[System.Security.Cryptography.RandomNumberGenerator.GetInt32(upper.Length)];
        chars[1] = lower[System.Security.Cryptography.RandomNumberGenerator.GetInt32(lower.Length)];
        chars[2] = digits[System.Security.Cryptography.RandomNumberGenerator.GetInt32(digits.Length)];
        chars[3] = symbols[System.Security.Cryptography.RandomNumberGenerator.GetInt32(symbols.Length)];
        for (var i = 4; i < chars.Length; i++)
        {
            chars[i] = all[System.Security.Cryptography.RandomNumberGenerator.GetInt32(all.Length)];
        }
        // Fisher-Yates shuffle
        for (var i = chars.Length - 1; i > 0; i--)
        {
            var j = System.Security.Cryptography.RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }
        return new string(chars);
    }

    public async Task<AnnouncementDto> CreateAnnouncementAsync(CreateAnnouncementRequest request, string adminId, string adminEmail, CancellationToken cancellationToken = default)
    {
        var item = new Announcement { Id = $"ann-{Guid.NewGuid():N}"[..16], Title = request.Title.Trim(), Message = request.Message.Trim(), Audience = request.Audience.Trim().ToLowerInvariant(), IsActive = true, CreatedAtUtc = DateTime.UtcNow };
        _db.Announcements.Add(item);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("announcement.create", "Announcement", item.Id, adminId, adminEmail, "Admin", item.Title, null, cancellationToken);
        return new AnnouncementDto(item.Id, item.Title, item.Message, item.Audience, item.IsActive, item.CreatedAtUtc);
    }

    public async Task<AnnouncementDto> ToggleAnnouncementAsync(string id, string adminId, string adminEmail, CancellationToken cancellationToken = default)
    {
        var item = await _db.Announcements.FirstOrDefaultAsync(a => a.Id == id, cancellationToken) ?? throw new NotFoundException("Announcement not found.");
        item.IsActive = !item.IsActive;
        await _db.SaveChangesAsync(cancellationToken);
        return new AnnouncementDto(item.Id, item.Title, item.Message, item.Audience, item.IsActive, item.CreatedAtUtc);
    }

    public async Task DeleteAnnouncementAsync(string id, string adminId, string adminEmail, CancellationToken cancellationToken = default)
    {
        var item = await _db.Announcements.FirstOrDefaultAsync(a => a.Id == id, cancellationToken) ?? throw new NotFoundException("Announcement not found.");
        _db.Announcements.Remove(item);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PricingSettingsDto> GetPricingSettingsAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _db.PricingSettings.AsNoTracking().FirstOrDefaultAsync(p => p.Id == 1, cancellationToken);
        return settings is null
            ? new PricingSettingsDto(800m, 3999m, 0m)
            : new PricingSettingsDto(settings.OfflineAddonInr, settings.LiveSeatDefaultInr, settings.PlatformFeePercent);
    }

    public async Task<PricingSettingsDto> UpdatePricingSettingsAsync(PricingSettingsDto dto, string adminId, string adminEmail, CancellationToken cancellationToken = default)
    {
        var settings = await _db.PricingSettings.FirstOrDefaultAsync(p => p.Id == 1, cancellationToken);
        if (settings is null)
        {
            settings = new PricingSettings { Id = 1 };
            _db.PricingSettings.Add(settings);
        }
        settings.OfflineAddonInr = Math.Max(0, dto.OfflineAddonInr);
        settings.LiveSeatDefaultInr = Math.Max(0, dto.LiveSeatDefaultInr);
        settings.PlatformFeePercent = Math.Clamp(dto.PlatformFeePercent, 0m, 30m);
        settings.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync("pricing.update", "PricingSettings", "1", adminId, adminEmail, "Admin", null, null, cancellationToken);
        return new PricingSettingsDto(settings.OfflineAddonInr, settings.LiveSeatDefaultInr, settings.PlatformFeePercent);
    }

    public async Task<DashboardAnalyticsDto> GetDashboardAnalyticsAsync(CancellationToken cancellationToken = default)
    {
        var activeTeachers = await _db.Users.CountAsync(u => u.Role == UserRole.Teacher && u.Status == UserStatus.Active, cancellationToken);
        var publishedCourses = await _db.Courses.CountAsync(c => c.Status == CourseStatus.Published, cancellationToken);
        var pendingCourses = await _db.Courses.CountAsync(c => c.Status == CourseStatus.Pending, cancellationToken);
        var activeLive = await _db.LiveSessions.CountAsync(s => s.Status == LiveSessionStatus.Live || s.Status == LiveSessionStatus.Upcoming, cancellationToken);

        var paidPurchases = await _db.Purchases.AsNoTracking().Where(p => p.Status == PurchaseStatus.Paid).ToListAsync(cancellationToken);
        var gross = paidPurchases.Sum(p => p.AmountPaise) / 100m;
        var online = paidPurchases.Where(p => p.AccessFormat == AccessFormat.Online).Sum(p => p.AmountPaise) / 100m;
        var offline = paidPurchases.Where(p => p.AccessFormat == AccessFormat.Offline).Sum(p => p.AmountPaise) / 100m;
        var live = paidPurchases.Where(p => p.AccessFormat == AccessFormat.Live).Sum(p => p.AmountPaise) / 100m;

        return new DashboardAnalyticsDto(activeTeachers, publishedCourses, pendingCourses, gross, activeLive, online, offline, live);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetNotificationsAsync(string role, string userId, CancellationToken cancellationToken = default)
    {
        var list = await _db.Notifications
            .AsNoTracking()
            .Where(n => (n.TargetRole == role || n.TargetRole == "All") && (n.TargetUserId == null || n.TargetUserId == userId))
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(25)
            .ToListAsync(cancellationToken);

        return list.Select(n => new NotificationDto(n.Id, n.TargetRole, n.Title, n.Message, n.IsRead, n.LinkPath, n.CreatedAtUtc)).ToList();
    }

    public async Task MarkAllNotificationsReadAsync(string role, string userId, CancellationToken cancellationToken = default)
    {
        var list = await _db.Notifications
            .Where(n => !n.IsRead && (n.TargetRole == role || n.TargetRole == "All") && (n.TargetUserId == null || n.TargetUserId == userId))
            .ToListAsync(cancellationToken);

        foreach (var n in list) n.IsRead = true;
        await _db.SaveChangesAsync(cancellationToken);
    }
}
