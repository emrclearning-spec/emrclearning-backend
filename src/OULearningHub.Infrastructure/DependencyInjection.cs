using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OULearningHub.Application.Common;
using OULearningHub.Application.Interfaces;
using OULearningHub.Domain.Entities;
using OULearningHub.Domain.Enums;
using OULearningHub.Infrastructure.Payments;
using OULearningHub.Infrastructure.Persistence;
using OULearningHub.Infrastructure.Security;
using OULearningHub.Infrastructure.Services;
using OULearningHub.Infrastructure.Storage;

namespace OULearningHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<AzureBlobOptions>(configuration.GetSection(AzureBlobOptions.SectionName));
        services.Configure<RazorpayOptions>(configuration.GetSection(RazorpayOptions.SectionName));
        services.Configure<ZohoEmailOptions>(configuration.GetSection(ZohoEmailOptions.SectionName));

        var connectionString = configuration.GetConnectionString("AzureSql");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddDbContext<OULearningHubDbContext>(options =>
                options.UseSqlServer(connectionString, sql =>
                {
                    sql.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(10),
                        errorNumbersToAdd: null);
                    sql.CommandTimeout(30);
                }));
        }

        services.AddHttpClient<IRazorpayGatewayService, RazorpayGatewayService>((sp, client) =>
        {
            var baseUrl = configuration[$"{RazorpayOptions.SectionName}:BaseUrl"] ?? "https://api.razorpay.com/v1/";
            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromSeconds(20);
        });

        services.AddSingleton<IPasswordHasherService, Pbkdf2PasswordHasherService>();
        services.AddSingleton<IPasswordTransportCryptoService, RsaPasswordTransportCryptoService>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<IAzureBlobStorageService, AzureBlobStorageService>();
        services.AddHttpClient<IZohoOtpService, ZohoOtpService>();

        services.AddScoped<IAuditLogger, SqlAuditLogger>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ICourseService, CourseService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IEnrollmentService, EnrollmentService>();
        services.AddScoped<ILiveSessionService, LiveSessionService>();
        services.AddScoped<IAdminOperationsService, AdminOperationsService>();

        return services;
    }
}

/// <summary>
/// Seeds sample development Teacher and Admin accounts using PBKDF2-SHA256 hashing.
/// Invoked strictly when ASPNETCORE_ENVIRONMENT == Development.
/// </summary>
public static class DevelopmentUserSeeder
{
    public static async Task SeedAsync(OULearningHubDbContext db, IPasswordHasherService hasher)
    {
        if (await db.Users.AnyAsync()) return;

        db.Users.AddRange(
            new User
            {
                Id = "usr-teacher-1",
                Name = "Dr. Kavitha Rao",
                Email = "kavitha.rao@osmania.ac.in",
                PasswordHash = hasher.HashPassword("Teacher@123!"),
                Role = UserRole.Teacher,
                School = "University College of Science, OU Hyderabad",
                Subject = "Assistant Professor · Environmental & STEM Studies",
                Initials = "KR",
                Bio = "Faculty member at Osmania University, Hyderabad focusing on EMRC digital pedagogy.",
                Status = UserStatus.Active,
                PdHoursTarget = 40m
            },
            new User
            {
                Id = "usr-student-1",
                Name = "Arjun Sharma",
                Email = "arjun.sharma@osmania.ac.in",
                PasswordHash = hasher.HashPassword("Student@123!"),
                Role = UserRole.Student,
                School = "University College of Arts, OU Hyderabad",
                Subject = "B.A. Sanskrit & Indian Knowledge Systems",
                Initials = "AS",
                Bio = "Undergraduate student pursuing Sanskrit Semester I & II tracks.",
                Status = UserStatus.Active,
                PdHoursTarget = 30m
            },
            new User
            {
                Id = "usr-admin-1",
                Name = "Dr. J. Upendar",
                Email = "emrc.admin@osmania.ac.in",
                PasswordHash = hasher.HashPassword("Admin@123!"),
                Role = UserRole.Admin,
                School = "EMRC · Osmania University, Hyderabad",
                Subject = "EMRC Training Coordinator & Admin",
                Initials = "JU",
                Bio = "Academic Coordinator overseeing EMRC digital trainings and faculty development.",
                Status = UserStatus.Active,
                PdHoursTarget = 50m
            }
        );

        await db.SaveChangesAsync();
    }
}
