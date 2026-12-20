/* ============================================================================
   EMRC Learning Hub — Analytics Views & Stored Procedures
   Migration: V003__AnalyticsViewsAndProcs.sql
   Notes:     Supports Admin Dashboard analytics, format breakdown reporting,
              and safe transactional enrollment reconciliation.
   ============================================================================ */
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.__SchemaMigrations WHERE MigrationId = N'V003__AnalyticsViewsAndProcs')
BEGIN
    /* Revenue Breakdown View */
    EXEC(N'
        CREATE OR ALTER VIEW dbo.vw_MonthlyRevenueSummary
        AS
        SELECT
            FORMAT(p.PaidAtUtc, ''yyyy-MM'') AS RevenueMonth,
            COUNT(*) AS PaidTransactions,
            SUM(p.AmountPaise) / 100.0 AS TotalRevenueInr,
            SUM(CASE WHEN p.AccessFormat = N''Online'' THEN p.AmountPaise ELSE 0 END) / 100.0 AS OnlineRevenueInr,
            SUM(CASE WHEN p.AccessFormat = N''Offline'' THEN p.AmountPaise ELSE 0 END) / 100.0 AS OfflineRevenueInr,
            SUM(CASE WHEN p.AccessFormat = N''Live'' THEN p.AmountPaise ELSE 0 END) / 100.0 AS LiveRevenueInr
        FROM dbo.Purchases p
        WHERE p.Status = N''Paid'' AND p.PaidAtUtc IS NOT NULL
        GROUP BY FORMAT(p.PaidAtUtc, ''yyyy-MM'');
    ');

    /* Course Enrollment & Completion Summary View */
    EXEC(N'
        CREATE OR ALTER VIEW dbo.vw_CoursePerformance
        AS
        SELECT
            c.Id AS CourseId,
            c.Title,
            c.Status,
            c.CategoryId,
            cat.Name AS CategoryName,
            COUNT(e.Id) AS ActiveEnrollments,
            ISNULL(AVG(CAST(e.ProgressPercent AS DECIMAL(5,2))), 0) AS AvgProgressPercent,
            SUM(CASE WHEN e.CompletedAtUtc IS NOT NULL THEN 1 ELSE 0 END) AS CompletedCount
        FROM dbo.Courses c
        INNER JOIN dbo.Categories cat ON cat.Id = c.CategoryId
        LEFT JOIN dbo.Enrollments e ON e.CourseId = c.Id
        GROUP BY c.Id, c.Title, c.Status, c.CategoryId, cat.Name;
    ');

    /* Parameterized Stored Procedure for Admin Dashboard Overview */
    EXEC(N'
        CREATE OR ALTER PROCEDURE dbo.usp_GetAdminDashboardStats
        AS
        BEGIN
            SET NOCOUNT ON;
            SELECT
                (SELECT COUNT(*) FROM dbo.Users WHERE Role = N''Teacher'' AND Status = N''Active'') AS ActiveTeachers,
                (SELECT COUNT(*) FROM dbo.Courses WHERE Status = N''Published'') AS PublishedCourses,
                (SELECT COUNT(*) FROM dbo.Courses WHERE Status = N''Pending'') AS PendingCourses,
                (SELECT ISNULL(SUM(AmountPaise), 0) / 100.0 FROM dbo.Purchases WHERE Status = N''Paid'') AS GrossRevenueInr,
                (SELECT COUNT(*) FROM dbo.LiveSessions WHERE Status IN (N''Live'', N''Upcoming'')) AS ActiveLiveSessions;
        END
    ');

    INSERT INTO dbo.__SchemaMigrations (MigrationId, Description)
    VALUES (N'V003__AnalyticsViewsAndProcs', N'Analytics SQL views and admin dashboard stored procedures');
END
GO
