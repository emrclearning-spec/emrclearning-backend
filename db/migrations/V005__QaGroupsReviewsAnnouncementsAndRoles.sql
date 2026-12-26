-- ============================================================================
-- EMRC Learning Hub — Q&A Groups, Reviews, Announcements & TeacherAdmin Role
-- Migration: V005__QaGroupsReviewsAnnouncementsAndRoles.sql
-- ============================================================================
SET NOCOUNT ON;
GO

-- 0. Update CK_Users_Role constraint to allow TeacherAdmin
IF OBJECT_ID(N'dbo.CK_Users_Role', N'C') IS NOT NULL
BEGIN
    ALTER TABLE dbo.Users DROP CONSTRAINT CK_Users_Role;
END
GO

ALTER TABLE dbo.Users
ADD CONSTRAINT CK_Users_Role CHECK (Role IN (N'Teacher', N'TeacherAdmin', N'Student', N'Admin'));
GO

-- 1. Add QaAdminGroupCsv column to dbo.Courses
IF COL_LENGTH('dbo.Courses', 'QaAdminGroupCsv') IS NULL
BEGIN
    ALTER TABLE dbo.Courses
    ADD QaAdminGroupCsv NVARCHAR(500) NOT NULL CONSTRAINT DF_Courses_QaAdminGroupCsv DEFAULT (N'');
END
GO

-- 2. Create dbo.CourseReviews table
IF OBJECT_ID('dbo.CourseReviews', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.CourseReviews (
        Id              NVARCHAR(64)   NOT NULL PRIMARY KEY,
        CourseId        NVARCHAR(64)   NOT NULL,
        AuthorUserId    NVARCHAR(64)   NOT NULL,
        AuthorName      NVARCHAR(160)  NOT NULL,
        AuthorRoleLabel NVARCHAR(40)   NOT NULL CONSTRAINT DF_CourseReviews_Role DEFAULT (N'Teacher'),
        Rating          INT            NOT NULL CHECK (Rating BETWEEN 1 AND 5),
        Comment         NVARCHAR(1200) NOT NULL,
        CreatedAtUtc    DATETIME2(3)   NOT NULL CONSTRAINT DF_CourseReviews_Created DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_CourseReviews_CourseId ON dbo.CourseReviews (CourseId, CreatedAtUtc DESC);
END
GO

-- 3. Create dbo.Announcements table
IF OBJECT_ID('dbo.Announcements', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Announcements (
        Id           NVARCHAR(64)   NOT NULL PRIMARY KEY,
        Title        NVARCHAR(200)  NOT NULL,
        Message      NVARCHAR(1200) NOT NULL,
        Audience     NVARCHAR(24)   NOT NULL CONSTRAINT DF_Announcements_Audience DEFAULT (N'all'),
        IsActive     BIT            NOT NULL CONSTRAINT DF_Announcements_Active DEFAULT (1),
        CreatedAtUtc DATETIME2(3)   NOT NULL CONSTRAINT DF_Announcements_Created DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_Announcements_Audience ON dbo.Announcements (Audience, IsActive, CreatedAtUtc DESC);
END
GO

-- 4. Seed TeacherAdmin Q&A Mentors (idempotent)
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'teacher.admin@emrc.osmania.ac.in')
BEGIN
    INSERT INTO dbo.Users (Id, Name, Email, PasswordHash, Role, School, Subject, Initials, Bio, Status, JoinedAtUtc, PdHoursTarget)
    VALUES (
        N'usr-tadmin-1',
        N'Prof. Patrick Anthony',
        N'teacher.admin@emrc.osmania.ac.in',
        N'PBKDF2$PLACEHOLDER_HASH',
        N'TeacherAdmin',
        N'EMRC · Osmania University, Hyderabad',
        N'Digital Higher Ed & Video Q&A Mentor',
        N'PA',
        N'Senior Teacher Admin assigned to answer learner Q&A on EMRC 4-quadrant video courses.',
        N'Active',
        SYSUTCDATETIME(),
        40.00
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'padmavathi.qa@sanskritacademy.net')
BEGIN
    INSERT INTO dbo.Users (Id, Name, Email, PasswordHash, Role, School, Subject, Initials, Bio, Status, JoinedAtUtc, PdHoursTarget)
    VALUES (
        N'usr-tadmin-2',
        N'Dr. S. Padmavathi',
        N'padmavathi.qa@sanskritacademy.net',
        N'PBKDF2$PLACEHOLDER_HASH',
        N'TeacherAdmin',
        N'Sanskrit Academy · Osmania University',
        N'Sanskrit Vyakarana & Gita Q&A Mentor',
        N'SP',
        N'Sanskrit faculty mentor assigned to answer student Q&A on Sandhulu, Shabdas, and Bhagavad Gita videos.',
        N'Active',
        SYSUTCDATETIME(),
        40.00
    );
END
GO

-- 5. Sync LiveSessions with Zoom / Microsoft Teams / Google Meet links
UPDATE dbo.LiveSessions
SET StreamPlatform = N'Zoom', MeetingUrl = N'https://zoom.us/j/9841208042'
WHERE Id = N'live-1' AND (MeetingUrl IS NULL OR MeetingUrl = N'');

UPDATE dbo.LiveSessions
SET StreamPlatform = N'Microsoft Teams', MeetingUrl = N'https://teams.microsoft.com/l/meetup-join/ou-emrc-4190'
WHERE Id = N'live-2' AND (MeetingUrl IS NULL OR MeetingUrl = N'');

UPDATE dbo.LiveSessions
SET StreamPlatform = N'Google Meet', MeetingUrl = N'https://meet.google.com/ou-emrc-229'
WHERE Id = N'live-3' AND (MeetingUrl IS NULL OR MeetingUrl = N'');
GO

-- 6. Record Schema Migration
IF NOT EXISTS (SELECT 1 FROM dbo.__SchemaMigrations WHERE MigrationId = N'V005__QaGroupsReviewsAnnouncementsAndRoles')
BEGIN
    INSERT INTO dbo.__SchemaMigrations (MigrationId, Description)
    VALUES (N'V005__QaGroupsReviewsAnnouncementsAndRoles', N'Added QaAdminGroupCsv, CourseReviews, Announcements, TeacherAdmin role, and Zoom/Teams/Meet live session links');
END
GO
