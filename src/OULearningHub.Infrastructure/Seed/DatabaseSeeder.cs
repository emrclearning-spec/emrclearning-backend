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
