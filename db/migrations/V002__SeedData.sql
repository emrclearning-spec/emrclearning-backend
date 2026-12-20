/* ============================================================================
   EMRC Learning Hub — Seed Reference Data Migration
   Migration: V002__SeedData.sql
   Notes:     Idempotent seed data for PricingSettings, Categories,
              EMRC Osmania University Courses, Modules, Lessons, Quiz Questions,
              and Live Sessions. Demo user credentials are NOT hardcoded in
              production SQL migrations; use DevelopmentSeeder or Admin onboarding.
   ============================================================================ */
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.__SchemaMigrations WHERE MigrationId = N'V002__SeedData')
BEGIN
    BEGIN TRANSACTION;
    BEGIN TRY

        /* 1. Pricing Settings Singleton */
        IF NOT EXISTS (SELECT 1 FROM dbo.PricingSettings WHERE Id = 1)
        BEGIN
            INSERT INTO dbo.PricingSettings (Id, OfflineAddonInr, LiveSeatDefaultInr, PlatformFeePercent)
            VALUES (1, 800.00, 3999.00, 0.00);
        END

        /* 2. Categories */
        MERGE dbo.Categories AS Target
        USING (VALUES
            (N'cat-digital-he', N'digital-higher-ed', N'Digital Higher Ed', N'Viksit Bharat 2047 digital pathways, NEP 2020 pedagogy, and 4-quadrant instructional design.', N'brain-circuit', N'primary', 42),
            (N'cat-writing-comm', N'academic-writing', N'Academic Writing', N'Reader & audience-oriented writing, inquiry-based composition, and communication skills from EMRC OU.', N'book-open', N'secondary', 38),
            (N'cat-social-work', N'social-sciences', N'Social Sciences', N'Social Work Research, Social Welfare Administration, Public Administration & Case Work.', N'users', N'tertiary', 34),
            (N'cat-geography-climate', N'geography-climate', N'Climate & Geography', N'Climate Change, Disaster Risk Reduction, Geography of India & Indian Space Programme.', N'flask-conical', N'primary', 51)
        ) AS Source (Id, Slug, Name, Description, Icon, ColorVariant, VideoCount)
        ON Target.Id = Source.Id
        WHEN NOT MATCHED THEN
            INSERT (Id, Slug, Name, Description, Icon, ColorVariant, VideoCount)
            VALUES (Source.Id, Source.Slug, Source.Name, Source.Description, Source.Icon, Source.ColorVariant, Source.VideoCount);

        /* 3. Initial EMRC Osmania University Courses */
        IF NOT EXISTS (SELECT 1 FROM dbo.Courses WHERE Id = N'crs-1')
        BEGIN
            INSERT INTO dbo.Courses (
                Id, Title, Subtitle, Description, CategoryId, Subcategory,
                TrainerName, TrainerTitle, TrainerBio, TrainerAvatarUrl, TrainerTrainedCount,
                ThumbnailUrl, PromoVideoName, YoutubePlaylistId, YoutubePlaylistUrl,
                DurationLabel, Rating, ReviewCount, EnrolledCount, GradeLevel,
                Language, Difficulty, PdHours, Status, TagsCsv, BadgeLabel, BadgeTone,
                OnlinePriceInr, OfflinePriceInr, LivePriceInr, BasePriceInr, CouponCode,
                LearningObjectivesJson, TargetAudienceJson
            )
            VALUES (
                N'crs-1',
                N'Re-Envisioning Higher Education: Digital Pathways Towards Viksit Bharat 2047',
                N'EMRC Osmania University National Workshop · Technical Sessions & Digital Pedagogy',
                N'Produced by EMRC, Osmania University, Hyderabad. Explore digital higher education transformation, UGC credit integration, and AI-enabled academic delivery across technical sessions led by senior university faculty.',
                N'cat-digital-he',
                N'EMRC National Workshop',
                N'Dr. B. Surendranath Reddy & Prof. Salman Moiz',
                N'Osmania University Faculty Panel',
                N'Senior academic leaders and technical session speakers from Osmania University, Hyderabad & EMRC.',
                N'https://i.ytimg.com/vi/0QBxWMIfL5g/hqdefault.jpg',
                2140,
                N'https://i.ytimg.com/vi/0QBxWMIfL5g/hqdefault.jpg',
                N'EMRC-OU-Viksit-Bharat-2047-Session1.mp4',
                N'PL2pqEe7eXcf7L0dyiRxLStA3thrgZvLJ4',
                N'https://www.youtube.com/playlist?list=PL2pqEe7eXcf7L0dyiRxLStA3thrgZvLJ4',
                N'5h 20m', 4.90, 640, 640, N'UG / PG Faculty · OU Hyderabad',
                N'English', N'Intermediate', 5.50, N'Published', N'featured,popular', N'Online · Offline · Live', N'primary',
                1499.00, 2299.00, 3999.00, 2999.00, N'OU2026',
                N'["Implement EMRC 4-quadrant digital modules in university coursework","Design digital pathways aligned with Viksit Bharat 2047 & TSCHE","Integrate video lectures, e-content, self-assessments & forums"]',
                N'["University & degree college faculty, Board of Studies members, and academic coordinators","Educators preparing digital training modules at EMRC Osmania University"]'
            );

            INSERT INTO dbo.CourseModules (Id, CourseId, Title, SortOrder)
            VALUES
                (N'mod-1-1', N'crs-1', N'1. Inaugural & Digital Education Foundations', 1),
                (N'mod-1-2', N'crs-1', N'2. Technical Sessions: Digital Pedagogy & AI Integration', 2);

            INSERT INTO dbo.CourseLessons (Id, ModuleId, Title, LessonType, DurationLabel, DurationMinutes, SortOrder, IsFreePreview, YoutubeVideoId, PassingScorePercent, Summary)
            VALUES
                (N'les-1-1', N'mod-1-1', N'1. Inaugural Session — Re-Envisioning Higher Education', N'Video', N'28:15', 28, 1, 1, N'0gWXWQepgK8', NULL, N'Opening keynote from EMRC Osmania University.'),
                (N'les-1-2', N'mod-1-1', N'2. Technical Session 1 — Dr. B. Surendranath Reddy', N'Video', N'42:10', 42, 2, 0, N'0QBxWMIfL5g', NULL, N'Curriculum modernization and institutional digital readiness.'),
                (N'les-1-8', N'mod-1-2', N'3. Self-Assessment Test & Faculty PD Certification', N'Quiz', N'2 questions', 15, 3, 0, N'ziXDfFUR2Is', 50, N'Self-assessment quiz for EMRC PD certification.');

            INSERT INTO dbo.QuizQuestions (Id, LessonId, Prompt, OptionsJson, CorrectOptionIndex, Explanation, SortOrder)
            VALUES
                (N'qq-1-1', N'les-1-8', N'Which four quadrants form the EMRC Osmania University digital course framework?', N'["Video Lectures, E-Content, Self-Assessment, and Discussion Forum","Attendance Register, Printed Syllabus, Offline Exam, and Grading Sheet","Live Seminar, Chalkboard Notes, Library Loan, and Internship"]', 0, N'The 4-quadrant model combines video lectures, e-content, self-assessment quizzes, and discussion forums.', 1);

            INSERT INTO dbo.CourseMaterials (Id, CourseId, Title, FileType, SizeLabel, Description)
            VALUES
                (N'mat-1-1', N'crs-1', N'OU-EMRC-4-Quadrant-Guidelines.pdf', N'PDF', N'1.8 MB', N'Official UGC & Osmania University EMRC 4-quadrant production manual.');
        END

        /* 4. Live Session Seed */
        IF NOT EXISTS (SELECT 1 FROM dbo.LiveSessions WHERE Id = N'live-1')
        BEGIN
            INSERT INTO dbo.LiveSessions (
                Id, Title, CourseId, TrainerName, TrainerAvatarUrl,
                ScheduledAtUtc, TimeLabel, DurationMinutes, Capacity,
                SeatPriceInr, MeetingRoomCode, YoutubeVideoId, StreamPlatform, Status
            )
            VALUES (
                N'live-1',
                N'EMRC 4-Quadrant Digital Authoring Clinic (OU Hyderabad)',
                N'crs-1',
                N'Prof. Patrick Anthony',
                N'https://i.ytimg.com/vi/7pWoAQLPqT4/hqdefault.jpg',
                DATEADD(DAY, 1, SYSUTCDATETIME()),
                N'Today · 16:00 IST',
                60, 50, 3999.00, N'OU-EMRC-8042', N'0gWXWQepgK8', N'OU Live Room', N'Live'
            );
        END

        INSERT INTO dbo.__SchemaMigrations (MigrationId, Description)
        VALUES (N'V002__SeedData', N'Initial EMRC Osmania University categories, sample course, quiz, and pricing seed data');

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO
