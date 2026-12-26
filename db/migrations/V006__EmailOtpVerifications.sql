-- ============================================================================
-- EMRC Learning Hub — Zoho Email OTP Verifications
-- Migration: V006__EmailOtpVerifications.sql
-- ============================================================================
SET NOCOUNT ON;
GO

IF OBJECT_ID('dbo.EmailOtpVerifications', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.EmailOtpVerifications (
        Id            NVARCHAR(64)  NOT NULL PRIMARY KEY,
        Email         NVARCHAR(256) NOT NULL,
        OtpHash       NCHAR(64)     NOT NULL,
        ExpiresAtUtc  DATETIME2(3)  NOT NULL,
        AttemptCount  INT           NOT NULL CONSTRAINT DF_EmailOtp_Attempts DEFAULT (0),
        IsVerified    BIT           NOT NULL CONSTRAINT DF_EmailOtp_Verified DEFAULT (0),
        ConsumedAtUtc DATETIME2(3)  NULL,
        CreatedAtUtc  DATETIME2(3)  NOT NULL CONSTRAINT DF_EmailOtp_Created DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_EmailOtpVerifications_Email ON dbo.EmailOtpVerifications (Email, CreatedAtUtc DESC);
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.__SchemaMigrations WHERE MigrationId = N'V006__EmailOtpVerifications')
BEGIN
    INSERT INTO dbo.__SchemaMigrations (MigrationId, Description)
    VALUES (N'V006__EmailOtpVerifications', N'Added EmailOtpVerifications table for Zoho Email OTP verification');
END
GO
