using Microsoft.EntityFrameworkCore;
using OULearningHub.Application.Interfaces;
using OULearningHub.Domain.Entities;
using OULearningHub.Domain.Enums;
using OULearningHub.Infrastructure.Persistence;

namespace OULearningHub.Infrastructure.Seed;

/// <summary>
/// Idempotent database seeder that ensures the SuperAdmin account
/// (emrclearning@gmail.com) and singleton PricingSettings exist.
/// </summary>
public static class DatabaseSeeder
{
    public static async Task SeedAsync(OULearningHubDbContext db, IPasswordHasherService hasher)
    {
        if (db.Database.IsSqlServer())
        {
            await db.Database.ExecuteSqlRawAsync(
                "IF COL_LENGTH('dbo.EnrollmentLessonProgress', 'LastPositionSeconds') IS NULL " +
                "ALTER TABLE dbo.EnrollmentLessonProgress ADD LastPositionSeconds INT NOT NULL CONSTRAINT DF_EnrollmentLessonProgress_LastPositionSeconds DEFAULT 0;");

            await db.Database.ExecuteSqlRawAsync(
                "IF OBJECT_ID('dbo.Coupons', 'U') IS NULL " +
                "CREATE TABLE dbo.Coupons (" +
                "Id NVARCHAR(64) NOT NULL PRIMARY KEY, " +
                "Code NVARCHAR(40) NOT NULL UNIQUE, " +
                "Title NVARCHAR(160) NOT NULL, " +
                "Description NVARCHAR(600) NOT NULL DEFAULT '', " +
                "DiscountPercent INT NOT NULL, " +
                "Audience NVARCHAR(20) NOT NULL DEFAULT 'all', " +
                "Scope NVARCHAR(20) NOT NULL DEFAULT 'global', " +
                "TargetUserIdsJson NVARCHAR(MAX) NOT NULL DEFAULT '[]', " +
                "ShowOnPortal BIT NOT NULL DEFAULT 0, " +
                "IsActive BIT NOT NULL DEFAULT 1, " +
                "ExpiresAtUtc DATETIME2 NULL, " +
                "CreatedAtUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), " +
                "UpdatedAtUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()" +
                ");");
        }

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

        if (!await db.PricingSettings.AnyAsync(p => p.Id == 1))
        {
            db.PricingSettings.Add(new PricingSettings
            {
                Id = 1,
                OfflineAddonInr = 800m,
                LiveSeatDefaultInr = 3999m,
                PlatformFeePercent = 0m
            });
        }

        await db.SaveChangesAsync();
    }
}
