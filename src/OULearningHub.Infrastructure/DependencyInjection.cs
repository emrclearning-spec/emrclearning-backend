using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OULearningHub.Application.Common;
using OULearningHub.Application.DTOs;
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
        services.AddScoped<ICouponService, CouponService>();

        return services;
    }
}

public static class DevelopmentUserSeeder
{
    public static Task SeedAsync(OULearningHubDbContext db, IPasswordHasherService hasher) =>
        Seed.DatabaseSeeder.SeedAsync(db, hasher);
}