-- ============================================================================
-- EMRC Learning Hub — SuperAdmin Role & Idempotent Seed Script
-- Migration: V007__SuperAdminAndSeedData.sql
-- Notes:     1. Updates CK_Users_Role to allow N'SuperAdmin'
--            2. Ensures SuperAdmin (emrclearning@gmail.com) row exists;
--               DatabaseSeeder regenerates the PBKDF2-SHA256 password hash for
--               Emrclearning@2026 on startup.
--            3. Inserts sample enrollments, purchases, reviews, and announcements
--               if empty so dashboards & portals display live DB data.
-- ============================================================================
SET NOCOUNT ON;
GO

-- 1. Allow SuperAdmin in dbo.Users Role constraint
IF OBJECT_ID(N'dbo.CK_Users_Role', N'C') IS NOT NULL
BEGIN
    ALTER TABLE dbo.Users DROP CONSTRAINT CK_Users_Role;
END
GO

ALTER TABLE dbo.Users
ADD CONSTRAINT CK_Users_Role CHECK (Role IN (N'Teacher', N'TeacherAdmin', N'Student', N'Admin', N'SuperAdmin'));
GO

-- 2. Upsert SuperAdmin account (emrclearning@gmail.com)
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'emrclearning@gmail.com')
BEGIN
    INSERT INTO dbo.Users (Id, Name, Email, PasswordHash, Role, School, Subject, Initials, Bio, Status, JoinedAtUtc, PdHoursTarget)
    VALUES (
        N'usr-superadmin-1',
        N'EMRC Super Admin',
        N'emrclearning@gmail.com',
        N'PBKDF2$REGENERATED_ON_STARTUP',
        N'SuperAdmin',
        N'EMRC · Osmania University, Hyderabad',
        N'Platform Super Administrator',
        N'SA',
        N'Super Administrator for EMRC Learning Hub, Osmania University.',
        N'Active',
        SYSUTCDATETIME(),
        50.00
    );
END
ELSE
BEGIN
    UPDATE dbo.Users
    SET Role = N'SuperAdmin',
        Status = N'Active',
        FailedLoginAttempts = 0,
        LockoutEndUtc = NULL,
        UpdatedAtUtc = SYSUTCDATETIME()
    WHERE Email = N'emrclearning@gmail.com';
END
GO

-- 3. Seed sample announcements if empty
IF NOT EXISTS (SELECT 1 FROM dbo.Announcements)
BEGIN
    INSERT INTO dbo.Announcements (Id, Title, Message, Audience, IsActive, CreatedAtUtc)
    VALUES
        (N'ann-seed-1', N'EMRC Summer Faculty Workshop Open', N'Registrations are open for the Viksit Bharat 2047 Digital Pedagogy workshop at Osmania University.', N'teacher', 1, SYSUTCDATETIME()),
        (N'ann-seed-2', N'Sanskrit Sem I & II Live Doubt Session', N'Join Dr. S. Padmavathi this Friday at 4:00 PM IST for model question paper revision.', N'student', 1, SYSUTCDATETIME());
END
GO
