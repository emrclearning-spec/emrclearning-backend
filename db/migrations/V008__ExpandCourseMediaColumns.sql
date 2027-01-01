-- ============================================================================
-- EMRC Learning Hub — Expand Course Media Columns for Data URLs / Long URLs
-- Migration: V008__ExpandCourseMediaColumns.sql
-- ============================================================================
SET NOCOUNT ON;
GO

ALTER TABLE dbo.Courses ALTER COLUMN ThumbnailUrl NVARCHAR(MAX) NOT NULL;
GO

ALTER TABLE dbo.Courses ALTER COLUMN TrainerAvatarUrl NVARCHAR(MAX) NOT NULL;
GO

ALTER TABLE dbo.CourseLessons ALTER COLUMN VideoBlobPath NVARCHAR(MAX) NULL;
GO

ALTER TABLE dbo.CourseLessons ALTER COLUMN PdfBlobPath NVARCHAR(MAX) NULL;
GO
