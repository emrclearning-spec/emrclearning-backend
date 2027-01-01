-- V010: Coupons & Discounts for Teacher/Student Portals and Targeted User Offers
IF OBJECT_ID('dbo.Coupons', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Coupons (
        Id NVARCHAR(64) NOT NULL PRIMARY KEY,
        Code NVARCHAR(40) NOT NULL UNIQUE,
        Title NVARCHAR(160) NOT NULL,
        Description NVARCHAR(600) NOT NULL DEFAULT '',
        DiscountPercent INT NOT NULL,
        Audience NVARCHAR(20) NOT NULL DEFAULT 'all',
        Scope NVARCHAR(20) NOT NULL DEFAULT 'global',
        TargetUserIdsJson NVARCHAR(MAX) NOT NULL DEFAULT '[]',
        ShowOnPortal BIT NOT NULL DEFAULT 0,
        IsActive BIT NOT NULL DEFAULT 1,
        ExpiresAtUtc DATETIME2 NULL,
        CreatedAtUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        UpdatedAtUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
END
GO
