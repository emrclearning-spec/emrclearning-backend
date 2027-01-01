using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OULearningHub.Application.Common;
using OULearningHub.Application.DTOs;
using OULearningHub.Application.Interfaces;
using OULearningHub.Domain.Entities;
using OULearningHub.Domain.Enums;
using OULearningHub.Domain.Exceptions;
using OULearningHub.Infrastructure.Persistence;
using OULearningHub.Infrastructure.Security;
using OULearningHub.Infrastructure.Services;
using OULearningHub.Infrastructure.Storage;
using Xunit;

namespace OULearningHub.Tests;

public sealed class WorkflowTests
{
    private static OULearningHubDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<OULearningHubDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new OULearningHubDbContext(options);
    }

    private sealed class StubRazorpayGateway : IRazorpayGatewayService
    {
        public Task<(string OrderId, string KeyId)> CreateOrderAsync(long amountPaise, string receipt, CancellationToken ct = default)
            => Task.FromResult(($"order_{receipt}", "rzp_test_ou"));

        public bool VerifyPaymentSignature(string razorpayOrderId, string razorpayPaymentId, string signature)
            => signature == "valid_sig";

        public bool VerifyWebhookSignature(string rawPayload, string razorpayWebhookSignature)
            => razorpayWebhookSignature == "valid_webhook_sig";
    }

    [Fact]
    public async Task RegisterTeacher_And_LockoutAfterRepeatedFailures_Works()
    {
        await using var db = CreateInMemoryDb();
        var jwtOpts = Options.Create(new JwtOptions
        {
            Issuer = "https://api.oulearninghub.in",
            Audience = "https://oulearninghub.in",
            SigningKey = "TEST_ONLY_SIGNING_KEY_WITH_AT_LEAST_32_BYTES_1234",
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7
        });
        var auth = new AuthService(
            db,
            new Pbkdf2PasswordHasherService(),
            new JwtTokenService(jwtOpts),
            new SqlAuditLogger(db),
            jwtOpts);

        var reg = await auth.RegisterTeacherAsync(
            new RegisterTeacherRequest("Dr. Anita Sharma", "anita@osmania.ac.in", "FacultyPass#1", "Nizam College", "Botany"),
            "127.0.0.1");

        Assert.Equal("Teacher", reg.User.Role);

        for (var i = 0; i < 5; i++)
        {
            await Assert.ThrowsAsync<UnauthorizedDomainException>(() =>
                auth.LoginAsync(new LoginRequest("anita@osmania.ac.in", "WrongPass#1"), "127.0.0.1"));
        }

        await Assert.ThrowsAsync<ForbiddenDomainException>(() =>
            auth.LoginAsync(new LoginRequest("anita@osmania.ac.in", "FacultyPass#1"), "127.0.0.1"));
    }

    [Fact]
    public async Task CoursePurchase_PaymentVerification_And_QuizGrading_WorksEndToEnd()
    {
        await using var db = CreateInMemoryDb();
        db.Categories.Add(new Category
        {
            Id = "cat-digital-he",
            Slug = "digital-he",
            Name = "Digital Higher Ed",
            Description = "Digital pedagogy",
            Icon = "brain-circuit",
            ColorVariant = "primary"
        });
        db.Users.Add(new User
        {
            Id = "usr-teacher-1",
            Name = "Dr. Kavitha Rao",
            Email = "kavitha@osmania.ac.in",
            PasswordHash = "hash",
            Role = UserRole.Teacher,
            School = "OU Science",
            Subject = "STEM",
            Initials = "KR"
        });
        await db.SaveChangesAsync();

        var audit = new SqlAuditLogger(db);
        var courseService = new CourseService(db, audit);

        var createdCourse = await courseService.CreateAsync(
            new UpsertCourseRequest(
                Title: "Digital Pedagogy Workshop",
                Subtitle: "EMRC OU Hyderabad",
                Description: "Comprehensive 4-quadrant pedagogy workshop for college teachers.",
                CategoryId: "cat-digital-he",
                Subcategory: "EMRC Faculty",
                TrainerName: "Prof. Patrick Anthony",
                TrainerTitle: "EMRC Lead",
                TrainerBio: "Master Trainer",
                ThumbnailUrl: "https://i.ytimg.com/vi/0gWXWQepgK8/hqdefault.jpg",
                ThumbnailBlobPath: null,
                PromoVideoBlobPath: null,
                PromoVideoName: "promo.mp4",
                YoutubePlaylistId: null,
                YoutubePlaylistUrl: null,
                GradeLevel: "UG / PG",
                Language: "English",
                Difficulty: "Intermediate",
                PdHours: 4m,
                Status: CourseStatus.Published,
                TargetAudienceRole: CourseAudienceRole.Both,
                Tags: ["featured"],
                Pricing: new CoursePricingDto(1000m, 1800m, 3000m, 2500m, "OU2026"),
                LearningObjectives: ["Apply 4-quadrant design"],
                TargetAudience: ["University teachers"],
                Modules:
                [
                    new CourseModuleDto("mod-1", "Module 1",
                    [
                        new CourseLessonDto(
                            "les-quiz-1",
                            "Checkpoint Quiz",
                            "quiz",
                            "1 question",
                            10,
                            true,
                            null,
                            null,
                            "0gWXWQepgK8",
                            null,
                            null,
                            null,
                            70,
                            [
                                new QuizQuestionDto(
                                    "qq-1",
                                    "Best rubric type for rapid formative feedback?",
                                    ["Single-point rubric", "Unweighted rank"],
                                    0,
                                    "Single-point rubrics focus feedback.")
                            ])
                    ])
                ],
                Materials: []),
            "usr-admin-1",
            "emrc.admin@osmania.ac.in");

        var paymentService = new PaymentService(db, new StubRazorpayGateway(), audit);
        var order = await paymentService.CreateOrderAsync(
            "usr-teacher-1",
            new CreateRazorpayOrderRequest([new CheckoutItemInput(createdCourse.Id, AccessFormat.Online)], "OU2026", "idem-1"));

        // 1000 INR with 10% OU2026 coupon = 900 INR = 90,000 paise
        Assert.Equal(90_000, order.AmountPaise);
        Assert.Equal("INR", order.Currency);

        var paid = await paymentService.VerifyAndCompletePaymentAsync(
            "usr-teacher-1",
            new VerifyRazorpayPaymentRequest(order.RazorpayOrderId, "pay_12345", "valid_sig"));

        Assert.Single(paid);
        Assert.Equal("Paid", paid[0].Status);

        var enrollmentService = new EnrollmentService(
            db,
            new AzureBlobStorageService(Options.Create(new AzureBlobOptions())),
            Options.Create(new AzureBlobOptions()));

        var quizLesson = createdCourse.Modules[0].Lessons[0];
        var quizQuestion = quizLesson.QuizQuestions![0];
        var quizResult = await enrollmentService.SubmitQuizAttemptAsync(
            "usr-teacher-1",
            createdCourse.Id,
            quizLesson.Id,
            new SubmitQuizAttemptRequest(new Dictionary<string, int> { [quizQuestion.Id] = 0 }));

        Assert.True(quizResult.Passed);
        Assert.Equal(100, quizResult.ScorePercent);

        var enrollments = await enrollmentService.GetTeacherEnrollmentsAsync("usr-teacher-1");
        Assert.Single(enrollments);
        Assert.Equal(100, enrollments[0].ProgressPercent);
        Assert.NotNull(enrollments[0].CertificateCode);
    }

    [Fact]
    public async Task RegisterStudent_And_AdminAudienceFiltering_Works()
    {
        await using var db = CreateInMemoryDb();
        var jwtOpts = Options.Create(new JwtOptions
        {
            Issuer = "https://api.oulearninghub.in",
            Audience = "https://oulearninghub.in",
            SigningKey = "TEST_ONLY_SIGNING_KEY_WITH_AT_LEAST_32_BYTES_1234",
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7
        });
        var audit = new SqlAuditLogger(db);
        var auth = new AuthService(db, new Pbkdf2PasswordHasherService(), new JwtTokenService(jwtOpts), audit, jwtOpts);

        var studentAuth = await auth.RegisterStudentAsync(
            new RegisterStudentRequest("Priya Menon", "priya.skt@osmania.ac.in", "SanskritPass#1", "Sanskrit Academy OU", "B.A. Sanskrit"),
            "127.0.0.1");
        Assert.Equal("Student", studentAuth.User.Role);

        db.Categories.Add(new Category
        {
            Id = "cat-sanskrit",
            Slug = "sanskrit",
            Name = "Sanskrit Vyakarana",
            Description = "Sanskrit Academy",
            Icon = "book-open",
            ColorVariant = "primary"
        });
        db.Courses.AddRange(
            new Course
            {
                Id = "c-teacher",
                Title = "Faculty Pedagogy",
                Subtitle = "Teachers only",
                Description = "Pedagogy workshop for university teachers.",
                CategoryId = "cat-sanskrit",
                Status = CourseStatus.Published,
                TargetAudienceRole = CourseAudienceRole.Teacher
            },
            new Course
            {
                Id = "c-student",
                Title = "OU Sem-I Sanskrit",
                Subtitle = "Students only",
                Description = "Sanskrit grammar & Sandhulu for UG students.",
                CategoryId = "cat-sanskrit",
                Status = CourseStatus.Published,
                TargetAudienceRole = CourseAudienceRole.Student
            },
            new Course
            {
                Id = "c-both",
                Title = "Spoken Sanskrit Prathama Deeksha",
                Subtitle = "Teachers & Students",
                Description = "Sanskrit Academy spoken Sanskrit track.",
                CategoryId = "cat-sanskrit",
                Status = CourseStatus.Published,
                TargetAudienceRole = CourseAudienceRole.Both
            });
        await db.SaveChangesAsync();

        var courseService = new CourseService(db, audit);
        var forStudents = await courseService.GetAllAsync(true, null, null, CourseAudienceRole.Student);
        var forTeachers = await courseService.GetAllAsync(true, null, null, CourseAudienceRole.Teacher);

        Assert.Equal(2, forStudents.Count);
        Assert.Contains(forStudents, c => c.Id == "c-student");
        Assert.Contains(forStudents, c => c.Id == "c-both");
        Assert.DoesNotContain(forStudents, c => c.Id == "c-teacher");

        Assert.Equal(2, forTeachers.Count);
        Assert.Contains(forTeachers, c => c.Id == "c-teacher");
        Assert.Contains(forTeachers, c => c.Id == "c-both");
    }

    [Fact]
    public async Task TeacherAdminQa_Reviews_CampusPass_And_AdminRoles_Work()
    {
        await using var db = CreateInMemoryDb();
        var audit = new SqlAuditLogger(db);

        db.Users.AddRange(
            new User
            {
                Id = "usr-stu-qa",
                Name = "Arjun Sharma",
                Email = "arjun.qa@osmania.ac.in",
                PasswordHash = "hash",
                Role = UserRole.Student,
                School = "OU Arts College",
                Subject = "Sanskrit",
                Initials = "AS"
            },
            new User
            {
                Id = "usr-ta-1",
                Name = "Prof. Patrick Anthony",
                Email = "ta@osmania.ac.in",
                PasswordHash = "hash",
                Role = UserRole.TeacherAdmin,
                School = "EMRC OU",
                Subject = "Q&A Mentor",
                Initials = "PA"
            });

        db.Courses.Add(new Course
        {
            Id = "crs-qa-1",
            Title = "OU Sem-I Sanskrit",
            Subtitle = "Sandhulu & Shabdas",
            Description = "Complete Sem-I Sanskrit",
            CategoryId = "cat-sanskrit",
            Status = CourseStatus.Published,
            TargetAudienceRole = CourseAudienceRole.Student,
            QaAdminGroupCsv = "Prof. Patrick Anthony"
        });

        db.Enrollments.Add(new Enrollment
        {
            Id = "enr-qa-1",
            TeacherId = "usr-stu-qa",
            CourseId = "crs-qa-1",
            AccessFormat = AccessFormat.Offline,
            IsOfflinePackageDownloaded = true
        });
        await db.SaveChangesAsync();

        var enrollmentService = new EnrollmentService(
            db,
            new AzureBlobStorageService(Options.Create(new AzureBlobOptions())),
            Options.Create(new AzureBlobOptions()));
        var adminOps = new AdminOperationsService(db, audit);

        // 1. Student asks a question, TeacherAdmin answers it
        var asked = await enrollmentService.AskQuestionAsync("crs-qa-1", "les-1", "usr-stu-qa", "Arjun Sharma", "How does Yan Sandhi work?");
        var answered = await enrollmentService.AnswerQuestionAsync(asked.Id, "When i/u/r is followed by a dissimilar vowel, it becomes y/v/r.", "Prof. Patrick Anthony (Teacher Admin)");
        Assert.NotNull(answered.AnsweredAtUtc);
        Assert.Equal("Prof. Patrick Anthony (Teacher Admin)", answered.AnsweredByName);

        // 2. Student posts a rating & review
        var rev = await enrollmentService.AddReviewAsync("crs-qa-1", "usr-stu-qa", "Arjun Sharma", "Student", new CreateCourseReviewRequest(5, "Very clear explanation!"));
        var reviews = await enrollmentService.GetReviewsAsync("crs-qa-1");
        Assert.Single(reviews);
        Assert.Equal(5, rev.Rating);

        // 3. Offline OU Campus Pass generation
        var pass = await enrollmentService.GetCampusPassAsync("usr-stu-qa", "crs-qa-1");
        Assert.StartsWith("OU-PASS-CRS-QA-1-", pass.PassId);

        // 4. Admin updates user role & creates announcement
        var updatedRole = await adminOps.SetUserRoleAsync("usr-stu-qa", UserRole.TeacherAdmin, "usr-admin-1", "admin@osmania.ac.in");
        Assert.Equal("TeacherAdmin", updatedRole.Role);

        var ann = await adminOps.CreateAnnouncementAsync(new CreateAnnouncementRequest("Exam Prep Live", "Join on Zoom", "student"), "usr-admin-1", "admin@osmania.ac.in");
        var announcements = await adminOps.GetAnnouncementsAsync("student");
        Assert.Single(announcements);
        Assert.Equal(ann.Id, announcements[0].Id);
    }
}
