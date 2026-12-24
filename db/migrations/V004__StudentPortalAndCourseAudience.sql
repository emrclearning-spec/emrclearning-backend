/* ============================================================================
   EMRC Learning Hub — Student Portal & Sanskrit Academy Curriculum Migration
   Migration: V004__StudentPortalAndCourseAudience.sql
   Notes:     Adds Student role support to dbo.Users, TargetAudienceRole
              (Teacher | Student | Both) to dbo.Courses, and seeds
              Sanskrit Academy OU categories & Semester I/II playlists.
   ============================================================================ */
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.__SchemaMigrations WHERE MigrationId = N'V004__StudentPortalAndCourseAudience')
BEGIN
    BEGIN TRANSACTION;
    BEGIN TRY

        /* 1. Allow Student role alongside Teacher and Admin */
        IF OBJECT_ID(N'dbo.CK_Users_Role', N'C') IS NOT NULL
            ALTER TABLE dbo.Users DROP CONSTRAINT CK_Users_Role;

        ALTER TABLE dbo.Users
            ADD CONSTRAINT CK_Users_Role CHECK (Role IN (N'Teacher', N'Student', N'Admin'));

        /* 2. Add TargetAudienceRole to dbo.Courses */
        IF COL_LENGTH(N'dbo.Courses', N'TargetAudienceRole') IS NULL
        BEGIN
            ALTER TABLE dbo.Courses
                ADD TargetAudienceRole NVARCHAR(16) NOT NULL
                    CONSTRAINT DF_Courses_TargetAudienceRole DEFAULT N'Teacher'
                    CONSTRAINT CK_Courses_TargetAudienceRole CHECK (TargetAudienceRole IN (N'Teacher', N'Student', N'Both'));

            CREATE INDEX IX_Courses_Audience_Status ON dbo.Courses (TargetAudienceRole, Status);
        END

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.__SchemaMigrations WHERE MigrationId = N'V004__StudentPortalAndCourseAudience')
BEGIN
    BEGIN TRANSACTION;
    BEGIN TRY

        /* 3. Seed Sanskrit Academy Osmania University Categories */
        MERGE dbo.Categories AS Target
        USING (VALUES
            (N'cat-sanskrit-vyakarana', N'sanskrit-vyakarana', N'Sanskrit Vyakarana & Degree', N'OU Degree Semester I & II Sanskrit grammar, Sandhulu, Shabdas, and exam preparation.', N'book-open', N'primary', 28),
            (N'cat-sanskrit-gita-iks', N'sanskrit-gita-iks', N'Bhagavad Gita & IKS', N'Sanskrit Academy OU programs: Diploma in Bhagavadgeeta, Prathama Deeksha & Indian Knowledge Systems.', N'brain-circuit', N'secondary', 24)
        ) AS Source (Id, Slug, Name, Description, Icon, ColorVariant, VideoCount)
        ON Target.Id = Source.Id
        WHEN NOT MATCHED THEN
            INSERT (Id, Slug, Name, Description, Icon, ColorVariant, VideoCount)
            VALUES (Source.Id, Source.Slug, Source.Name, Source.Description, Source.Icon, Source.ColorVariant, Source.VideoCount);

        /* 4. Seed Student-Targeted Sanskrit Courses */
        IF NOT EXISTS (SELECT 1 FROM dbo.Courses WHERE Id = N'crs-skt-sem1')
        BEGIN
            INSERT INTO dbo.Courses (
                Id, Title, Subtitle, Description, CategoryId, Subcategory,
                TrainerName, TrainerTitle, TrainerBio, TrainerAvatarUrl, TrainerTrainedCount,
                ThumbnailUrl, PromoVideoName, YoutubePlaylistId, YoutubePlaylistUrl,
                DurationLabel, Rating, ReviewCount, EnrolledCount, GradeLevel,
                Language, Difficulty, PdHours, Status, TargetAudienceRole, TagsCsv, BadgeLabel, BadgeTone,
                OnlinePriceInr, OfflinePriceInr, LivePriceInr, BasePriceInr, CouponCode,
                LearningObjectivesJson, TargetAudienceJson
            )
            VALUES (
                N'crs-skt-sem1',
                N'OU Degree 1st Year Semester-I Sanskrit (Grammar, Sandhi & Syllabus)',
                N'Sanskrit Academy & OU Degree Playlist · Syllabus, Question Paper Pattern, Sandhulu & Shabdas',
                N'Structured Osmania University Semester-I Sanskrit video course covering syllabus walkthrough, question paper pattern, Sandhulu, and important Shabdas for exam success.',
                N'cat-sanskrit-vyakarana',
                N'OU Degree Semester-I',
                N'Dr. Padma Shastri',
                N'Sanskrit Academy Faculty, OU Hyderabad',
                N'Sanskrit scholar specializing in Panini Vyakarana and OU undergraduate curriculum.',
                N'https://i.ytimg.com/vi/ahK427f1aRg/hqdefault.jpg',
                1850,
                N'https://i.ytimg.com/vi/ahK427f1aRg/hqdefault.jpg',
                N'OU-Sanskrit-Sem1-Syllabus.mp4',
                N'PL2M28dOfsNxQ_G_QBhq7NSNAN_l_W4x7M',
                N'https://www.youtube.com/playlist?list=PL2M28dOfsNxQ_G_QBhq7NSNAN_l_W4x7M',
                N'3h 15m', 4.90, 420, 420, N'UG Semester-I · B.A / B.Sc / B.Com / BBA',
                N'Sanskrit & English', N'Beginner', 4.00, N'Published', N'Student', N'featured,popular', N'Student · Sem-I', N'primary',
                499.00, 799.00, 1499.00, 999.00, N'SANSKRIT2026',
                N'["Master OU Semester-I Sanskrit syllabus & question paper pattern","Apply Sandhi rules (Sandhulu) accurately in exam answers","Memorize and decline key Shabdas for full grammar marks"]',
                N'["Osmania University B.A., B.Sc., B.Com., and BBA 1st Year Students","Sanskrit beginners preparing for Semester-I examinations"]'
            );

            INSERT INTO dbo.CourseModules (Id, CourseId, Title, SortOrder)
            VALUES (N'mod-skt-1-1', N'crs-skt-sem1', N'1. Syllabus, Pattern & Sanskrit Vyakarana', 1);

            INSERT INTO dbo.CourseLessons (Id, ModuleId, Title, LessonType, DurationLabel, DurationMinutes, SortOrder, IsFreePreview, YoutubeVideoId, Summary)
            VALUES
                (N'les-skt-1-1', N'mod-skt-1-1', N'1. OU Degree 1st Sem Sanskrit Syllabus & Paper Pattern', N'Video', N'18:20', 18, 1, 1, N'ahK427f1aRg', N'Complete overview of OU Semester-I Sanskrit units and marks distribution.'),
                (N'les-skt-1-2', N'mod-skt-1-1', N'2. Sanskrit Sandhulu (सन्धिः) Explained', N'Video', N'24:10', 24, 2, 0, N'nmqNTSyNv1A', N'Step-by-step guide to Swara and Vyanjana Sandhi.'),
                (N'les-skt-1-3', N'mod-skt-1-1', N'3. Important Shabdas (शब्दः) for Exam', N'Video', N'22:45', 23, 3, 0, N'AeGgVnBcy9s', N'Essential noun declensions for Semester-I exams.');
        END

        IF NOT EXISTS (SELECT 1 FROM dbo.Courses WHERE Id = N'crs-skt-sem2')
        BEGIN
            INSERT INTO dbo.Courses (
                Id, Title, Subtitle, Description, CategoryId, Subcategory,
                TrainerName, TrainerTitle, TrainerBio, TrainerAvatarUrl, TrainerTrainedCount,
                ThumbnailUrl, PromoVideoName, YoutubePlaylistId, YoutubePlaylistUrl,
                DurationLabel, Rating, ReviewCount, EnrolledCount, GradeLevel,
                Language, Difficulty, PdHours, Status, TargetAudienceRole, TagsCsv, BadgeLabel, BadgeTone,
                OnlinePriceInr, OfflinePriceInr, LivePriceInr, BasePriceInr, CouponCode,
                LearningObjectivesJson, TargetAudienceJson
            )
            VALUES (
                N'crs-skt-sem2',
                N'Sanskrit Semester-II (B.Sc, B.Com, BBA, B.A — Osmania University)',
                N'OU Semester-II Sanskrit Playlist · Prose, Poetry, Samasa & Exam Preparation',
                N'Dedicated Semester-II Sanskrit preparation for Osmania University B.Sc, B.Com, BBA, and B.A students with subject-wise lessons and exam revision.',
                N'cat-sanskrit-vyakarana',
                N'OU Degree Semester-II',
                N'Prof. Venkata Ramana Acharya',
                N'Senior Sanskrit Scholar, Hyderabad',
                N'Educator guiding undergraduate students in OU Sanskrit prose, poetry, and grammar.',
                N'https://i.ytimg.com/vi/d_bUyzrx6r0/hqdefault.jpg',
                1420,
                N'https://i.ytimg.com/vi/d_bUyzrx6r0/hqdefault.jpg',
                N'OU-Sanskrit-Sem2-Prep.mp4',
                N'PLVyU7M-0hyOo',
                N'https://www.youtube.com/playlist?list=PLVyU7M-0hyOo',
                N'3h 40m', 4.80, 310, 310, N'UG Semester-II · B.Sc / B.Com / BBA / B.A',
                N'Sanskrit & English', N'Intermediate', 4.00, N'Published', N'Student', N'featured,trending', N'Student · Sem-II', N'secondary',
                499.00, 799.00, 1499.00, 999.00, N'SANSKRIT2026',
                N'["Understand Semester-II classical Sanskrit prose and poetry selections","Solve Samasa and grammar exercises confidently"]',
                N'["Osmania University B.Sc., B.Com., BBA, and B.A. Semester-II Students"]'
            );
        END

        INSERT INTO dbo.__SchemaMigrations (MigrationId, Description)
        VALUES (N'V004__StudentPortalAndCourseAudience', N'Added Student role, Course TargetAudienceRole, and Sanskrit Academy OU seed courses');

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO
