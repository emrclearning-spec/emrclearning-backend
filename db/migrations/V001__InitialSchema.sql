/* ============================================================================
   EMRC Learning Hub — DB-First Authoritative Azure SQL Schema Migration
   Migration: V001__InitialSchema.sql
   Target:    Azure SQL Database / SQL Server 2019+
   Notes:     Strictly defines Teacher & Admin roles (no student role),
              INR/paise financial integrity, Razorpay webhook idempotency,
              Azure Blob Storage references, and security audit logging.
   ============================================================================ */
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.__SchemaMigrations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.__SchemaMigrations (
        MigrationId     NVARCHAR(120)  NOT NULL CONSTRAINT PK_SchemaMigrations PRIMARY KEY,
        Description     NVARCHAR(256)  NOT NULL,
        AppliedAtUtc    DATETIME2(3)   NOT NULL CONSTRAINT DF_SchemaMigrations_AppliedAt DEFAULT SYSUTCDATETIME()
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.__SchemaMigrations WHERE MigrationId = N'V001__InitialSchema')
BEGIN
    BEGIN TRANSACTION;
    BEGIN TRY

        /* 1. Users & Authentication (Teacher & Admin only) */
        CREATE TABLE dbo.Users (
            Id                   NVARCHAR(64)   NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
            Name                 NVARCHAR(160)  NOT NULL,
            Email                NVARCHAR(256)  NOT NULL,
            PasswordHash         NVARCHAR(512)  NOT NULL,
            Role                 NVARCHAR(16)   NOT NULL CONSTRAINT CK_Users_Role CHECK (Role IN (N'Teacher', N'Admin')),
            School               NVARCHAR(240)  NOT NULL,
            Subject              NVARCHAR(160)  NOT NULL,
            AvatarBlobUrl        NVARCHAR(1024) NULL,
            Initials             NVARCHAR(8)    NOT NULL,
            Bio                  NVARCHAR(1000) NOT NULL CONSTRAINT DF_Users_Bio DEFAULT N'',
            Status               NVARCHAR(16)   NOT NULL CONSTRAINT DF_Users_Status DEFAULT N'Active' CONSTRAINT CK_Users_Status CHECK (Status IN (N'Active', N'Blocked')),
            PdHoursTarget        DECIMAL(5,2)   NOT NULL CONSTRAINT DF_Users_PdTarget DEFAULT 40.00,
            FailedLoginAttempts  INT            NOT NULL CONSTRAINT DF_Users_FailedAttempts DEFAULT 0,
            LockoutEndUtc        DATETIME2(3)   NULL,
            JoinedAtUtc          DATETIME2(3)   NOT NULL CONSTRAINT DF_Users_JoinedAt DEFAULT SYSUTCDATETIME(),
            CreatedAtUtc         DATETIME2(3)   NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT SYSUTCDATETIME(),
            UpdatedAtUtc         DATETIME2(3)   NOT NULL CONSTRAINT DF_Users_UpdatedAt DEFAULT SYSUTCDATETIME(),
            RowVer               ROWVERSION     NOT NULL
        );
        CREATE UNIQUE INDEX UX_Users_Email ON dbo.Users (Email);
        CREATE INDEX IX_Users_Role_Status ON dbo.Users (Role, Status);

        /* 2. Refresh Tokens (hashed SHA-256 tokens for rotation & revocation) */
        CREATE TABLE dbo.RefreshTokens (
            Id                   UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_RefreshTokens PRIMARY KEY DEFAULT NEWID(),
            UserId               NVARCHAR(64)     NOT NULL CONSTRAINT FK_RefreshTokens_Users FOREIGN KEY REFERENCES dbo.Users(Id) ON DELETE CASCADE,
            TokenHash            CHAR(64)         NOT NULL,
            ExpiresAtUtc         DATETIME2(3)     NOT NULL,
            CreatedAtUtc         DATETIME2(3)     NOT NULL CONSTRAINT DF_RefreshTokens_CreatedAt DEFAULT SYSUTCDATETIME(),
            CreatedByIp          NVARCHAR(64)     NULL,
            RevokedAtUtc         DATETIME2(3)     NULL,
            ReplacedByTokenHash  CHAR(64)         NULL
        );
        CREATE UNIQUE INDEX UX_RefreshTokens_TokenHash ON dbo.RefreshTokens (TokenHash);
        CREATE INDEX IX_RefreshTokens_UserId ON dbo.RefreshTokens (UserId);

        /* 3. Training Categories */
        CREATE TABLE dbo.Categories (
            Id            NVARCHAR(64)   NOT NULL CONSTRAINT PK_Categories PRIMARY KEY,
            Slug          NVARCHAR(100)  NOT NULL,
            Name          NVARCHAR(120)  NOT NULL,
            Description   NVARCHAR(500)  NOT NULL,
            Icon          NVARCHAR(64)   NOT NULL,
            ColorVariant  NVARCHAR(16)   NOT NULL CONSTRAINT CK_Categories_Color CHECK (ColorVariant IN (N'primary', N'secondary', N'tertiary')),
            VideoCount    INT            NOT NULL CONSTRAINT DF_Categories_VideoCount DEFAULT 0,
            CreatedAtUtc  DATETIME2(3)   NOT NULL CONSTRAINT DF_Categories_CreatedAt DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_Categories_Slug ON dbo.Categories (Slug);

        /* 4. Training Courses */
        CREATE TABLE dbo.Courses (
            Id                      NVARCHAR(64)    NOT NULL CONSTRAINT PK_Courses PRIMARY KEY,
            Title                   NVARCHAR(240)   NOT NULL,
            Subtitle                NVARCHAR(360)   NOT NULL,
            Description             NVARCHAR(MAX)   NOT NULL,
            CategoryId              NVARCHAR(64)    NOT NULL CONSTRAINT FK_Courses_Categories FOREIGN KEY REFERENCES dbo.Categories(Id),
            Subcategory             NVARCHAR(120)   NOT NULL,
            TrainerName             NVARCHAR(160)   NOT NULL,
            TrainerTitle            NVARCHAR(200)   NOT NULL,
            TrainerBio              NVARCHAR(1000)  NOT NULL,
            TrainerAvatarUrl        NVARCHAR(1024)  NOT NULL,
            TrainerTrainedCount     INT             NOT NULL CONSTRAINT DF_Courses_TrainedCount DEFAULT 0,
            ThumbnailBlobPath       NVARCHAR(512)   NULL,
            ThumbnailUrl            NVARCHAR(1024)  NOT NULL,
            PromoVideoBlobPath      NVARCHAR(512)   NULL,
            PromoVideoName          NVARCHAR(240)   NOT NULL,
            YoutubePlaylistId       NVARCHAR(128)   NULL,
            YoutubePlaylistUrl      NVARCHAR(512)   NULL,
            DurationLabel           NVARCHAR(64)    NOT NULL,
            Rating                  DECIMAL(3,2)    NOT NULL CONSTRAINT DF_Courses_Rating DEFAULT 4.90,
            ReviewCount             INT             NOT NULL CONSTRAINT DF_Courses_ReviewCount DEFAULT 0,
            EnrolledCount           INT             NOT NULL CONSTRAINT DF_Courses_EnrolledCount DEFAULT 0,
            GradeLevel              NVARCHAR(160)   NOT NULL,
            Language                NVARCHAR(64)    NOT NULL CONSTRAINT DF_Courses_Language DEFAULT N'English',
            Difficulty              NVARCHAR(24)    NOT NULL CONSTRAINT CK_Courses_Difficulty CHECK (Difficulty IN (N'Beginner', N'Intermediate', N'Advanced')),
            PdHours                 DECIMAL(5,2)    NOT NULL CONSTRAINT DF_Courses_PdHours DEFAULT 4.00,
            Status                  NVARCHAR(24)    NOT NULL CONSTRAINT DF_Courses_Status DEFAULT N'Draft' CONSTRAINT CK_Courses_Status CHECK (Status IN (N'Published', N'Pending', N'Draft', N'Archived')),
            TagsCsv                 NVARCHAR(120)   NOT NULL CONSTRAINT DF_Courses_TagsCsv DEFAULT N'',
            BadgeLabel              NVARCHAR(80)    NOT NULL,
            BadgeTone               NVARCHAR(24)    NOT NULL CONSTRAINT CK_Courses_BadgeTone CHECK (BadgeTone IN (N'primary', N'secondary', N'success')),
            OnlinePriceInr          DECIMAL(12,2)   NOT NULL CONSTRAINT CK_Courses_OnlinePrice CHECK (OnlinePriceInr >= 0),
            OfflinePriceInr         DECIMAL(12,2)   NOT NULL CONSTRAINT CK_Courses_OfflinePrice CHECK (OfflinePriceInr >= 0),
            LivePriceInr            DECIMAL(12,2)   NOT NULL CONSTRAINT CK_Courses_LivePrice CHECK (LivePriceInr >= 0),
            BasePriceInr            DECIMAL(12,2)   NOT NULL CONSTRAINT CK_Courses_BasePrice CHECK (BasePriceInr >= 0),
            CouponCode              NVARCHAR(32)    NULL,
            LearningObjectivesJson  NVARCHAR(MAX)   NOT NULL CONSTRAINT DF_Courses_Objectives DEFAULT N'[]',
            TargetAudienceJson      NVARCHAR(MAX)   NOT NULL CONSTRAINT DF_Courses_Audience DEFAULT N'[]',
            CreatedByUserId         NVARCHAR(64)    NULL CONSTRAINT FK_Courses_CreatedBy FOREIGN KEY REFERENCES dbo.Users(Id),
            CreatedAtUtc            DATETIME2(3)    NOT NULL CONSTRAINT DF_Courses_CreatedAt DEFAULT SYSUTCDATETIME(),
            UpdatedAtUtc            DATETIME2(3)    NOT NULL CONSTRAINT DF_Courses_UpdatedAt DEFAULT SYSUTCDATETIME(),
            RowVer                  ROWVERSION      NOT NULL
        );
        CREATE INDEX IX_Courses_Status_Category ON dbo.Courses (Status, CategoryId);

        /* 5. Course Modules */
        CREATE TABLE dbo.CourseModules (
            Id         NVARCHAR(64)  NOT NULL CONSTRAINT PK_CourseModules PRIMARY KEY,
            CourseId   NVARCHAR(64)  NOT NULL CONSTRAINT FK_CourseModules_Courses FOREIGN KEY REFERENCES dbo.Courses(Id) ON DELETE CASCADE,
            Title      NVARCHAR(240) NOT NULL,
            SortOrder  INT           NOT NULL CONSTRAINT DF_CourseModules_SortOrder DEFAULT 0
        );
        CREATE INDEX IX_CourseModules_Course_Sort ON dbo.CourseModules (CourseId, SortOrder);

        /* 6. Course Lessons (Video, PDF, Quiz) */
        CREATE TABLE dbo.CourseLessons (
            Id                   NVARCHAR(64)   NOT NULL CONSTRAINT PK_CourseLessons PRIMARY KEY,
            ModuleId             NVARCHAR(64)   NOT NULL CONSTRAINT FK_CourseLessons_Modules FOREIGN KEY REFERENCES dbo.CourseModules(Id) ON DELETE CASCADE,
            Title                NVARCHAR(240)  NOT NULL,
            LessonType           NVARCHAR(16)   NOT NULL CONSTRAINT CK_CourseLessons_Type CHECK (LessonType IN (N'Video', N'Pdf', N'Quiz')),
            DurationLabel        NVARCHAR(64)   NOT NULL,
            DurationMinutes      INT            NOT NULL CONSTRAINT DF_CourseLessons_Minutes DEFAULT 15,
            SortOrder            INT            NOT NULL CONSTRAINT DF_CourseLessons_SortOrder DEFAULT 0,
            IsFreePreview        BIT            NOT NULL CONSTRAINT DF_CourseLessons_FreePreview DEFAULT 0,
            FileSizeLabel        NVARCHAR(32)   NULL,
            Summary              NVARCHAR(1000) NULL,
            YoutubeVideoId       NVARCHAR(64)   NULL,
            VideoBlobPath        NVARCHAR(512)  NULL,
            PdfBlobPath          NVARCHAR(512)  NULL,
            QuizUrl              NVARCHAR(1024) NULL,
            PassingScorePercent  INT            NULL CONSTRAINT CK_CourseLessons_PassScore CHECK (PassingScorePercent IS NULL OR (PassingScorePercent BETWEEN 10 AND 100))
        );
        CREATE INDEX IX_CourseLessons_Module_Sort ON dbo.CourseLessons (ModuleId, SortOrder);

        /* 7. Quiz Questions */
        CREATE TABLE dbo.QuizQuestions (
            Id                  NVARCHAR(64)   NOT NULL CONSTRAINT PK_QuizQuestions PRIMARY KEY,
            LessonId            NVARCHAR(64)   NOT NULL CONSTRAINT FK_QuizQuestions_Lessons FOREIGN KEY REFERENCES dbo.CourseLessons(Id) ON DELETE CASCADE,
            Prompt              NVARCHAR(1000) NOT NULL,
            OptionsJson         NVARCHAR(MAX)  NOT NULL,
            CorrectOptionIndex  INT            NOT NULL CONSTRAINT CK_QuizQuestions_OptIdx CHECK (CorrectOptionIndex >= 0),
            Explanation         NVARCHAR(1000) NULL,
            SortOrder           INT            NOT NULL CONSTRAINT DF_QuizQuestions_SortOrder DEFAULT 0
        );
        CREATE INDEX IX_QuizQuestions_Lesson ON dbo.QuizQuestions (LessonId, SortOrder);

        /* 8. Course Downloadable Materials */
        CREATE TABLE dbo.CourseMaterials (
            Id           NVARCHAR(64)  NOT NULL CONSTRAINT PK_CourseMaterials PRIMARY KEY,
            CourseId     NVARCHAR(64)  NOT NULL CONSTRAINT FK_CourseMaterials_Courses FOREIGN KEY REFERENCES dbo.Courses(Id) ON DELETE CASCADE,
            Title        NVARCHAR(240) NOT NULL,
            FileType     NVARCHAR(16)  NOT NULL CONSTRAINT CK_CourseMaterials_Type CHECK (FileType IN (N'PDF', N'DOCX', N'PPTX', N'ZIP')),
            SizeLabel    NVARCHAR(32)  NOT NULL,
            Description  NVARCHAR(500) NOT NULL,
            BlobPath     NVARCHAR(512) NULL
        );
        CREATE INDEX IX_CourseMaterials_Course ON dbo.CourseMaterials (CourseId);

        /* 9. Teacher Enrollments */
        CREATE TABLE dbo.Enrollments (
            Id                          NVARCHAR(64)  NOT NULL CONSTRAINT PK_Enrollments PRIMARY KEY,
            TeacherId                   NVARCHAR(64)  NOT NULL CONSTRAINT FK_Enrollments_Users FOREIGN KEY REFERENCES dbo.Users(Id),
            CourseId                    NVARCHAR(64)  NOT NULL CONSTRAINT FK_Enrollments_Courses FOREIGN KEY REFERENCES dbo.Courses(Id),
            AccessFormat                NVARCHAR(16)  NOT NULL CONSTRAINT CK_Enrollments_Format CHECK (AccessFormat IN (N'Online', N'Offline', N'Live')),
            LastLessonId                NVARCHAR(64)  NULL,
            ProgressPercent             INT           NOT NULL CONSTRAINT DF_Enrollments_Progress DEFAULT 0 CONSTRAINT CK_Enrollments_Progress CHECK (ProgressPercent BETWEEN 0 AND 100),
            IsOfflinePackageDownloaded  BIT           NOT NULL CONSTRAINT DF_Enrollments_Offline DEFAULT 0,
            OfflineBundleBlobPath       NVARCHAR(512) NULL,
            CertificateCode             NVARCHAR(64)  NULL,
            EnrolledAtUtc               DATETIME2(3)  NOT NULL CONSTRAINT DF_Enrollments_EnrolledAt DEFAULT SYSUTCDATETIME(),
            CompletedAtUtc              DATETIME2(3)  NULL
        );
        CREATE UNIQUE INDEX UX_Enrollments_Teacher_Course ON dbo.Enrollments (TeacherId, CourseId);
        CREATE UNIQUE INDEX UX_Enrollments_CertificateCode ON dbo.Enrollments (CertificateCode) WHERE CertificateCode IS NOT NULL;

        /* 10. Lesson-Level Progress, Offline Flags & Bookmarks */
        CREATE TABLE dbo.EnrollmentLessonProgress (
            EnrollmentId          NVARCHAR(64) NOT NULL CONSTRAINT FK_ELP_Enrollments FOREIGN KEY REFERENCES dbo.Enrollments(Id) ON DELETE CASCADE,
            LessonId              NVARCHAR(64) NOT NULL CONSTRAINT FK_ELP_Lessons FOREIGN KEY REFERENCES dbo.CourseLessons(Id) ON DELETE CASCADE,
            IsCompleted           BIT          NOT NULL CONSTRAINT DF_ELP_Completed DEFAULT 0,
            IsOfflineDownloaded   BIT          NOT NULL CONSTRAINT DF_ELP_Offline DEFAULT 0,
            IsBookmarked          BIT          NOT NULL CONSTRAINT DF_ELP_Bookmarked DEFAULT 0,
            LastQuizScorePercent  INT          NULL,
            UpdatedAtUtc          DATETIME2(3) NOT NULL CONSTRAINT DF_ELP_UpdatedAt DEFAULT SYSUTCDATETIME(),
            CONSTRAINT PK_EnrollmentLessonProgress PRIMARY KEY (EnrollmentId, LessonId)
        );

        /* 11. Purchases & Razorpay Transactions (INR stored in exact paise) */
        CREATE TABLE dbo.Purchases (
            Id                 NVARCHAR(64)  NOT NULL CONSTRAINT PK_Purchases PRIMARY KEY,
            Reference          NVARCHAR(64)  NOT NULL,
            TeacherId          NVARCHAR(64)  NOT NULL CONSTRAINT FK_Purchases_Users FOREIGN KEY REFERENCES dbo.Users(Id),
            CourseId           NVARCHAR(64)  NOT NULL CONSTRAINT FK_Purchases_Courses FOREIGN KEY REFERENCES dbo.Courses(Id),
            AccessFormat       NVARCHAR(16)  NOT NULL CONSTRAINT CK_Purchases_Format CHECK (AccessFormat IN (N'Online', N'Offline', N'Live')),
            AmountPaise        BIGINT        NOT NULL CONSTRAINT CK_Purchases_Amount CHECK (AmountPaise >= 0),
            PlatformFeePaise   BIGINT        NOT NULL CONSTRAINT DF_Purchases_Fee DEFAULT 0 CONSTRAINT CK_Purchases_Fee CHECK (PlatformFeePaise >= 0),
            Currency           CHAR(3)       NOT NULL CONSTRAINT DF_Purchases_Currency DEFAULT 'INR' CONSTRAINT CK_Purchases_Currency CHECK (Currency = 'INR'),
            Status             NVARCHAR(24)  NOT NULL CONSTRAINT CK_Purchases_Status CHECK (Status IN (N'Created', N'Paid', N'Pending', N'Failed', N'RefundRequested', N'Refunded')),
            RazorpayOrderId    NVARCHAR(128) NULL,
            RazorpayPaymentId  NVARCHAR(128) NULL,
            RazorpaySignature  NVARCHAR(256) NULL,
            IdempotencyKey     NVARCHAR(128) NULL,
            CreatedAtUtc       DATETIME2(3)  NOT NULL CONSTRAINT DF_Purchases_CreatedAt DEFAULT SYSUTCDATETIME(),
            PaidAtUtc          DATETIME2(3)  NULL,
            RowVer             ROWVERSION    NOT NULL
        );
        CREATE UNIQUE INDEX UX_Purchases_Reference ON dbo.Purchases (Reference);
        CREATE UNIQUE INDEX UX_Purchases_RazorpayOrder ON dbo.Purchases (RazorpayOrderId) WHERE RazorpayOrderId IS NOT NULL;
        CREATE UNIQUE INDEX UX_Purchases_RazorpayPayment ON dbo.Purchases (RazorpayPaymentId) WHERE RazorpayPaymentId IS NOT NULL;
        CREATE UNIQUE INDEX UX_Purchases_Idempotency ON dbo.Purchases (IdempotencyKey) WHERE IdempotencyKey IS NOT NULL;
        CREATE INDEX IX_Purchases_Teacher_Status ON dbo.Purchases (TeacherId, Status);

        /* 12. Razorpay Webhook Idempotency Log */
        CREATE TABLE dbo.PaymentWebhookEvents (
            Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_PaymentWebhookEvents PRIMARY KEY DEFAULT NEWID(),
            EventId            NVARCHAR(128)    NOT NULL,
            EventType          NVARCHAR(128)    NOT NULL,
            RazorpayOrderId    NVARCHAR(128)    NULL,
            RazorpayPaymentId  NVARCHAR(128)    NULL,
            PayloadHash        CHAR(64)         NOT NULL,
            ProcessedAtUtc     DATETIME2(3)     NOT NULL CONSTRAINT DF_Webhook_ProcessedAt DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_PaymentWebhookEvents_EventId ON dbo.PaymentWebhookEvents (EventId);

        /* 13. Live Training Sessions & Bookings */
        CREATE TABLE dbo.LiveSessions (
            Id               NVARCHAR(64)   NOT NULL CONSTRAINT PK_LiveSessions PRIMARY KEY,
            Title            NVARCHAR(240)  NOT NULL,
            CourseId         NVARCHAR(64)   NOT NULL CONSTRAINT FK_LiveSessions_Courses FOREIGN KEY REFERENCES dbo.Courses(Id),
            TrainerName      NVARCHAR(160)  NOT NULL,
            TrainerAvatarUrl NVARCHAR(1024) NOT NULL,
            ScheduledAtUtc   DATETIME2(3)   NOT NULL,
            TimeLabel        NVARCHAR(80)   NOT NULL,
            DurationMinutes  INT            NOT NULL CONSTRAINT CK_LiveSessions_Duration CHECK (DurationMinutes >= 15),
            Capacity         INT            NOT NULL CONSTRAINT CK_LiveSessions_Capacity CHECK (Capacity >= 1),
            SeatPriceInr     DECIMAL(12,2)  NOT NULL CONSTRAINT CK_LiveSessions_Price CHECK (SeatPriceInr >= 0),
            MeetingRoomCode  NVARCHAR(64)   NOT NULL,
            YoutubeVideoId   NVARCHAR(64)   NULL,
            StreamPlatform   NVARCHAR(64)   NOT NULL CONSTRAINT DF_LiveSessions_Platform DEFAULT N'OU Live Room',
            MeetingUrl       NVARCHAR(1024) NULL,
            Status           NVARCHAR(24)   NOT NULL CONSTRAINT CK_LiveSessions_Status CHECK (Status IN (N'Upcoming', N'Live', N'Completed')),
            CreatedAtUtc     DATETIME2(3)   NOT NULL CONSTRAINT DF_LiveSessions_CreatedAt DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_LiveSessions_RoomCode ON dbo.LiveSessions (MeetingRoomCode);

        CREATE TABLE dbo.LiveSessionBookings (
            LiveSessionId  NVARCHAR(64) NOT NULL CONSTRAINT FK_LSB_Sessions FOREIGN KEY REFERENCES dbo.LiveSessions(Id) ON DELETE CASCADE,
            TeacherId      NVARCHAR(64) NOT NULL CONSTRAINT FK_LSB_Users FOREIGN KEY REFERENCES dbo.Users(Id),
            BookedAtUtc    DATETIME2(3) NOT NULL CONSTRAINT DF_LSB_BookedAt DEFAULT SYSUTCDATETIME(),
            CONSTRAINT PK_LiveSessionBookings PRIMARY KEY (LiveSessionId, TeacherId)
        );

        /* 14. Teacher Notes, Q&A, Notifications, Pricing Settings, Security Audit Log */
        CREATE TABLE dbo.ReflectionNotes (
            Id              NVARCHAR(64)   NOT NULL CONSTRAINT PK_ReflectionNotes PRIMARY KEY,
            CourseId        NVARCHAR(64)   NOT NULL CONSTRAINT FK_Notes_Courses FOREIGN KEY REFERENCES dbo.Courses(Id) ON DELETE CASCADE,
            LessonId        NVARCHAR(64)   NOT NULL,
            TeacherId       NVARCHAR(64)   NOT NULL CONSTRAINT FK_Notes_Users FOREIGN KEY REFERENCES dbo.Users(Id),
            TimestampLabel  NVARCHAR(32)   NOT NULL,
            Content         NVARCHAR(2000) NOT NULL,
            CreatedAtUtc    DATETIME2(3)   NOT NULL CONSTRAINT DF_Notes_CreatedAt DEFAULT SYSUTCDATETIME()
        );
        CREATE INDEX IX_Notes_Course_Teacher ON dbo.ReflectionNotes (CourseId, TeacherId);

        CREATE TABLE dbo.CourseQuestions (
            Id              NVARCHAR(64)   NOT NULL CONSTRAINT PK_CourseQuestions PRIMARY KEY,
            CourseId        NVARCHAR(64)   NOT NULL CONSTRAINT FK_Questions_Courses FOREIGN KEY REFERENCES dbo.Courses(Id) ON DELETE CASCADE,
            LessonId        NVARCHAR(64)   NOT NULL,
            AuthorUserId    NVARCHAR(64)   NOT NULL CONSTRAINT FK_Questions_Users FOREIGN KEY REFERENCES dbo.Users(Id),
            AuthorName      NVARCHAR(160)  NOT NULL,
            QuestionText    NVARCHAR(2000) NOT NULL,
            AnswerText      NVARCHAR(2000) NULL,
            AnsweredByName  NVARCHAR(160)  NULL,
            CreatedAtUtc    DATETIME2(3)   NOT NULL CONSTRAINT DF_Questions_CreatedAt DEFAULT SYSUTCDATETIME(),
            AnsweredAtUtc   DATETIME2(3)   NULL
        );

        CREATE TABLE dbo.Notifications (
            Id            NVARCHAR(64)  NOT NULL CONSTRAINT PK_Notifications PRIMARY KEY,
            TargetRole    NVARCHAR(16)  NOT NULL CONSTRAINT CK_Notifications_Role CHECK (TargetRole IN (N'Teacher', N'Admin', N'All')),
            TargetUserId  NVARCHAR(64)  NULL CONSTRAINT FK_Notifications_Users FOREIGN KEY REFERENCES dbo.Users(Id),
            Title         NVARCHAR(160) NOT NULL,
            Message       NVARCHAR(500) NOT NULL,
            IsRead        BIT           NOT NULL CONSTRAINT DF_Notifications_Read DEFAULT 0,
            LinkPath      NVARCHAR(256) NULL,
            CreatedAtUtc  DATETIME2(3)  NOT NULL CONSTRAINT DF_Notifications_CreatedAt DEFAULT SYSUTCDATETIME()
        );

        CREATE TABLE dbo.PricingSettings (
            Id                  INT           NOT NULL CONSTRAINT PK_PricingSettings PRIMARY KEY CONSTRAINT CK_PricingSettings_Singleton CHECK (Id = 1),
            OfflineAddonInr     DECIMAL(12,2) NOT NULL,
            LiveSeatDefaultInr  DECIMAL(12,2) NOT NULL,
            PlatformFeePercent  DECIMAL(5,2)  NOT NULL,
            UpdatedAtUtc        DATETIME2(3)  NOT NULL CONSTRAINT DF_PricingSettings_UpdatedAt DEFAULT SYSUTCDATETIME()
        );

        CREATE TABLE dbo.AuditLogs (
            Id             BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLogs PRIMARY KEY,
            ActorUserId    NVARCHAR(64)         NULL,
            ActorEmail     NVARCHAR(256)        NULL,
            ActorRole      NVARCHAR(32)         NULL,
            Action         NVARCHAR(120)        NOT NULL,
            EntityType     NVARCHAR(80)         NOT NULL,
            EntityId       NVARCHAR(128)        NULL,
            DetailsJson    NVARCHAR(MAX)        NULL,
            IpAddress      NVARCHAR(64)         NULL,
            OccurredAtUtc  DATETIME2(3)         NOT NULL CONSTRAINT DF_AuditLogs_OccurredAt DEFAULT SYSUTCDATETIME()
        );
        CREATE INDEX IX_AuditLogs_Occurred ON dbo.AuditLogs (OccurredAtUtc DESC);
        CREATE INDEX IX_AuditLogs_Actor ON dbo.AuditLogs (ActorUserId);

        INSERT INTO dbo.__SchemaMigrations (MigrationId, Description)
        VALUES (N'V001__InitialSchema', N'Initial DB-First Azure SQL schema for EMRC Learning Hub');

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO
