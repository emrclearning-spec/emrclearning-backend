using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OULearningHub.Application.Common;
using OULearningHub.Application.Interfaces;
using OULearningHub.Domain.Entities;
using OULearningHub.Domain.Enums;
using OULearningHub.Infrastructure.Payments;
using OULearningHub.Infrastructure.Persistence;
using OULearningHub.Infrastructure.Security;
using OULearningHub.Infrastructure.Services;
using OULearningHub.Infrastructure.Storage;

namespace OULearningHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<AzureBlobOptions>(configuration.GetSection(AzureBlobOptions.SectionName));
        services.Configure<RazorpayOptions>(configuration.GetSection(RazorpayOptions.SectionName));
        services.Configure<ZohoEmailOptions>(configuration.GetSection(ZohoEmailOptions.SectionName));

        var connectionString = configuration.GetConnectionString("AzureSql");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddDbContext<OULearningHubDbContext>(options =>
                options.UseSqlServer(connectionString, sql =>
                {
                    sql.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(10),
                        errorNumbersToAdd: null);
                    sql.CommandTimeout(30);
                }));
        }

        services.AddHttpClient<IRazorpayGatewayService, RazorpayGatewayService>((sp, client) =>
        {
            var baseUrl = configuration[$"{RazorpayOptions.SectionName}:BaseUrl"] ?? "https://api.razorpay.com/v1/";
            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromSeconds(20);
        });

        services.AddSingleton<IPasswordHasherService, Pbkdf2PasswordHasherService>();
        services.AddSingleton<IPasswordTransportCryptoService, RsaPasswordTransportCryptoService>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<IAzureBlobStorageService, AzureBlobStorageService>();
        services.AddHttpClient<IZohoOtpService, ZohoOtpService>();

        services.AddScoped<IAuditLogger, SqlAuditLogger>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ICourseService, CourseService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IEnrollmentService, EnrollmentService>();
        services.AddScoped<ILiveSessionService, LiveSessionService>();
        services.AddScoped<IAdminOperationsService, AdminOperationsService>();

        return services;
    }
}

/// <summary>
/// Idempotent database seeder for SuperAdmin, sample users, categories, courses,
/// enrollments, purchases, live sessions, reviews, and announcements.
/// </summary>
public static class DatabaseSeeder
{
    public static async Task SeedAsync(OULearningHubDbContext db, IPasswordHasherService hasher)
    {
        // 1. Always ensure SuperAdmin (emrclearning@gmail.com / Emrclearning@2026) is provisioned & active
        const string superAdminEmail = "emrclearning@gmail.com";
        var superAdmin = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == superAdminEmail);
        if (superAdmin is null)
        {
            db.Users.Add(new User
            {
                Id = "usr-superadmin-1",
                Name = "EMRC Super Admin",
                Email = superAdminEmail,
                PasswordHash = hasher.HashPassword("Emrclearning@2026"),
                Role = UserRole.SuperAdmin,
                School = "EMRC · Osmania University, Hyderabad",
                Subject = "Platform Super Administrator",
                Initials = "SA",
                Bio = "Super Administrator for EMRC Learning Hub, Osmania University.",
                Status = UserStatus.Active,
                PdHoursTarget = 50m
            });
        }
        else
        {
            superAdmin.Role = UserRole.SuperAdmin;
            superAdmin.Status = UserStatus.Active;
            superAdmin.FailedLoginAttempts = 0;
            superAdmin.LockoutEndUtc = null;
            superAdmin.PasswordHash = hasher.HashPassword("Emrclearning@2026");
            superAdmin.UpdatedAtUtc = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();

        // 2. Seed sample users if missing by email
        var sampleUsers = new[]
        {
            new User
            {
                Id = "usr-teacher-1",
                Name = "Dr. Kavitha Rao",
                Email = "kavitha.rao@osmania.ac.in",
                PasswordHash = hasher.HashPassword("Teacher@123!"),
                Role = UserRole.Teacher,
                School = "University College of Science, OU Hyderabad",
                Subject = "Assistant Professor · Environmental & STEM Studies",
                Initials = "KR",
                Bio = "Faculty member at Osmania University, Hyderabad focusing on EMRC digital pedagogy.",
                Status = UserStatus.Active,
                PdHoursTarget = 40m
            },
            new User
            {
                Id = "usr-student-1",
                Name = "Arjun Sharma",
                Email = "arjun.sharma@osmania.ac.in",
                PasswordHash = hasher.HashPassword("Student@123!"),
                Role = UserRole.Student,
                School = "University College of Arts, OU Hyderabad",
                Subject = "B.A. Sanskrit & Indian Knowledge Systems",
                Initials = "AS",
                Bio = "Undergraduate student pursuing Sanskrit Semester I & II tracks.",
                Status = UserStatus.Active,
                PdHoursTarget = 30m
            },
            new User
            {
                Id = "usr-student-2",
                Name = "Sneha Reddy",
                Email = "sneha.reddy@osmania.ac.in",
                PasswordHash = hasher.HashPassword("Student@123!"),
                Role = UserRole.Student,
                School = "Nizam College, Osmania University",
                Subject = "B.Sc. & Spoken Sanskrit",
                Initials = "SR",
                Bio = "Learner enrolled in Spoken Sanskrit & Indian Knowledge Systems.",
                Status = UserStatus.Active,
                PdHoursTarget = 30m
            },
            new User
            {
                Id = "usr-admin-1",
                Name = "Dr. J. Upendar",
                Email = "emrc.admin@osmania.ac.in",
                PasswordHash = hasher.HashPassword("Admin@123!"),
                Role = UserRole.Admin,
                School = "EMRC · Osmania University, Hyderabad",
                Subject = "EMRC Training Coordinator & Admin",
                Initials = "JU",
                Bio = "Academic Coordinator overseeing EMRC digital trainings and faculty development.",
                Status = UserStatus.Active,
                PdHoursTarget = 50m
            },
            new User
            {
                Id = "usr-tadmin-1",
                Name = "Prof. Patrick Anthony",
                Email = "teacher.admin@emrc.osmania.ac.in",
                PasswordHash = hasher.HashPassword("TeacherAdmin@123!"),
                Role = UserRole.TeacherAdmin,
                School = "EMRC · Osmania University, Hyderabad",
                Subject = "Digital Higher Ed & Video Q&A Mentor",
                Initials = "PA",
                Bio = "Senior Teacher Admin assigned to answer learner Q&A on EMRC 4-quadrant video courses.",
                Status = UserStatus.Active,
                PdHoursTarget = 40m
            },
            new User
            {
                Id = "usr-tadmin-2",
                Name = "Dr. S. Padmavathi",
                Email = "padmavathi.qa@sanskritacademy.net",
                PasswordHash = hasher.HashPassword("TeacherAdmin@123!"),
                Role = UserRole.TeacherAdmin,
                School = "Sanskrit Academy · Osmania University",
                Subject = "Sanskrit Vyakarana & Gita Q&A Mentor",
                Initials = "SP",
                Bio = "Sanskrit scholar answering student questions on Vyakarana and Bhagavadgeeta.",
                Status = UserStatus.Active,
                PdHoursTarget = 40m
            }
        };

        foreach (var candidate in sampleUsers)
        {
            if (!await db.Users.AnyAsync(u => u.Email.ToLower() == candidate.Email.ToLower()))
            {
                db.Users.Add(candidate);
            }
        }
        await db.SaveChangesAsync();

        // 3. Pricing settings singleton
        if (!await db.PricingSettings.AnyAsync(p => p.Id == 1))
        {
            db.PricingSettings.Add(new PricingSettings
            {
                Id = 1,
                OfflineAddonInr = 800m,
                LiveSeatDefaultInr = 3999m,
                PlatformFeePercent = 0m
            });
            await db.SaveChangesAsync();
        }

        // 4. Categories
        var seedCategories = new[]
        {
            new Category { Id = "cat-digital-he", Slug = "digital-higher-ed", Name = "Digital Higher Ed", Description = "Viksit Bharat 2047 digital pathways, NEP 2020 pedagogy, and 4-quadrant instructional design.", Icon = "brain-circuit", ColorVariant = "primary", VideoCount = 42 },
            new Category { Id = "cat-writing-comm", Slug = "academic-writing", Name = "Academic Writing", Description = "Reader & audience-oriented writing, inquiry-based composition, and communication skills from EMRC OU.", Icon = "book-open", ColorVariant = "secondary", VideoCount = 38 },
            new Category { Id = "cat-social-work", Slug = "social-sciences", Name = "Social Sciences", Description = "Social Work Research, Social Welfare Administration, Public Administration & Case Work.", Icon = "users", ColorVariant = "tertiary", VideoCount = 34 },
            new Category { Id = "cat-sanskrit", Slug = "sanskrit-iks", Name = "Sanskrit & IKS", Description = "OU Degree Semester Sanskrit, Spoken Sanskrit, Bhagavadgeeta & Indian Knowledge Systems.", Icon = "sparkles", ColorVariant = "primary", VideoCount = 48 }
        };
        foreach (var cat in seedCategories)
        {
            if (!await db.Categories.AnyAsync(c => c.Id == cat.Id))
            {
                db.Categories.Add(cat);
            }
        }
        await db.SaveChangesAsync();

        // 5. Courses + Modules + Lessons + Materials (if empty)
        if (!await db.Courses.AnyAsync())
        {
            var c1 = new Course
            {
                Id = "crs-1",
                Title = "Re-Envisioning Higher Education: Digital Pathways Towards Viksit Bharat 2047",
                Subtitle = "EMRC Osmania University National Workshop · Technical Sessions & Digital Pedagogy",
                Description = "Produced by EMRC, Osmania University, Hyderabad. Explore digital higher education transformation, UGC credit integration, and AI-enabled academic delivery.",
                CategoryId = "cat-digital-he",
                Subcategory = "EMRC National Workshop",
                TrainerName = "Dr. B. Surendranath Reddy & Prof. Salman Moiz",
                TrainerTitle = "Osmania University Faculty Panel",
                TrainerBio = "Senior academic leaders and technical session speakers from Osmania University, Hyderabad & EMRC.",
                TrainerAvatarUrl = "https://i.ytimg.com/vi/0QBxWMIfL5g/hqdefault.jpg",
                TrainerTrainedCount = 2140,
                ThumbnailUrl = "https://i.ytimg.com/vi/0QBxWMIfL5g/hqdefault.jpg",
                PromoVideoName = "EMRC-OU-Viksit-Bharat-2047-Session1.mp4",
                YoutubePlaylistId = "PL2pqEe7eXcf7L0dyiRxLStA3thrgZvLJ4",
                YoutubePlaylistUrl = "https://www.youtube.com/playlist?list=PL2pqEe7eXcf7L0dyiRxLStA3thrgZvLJ4",
                DurationLabel = "5h 20m",
                Rating = 4.90m,
                ReviewCount = 12,
                EnrolledCount = 640,
                GradeLevel = "UG / PG Faculty · OU Hyderabad",
                Language = "English",
                Difficulty = "Intermediate",
                PdHours = 5.50m,
                Status = CourseStatus.Published,
                TargetAudienceRole = CourseAudienceRole.Teacher,
                QaAdminGroupCsv = "usr-tadmin-1",
                TagsCsv = "featured,popular",
                BadgeLabel = "Online · Offline · Live",
                BadgeTone = "primary",
                OnlinePriceInr = 1499m,
                OfflinePriceInr = 2299m,
                LivePriceInr = 3999m,
                BasePriceInr = 2999m,
                CouponCode = "OU2026",
                LearningObjectivesJson = "[\"Implement EMRC 4-quadrant digital modules\",\"Design NEP 2020 digital pathways\",\"Integrate video lectures and self-assessments\"]",
                TargetAudienceJson = "[\"University & degree college faculty\",\"Educators preparing digital modules at EMRC OU\"]",
                Modules =
                {
                    new CourseModule
                    {
                        Id = "mod-1-1",
                        Title = "1. Inaugural & Digital Education Foundations",
                        SortOrder = 1,
                        Lessons =
                        {
                            new CourseLesson { Id = "les-1-1", Title = "1. Inaugural Session — Re-Envisioning Higher Education", LessonType = LessonType.Video, DurationLabel = "28:15", DurationMinutes = 28, SortOrder = 1, IsFreePreview = true, YoutubeVideoId = "0gWXWQepgK8", Summary = "Opening keynote from EMRC Osmania University." },
                            new CourseLesson { Id = "les-1-2", Title = "2. Technical Session 1 — Dr. B. Surendranath Reddy", LessonType = LessonType.Video, DurationLabel = "42:10", DurationMinutes = 42, SortOrder = 2, IsFreePreview = false, YoutubeVideoId = "0QBxWMIfL5g", Summary = "Curriculum modernization and institutional digital readiness." }
                        }
                    },
                    new CourseModule
                    {
                        Id = "mod-1-2",
                        Title = "2. Assessment & Faculty Certification",
                        SortOrder = 2,
                        Lessons =
                        {
                            new CourseLesson
                            {
                                Id = "les-1-8",
                                Title = "3. Self-Assessment Test & Faculty PD Certification",
                                LessonType = LessonType.Quiz,
                                DurationLabel = "2 questions",
                                DurationMinutes = 15,
                                SortOrder = 3,
                                PassingScorePercent = 50,
                                Summary = "Self-assessment quiz for EMRC PD certification.",
                                QuizQuestions =
                                {
                                    new QuizQuestion { Id = "qq-1-1", Prompt = "Which four quadrants form the EMRC Osmania University digital course framework?", OptionsJson = "[\"Video Lectures, E-Content, Self-Assessment, and Discussion Forum\",\"Attendance Register, Printed Syllabus, Offline Exam, and Grading Sheet\",\"Live Seminar, Chalkboard Notes, Library Loan, and Internship\"]", CorrectOptionIndex = 0, Explanation = "The 4-quadrant model combines video lectures, e-content, self-assessment quizzes, and discussion forums.", SortOrder = 1 }
                                }
                            }
                        }
                    }
                },
                Materials =
                {
                    new CourseMaterial { Id = "mat-1-1", Title = "OU-EMRC-4-Quadrant-Guidelines.pdf", FileType = "PDF", SizeLabel = "1.8 MB", Description = "Official UGC & Osmania University EMRC 4-quadrant production manual." }
                }
            };

            var c2 = new Course
            {
                Id = "crs-2",
                Title = "OU Degree Semester I & II Sanskrit Mastery",
                Subtitle = "Sanskrit Academy OU · Sandhulu, Shabdas, Samasa & Exam Patterns",
                Description = "Complete video lecture series aligned with Osmania University B.A./B.Sc./B.Com./BBA Sanskrit syllabus.",
                CategoryId = "cat-sanskrit",
                Subcategory = "OU Degree Sanskrit",
                TrainerName = "Dr. S. Padmavathi",
                TrainerTitle = "Senior Sanskrit Faculty · OU Hyderabad",
                TrainerBio = "Sanskrit Academy educator specializing in OU Degree grammar, poetry, and prose.",
                TrainerAvatarUrl = "https://i.ytimg.com/vi/0gWXWQepgK8/hqdefault.jpg",
                TrainerTrainedCount = 3420,
                ThumbnailUrl = "https://i.ytimg.com/vi/0gWXWQepgK8/hqdefault.jpg",
                PromoVideoName = "OU-Sanskrit-Intro.mp4",
                YoutubePlaylistId = "PL2M28dOfsNxQ_G_QBhq7NSNAN_l_W4x7M",
                YoutubePlaylistUrl = "https://www.youtube.com/playlist?list=PL2M28dOfsNxQ_G_QBhq7NSNAN_l_W4x7M",
                DurationLabel = "6h 10m",
                Rating = 4.95m,
                ReviewCount = 18,
                EnrolledCount = 920,
                GradeLevel = "UG Semester I & II Students",
                Language = "Sanskrit / English / Telugu",
                Difficulty = "Beginner",
                PdHours = 6.00m,
                Status = CourseStatus.Published,
                TargetAudienceRole = CourseAudienceRole.Student,
                QaAdminGroupCsv = "usr-tadmin-2",
                TagsCsv = "sanskrit,student,popular",
                BadgeLabel = "Student Track · OU",
                BadgeTone = "secondary",
                OnlinePriceInr = 499m,
                OfflinePriceInr = 1299m,
                LivePriceInr = 1999m,
                BasePriceInr = 999m,
                CouponCode = "SANSKRIT26",
                LearningObjectivesJson = "[\"Master OU Degree Sanskrit Sandhulu and Shabdas\",\"Solve model question papers confidently\"]",
                TargetAudienceJson = "[\"B.A., B.Sc., B.Com. & BBA Semester I & II students\"]",
                Modules =
                {
                    new CourseModule
                    {
                        Id = "mod-2-1",
                        Title = "1. Sanskrit Grammar Foundations",
                        SortOrder = 1,
                        Lessons =
                        {
                            new CourseLesson { Id = "les-2-1", Title = "1. Swara Sandhi & Vyanjana Sandhi", LessonType = LessonType.Video, DurationLabel = "34:20", DurationMinutes = 34, SortOrder = 1, IsFreePreview = true, YoutubeVideoId = "0gWXWQepgK8", Summary = "Core Sandhi rules with OU exam examples." },
                            new CourseLesson { Id = "les-2-2", Title = "2. Shabda Roopani & Dhatu Roopani", LessonType = LessonType.Video, DurationLabel = "39:00", DurationMinutes = 39, SortOrder = 2, IsFreePreview = false, YoutubeVideoId = "0QBxWMIfL5g", Summary = "Noun declensions and verb conjugations." }
                        }
                    }
                }
            };

            db.Courses.AddRange(c1, c2);
            await db.SaveChangesAsync();
        }

        // 6. Seed Live Sessions if empty
        if (!await db.LiveSessions.AnyAsync())
        {
            db.LiveSessions.AddRange(
                new LiveSession
                {
                    Id = "live-1",
                    Title = "NEP 2020 4-Quadrant MOOC Production Clinic",
                    CourseId = "crs-1",
                    TrainerName = "Prof. Salman Moiz",
                    TrainerAvatarUrl = "https://i.ytimg.com/vi/0QBxWMIfL5g/hqdefault.jpg",
                    ScheduledAtUtc = DateTime.UtcNow.AddDays(3),
                    TimeLabel = "10:30 AM – 12:00 PM IST",
                    DurationMinutes = 90,
                    Capacity = 100,
                    SeatPriceInr = 0m,
                    MeetingRoomCode = "EMRC-OU-2026",
                    StreamPlatform = "Zoom",
                    MeetingUrl = "https://zoom.us/j/99900011122",
                    Status = LiveSessionStatus.Upcoming
                },
                new LiveSession
                {
                    Id = "live-2",
                    Title = "OU Semester Sanskrit Doubt Clearing & Model Paper Walkthrough",
                    CourseId = "crs-2",
                    TrainerName = "Dr. S. Padmavathi",
                    TrainerAvatarUrl = "https://i.ytimg.com/vi/0gWXWQepgK8/hqdefault.jpg",
                    ScheduledAtUtc = DateTime.UtcNow.AddDays(5),
                    TimeLabel = "04:00 PM – 05:15 PM IST",
                    DurationMinutes = 75,
                    Capacity = 150,
                    SeatPriceInr = 0m,
                    MeetingRoomCode = "SANSKRIT-OU-26",
                    StreamPlatform = "Google Meet",
                    MeetingUrl = "https://meet.google.com/ou-sanskrit-live",
                    Status = LiveSessionStatus.Upcoming
                }
            );
            await db.SaveChangesAsync();
        }

        // 7. Seed sample Enrollment, Purchase, Review, Announcement & Notification
        if (!await db.Enrollments.AnyAsync())
        {
            db.Enrollments.AddRange(
                new Enrollment
                {
                    Id = "enr-seed-1",
                    TeacherId = "usr-teacher-1",
                    CourseId = "crs-1",
                    AccessFormat = AccessFormat.Offline,
                    LastLessonId = "les-1-1",
                    ProgressPercent = 50,
                    CertificateCode = "EMRC-OU-2026-KR01"
                },
                new Enrollment
                {
                    Id = "enr-seed-2",
                    TeacherId = "usr-student-1",
                    CourseId = "crs-2",
                    AccessFormat = AccessFormat.Online,
                    LastLessonId = "les-2-1",
                    ProgressPercent = 50
                }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.Purchases.AnyAsync())
        {
            db.Purchases.AddRange(
                new Purchase
                {
                    Id = "pur-seed-1",
                    Reference = "OU-2026-0001",
                    TeacherId = "usr-teacher-1",
                    CourseId = "crs-1",
                    AccessFormat = AccessFormat.Offline,
                    AmountPaise = 229900,
                    PlatformFeePaise = 0,
                    Currency = "INR",
                    Status = PurchaseStatus.Paid,
                    PaidAtUtc = DateTime.UtcNow.AddDays(-2)
                },
                new Purchase
                {
                    Id = "pur-seed-2",
                    Reference = "OU-2026-0002",
                    TeacherId = "usr-student-1",
                    CourseId = "crs-2",
                    AccessFormat = AccessFormat.Online,
                    AmountPaise = 49900,
                    PlatformFeePaise = 0,
                    Currency = "INR",
                    Status = PurchaseStatus.Paid,
                    PaidAtUtc = DateTime.UtcNow.AddDays(-1)
                }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.Announcements.AnyAsync())
        {
            db.Announcements.AddRange(
                new Announcement { Id = "ann-seed-1", Title = "EMRC Summer Faculty Workshop Open", Message = "Registrations are open for the Viksit Bharat 2047 Digital Pedagogy workshop at Osmania University.", Audience = "teacher", IsActive = true },
                new Announcement { Id = "ann-seed-2", Title = "Sanskrit Sem I & II Live Doubt Session", Message = "Join Dr. S. Padmavathi this Friday at 4:00 PM IST for model question paper revision.", Audience = "student", IsActive = true }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.CourseReviews.AnyAsync())
        {
            db.CourseReviews.AddRange(
                new CourseReview { Id = "rev-seed-1", CourseId = "crs-1", AuthorUserId = "usr-teacher-1", AuthorName = "Dr. Kavitha Rao", AuthorRoleLabel = "Teacher", Rating = 5, Comment = "Very clear 4-quadrant pedagogy guidelines for Osmania University faculty." },
                new CourseReview { Id = "rev-seed-2", CourseId = "crs-2", AuthorUserId = "usr-student-1", AuthorName = "Arjun Sharma", AuthorRoleLabel = "Student", Rating = 5, Comment = "Sandhi rules and OU model paper explanations are super helpful!" }
            );
            await db.SaveChangesAsync();
        }
    }
}

public static class DevelopmentUserSeeder
{
    public static Task SeedAsync(OULearningHubDbContext db, IPasswordHasherService hasher) =>
        DatabaseSeeder.SeedAsync(db, hasher);
}
