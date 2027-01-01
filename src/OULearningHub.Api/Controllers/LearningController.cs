using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OULearningHub.Application.DTOs;
using OULearningHub.Application.Interfaces;

namespace OULearningHub.Api.Controllers;

public sealed record AddNoteBody(string LessonId, string TimestampLabel, string Content);
public sealed record SaveLessonPositionBody(int PositionSeconds);
public sealed record AskQuestionBody(string LessonId, string QuestionText);
public sealed record AnswerQuestionBody(string AnswerText);

[ApiController]
[Route("api/v1/learning")]
[Authorize]
public sealed class LearningController : ControllerBase
{
    private readonly IEnrollmentService _enrollments;

    public LearningController(IEnrollmentService enrollments) => _enrollments = enrollments;

    [HttpGet("enrollments")]
    [Authorize(Roles = "Teacher,Student")]
    public async Task<ActionResult<IReadOnlyList<EnrollmentDto>>> GetMyEnrollments(CancellationToken ct)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Ok(await _enrollments.GetTeacherEnrollmentsAsync(teacherId, ct));
    }

    [HttpPost("courses/{courseId}/lessons/{lessonId}/complete")]
    [Authorize(Roles = "Teacher,Student")]
    public async Task<ActionResult<EnrollmentDto>> ToggleComplete(string courseId, string lessonId, CancellationToken ct)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Ok(await _enrollments.ToggleLessonCompletionAsync(teacherId, courseId, lessonId, ct));
    }

    [HttpPost("courses/{courseId}/lessons/{lessonId}/offline")]
    [Authorize(Roles = "Teacher,Student")]
    public async Task<ActionResult<EnrollmentDto>> ToggleOffline(string courseId, string lessonId, CancellationToken ct)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Ok(await _enrollments.ToggleLessonOfflineAsync(teacherId, courseId, lessonId, ct));
    }

    [HttpPost("courses/{courseId}/lessons/{lessonId}/bookmark")]
    [Authorize(Roles = "Teacher,Student")]
    public async Task<ActionResult<EnrollmentDto>> ToggleBookmark(string courseId, string lessonId, CancellationToken ct)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Ok(await _enrollments.ToggleBookmarkAsync(teacherId, courseId, lessonId, ct));
    }

    [HttpPost("courses/{courseId}/lessons/{lessonId}/position")]
    [Authorize(Roles = "Teacher,Student")]
    public async Task<ActionResult<EnrollmentDto>> SavePosition(
        string courseId,
        string lessonId,
        [FromBody] SaveLessonPositionBody body,
        CancellationToken ct)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Ok(await _enrollments.SaveLessonPositionAsync(teacherId, courseId, lessonId, body.PositionSeconds, ct));
    }

    [HttpPost("courses/{courseId}/lessons/{lessonId}/quiz-attempt")]
    [Authorize(Roles = "Teacher,Student")]
    public async Task<ActionResult<QuizAttemptResultDto>> SubmitQuizAttempt(
        string courseId,
        string lessonId,
        [FromBody] SubmitQuizAttemptRequest request,
        CancellationToken ct)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Ok(await _enrollments.SubmitQuizAttemptAsync(teacherId, courseId, lessonId, request, ct));
    }

    [HttpGet("courses/{courseId}/notes")]
    [Authorize(Roles = "Teacher,Student")]
    public async Task<ActionResult<IReadOnlyList<ReflectionNoteDto>>> GetNotes(string courseId, CancellationToken ct)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Ok(await _enrollments.GetNotesAsync(courseId, teacherId, ct));
    }

    [HttpPost("courses/{courseId}/notes")]
    [Authorize(Roles = "Teacher,Student")]
    public async Task<ActionResult<ReflectionNoteDto>> AddNote(string courseId, [FromBody] AddNoteBody body, CancellationToken ct)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Ok(await _enrollments.AddNoteAsync(courseId, body.LessonId, teacherId, body.TimestampLabel, body.Content, ct));
    }

    [HttpGet("courses/{courseId}/questions")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<CourseQuestionDto>>> GetQuestions(string courseId, CancellationToken ct)
        => Ok(await _enrollments.GetQuestionsAsync(courseId, ct));

    [HttpPost("courses/{courseId}/questions")]
    public async Task<ActionResult<CourseQuestionDto>> AskQuestion(string courseId, [FromBody] AskQuestionBody body, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var authorName = User.FindFirstValue(ClaimTypes.Name) ?? "Educator";
        return Ok(await _enrollments.AskQuestionAsync(courseId, body.LessonId, userId, authorName, body.QuestionText, ct));
    }

    [HttpGet("questions")]
    [Authorize(Roles = "Admin,SuperAdmin,TeacherAdmin")]
    public async Task<ActionResult<IReadOnlyList<CourseQuestionDto>>> GetAllQuestions(CancellationToken ct)
        => Ok(await _enrollments.GetAllQuestionsAsync(ct));

    [HttpPatch("questions/{questionId}/answer")]
    [Authorize(Roles = "Admin,SuperAdmin,TeacherAdmin")]
    public async Task<ActionResult<CourseQuestionDto>> AnswerQuestion(string questionId, [FromBody] AnswerQuestionBody body, CancellationToken ct)
    {
        var answeredBy = User.FindFirstValue(ClaimTypes.Name) ?? "Teacher Admin";
        return Ok(await _enrollments.AnswerQuestionAsync(questionId, body.AnswerText, $"{answeredBy} (Teacher Admin)", ct));
    }

    [HttpGet("courses/{courseId}/reviews")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<CourseReviewDto>>> GetReviews(string courseId, CancellationToken ct)
        => Ok(await _enrollments.GetReviewsAsync(courseId, ct));

    [HttpPost("courses/{courseId}/reviews")]
    public async Task<ActionResult<CourseReviewDto>> AddReview(string courseId, [FromBody] CreateCourseReviewRequest body, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var authorName = User.FindFirstValue(ClaimTypes.Name) ?? "Learner";
        var role = User.FindFirstValue(ClaimTypes.Role) ?? "Teacher";
        return Ok(await _enrollments.AddReviewAsync(courseId, userId, authorName, role, body, ct));
    }

    [HttpGet("courses/{courseId}/campus-pass")]
    [Authorize(Roles = "Teacher,Student")]
    public async Task<ActionResult<CampusPassDto>> GetCampusPass(string courseId, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return Ok(await _enrollments.GetCampusPassAsync(userId, courseId, ct));
    }
}
