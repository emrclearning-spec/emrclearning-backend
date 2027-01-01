using Microsoft.EntityFrameworkCore;
using OULearningHub.Domain.Entities;

namespace OULearningHub.Infrastructure.Persistence;

/// <summary>
/// Database-First Entity Framework Core DbContext mapped 1-to-1 to Azure SQL schema
/// defined in db/migrations/V001__InitialSchema.sql.
/// Run `dotnet ef dbcontext scaffold` to regenerate entities after T-SQL schema updates.
/// </summary>
public sealed class OULearningHubDbContext : DbContext
{
    public OULearningHubDbContext(DbContextOptions<OULearningHubDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<CourseModule> CourseModules => Set<CourseModule>();
    public DbSet<CourseLesson> CourseLessons => Set<CourseLesson>();
    public DbSet<QuizQuestion> QuizQuestions => Set<QuizQuestion>();
    public DbSet<CourseMaterial> CourseMaterials => Set<CourseMaterial>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<EnrollmentLessonProgress> EnrollmentLessonProgress => Set<EnrollmentLessonProgress>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PaymentWebhookEvent> PaymentWebhookEvents => Set<PaymentWebhookEvent>();
    public DbSet<LiveSession> LiveSessions => Set<LiveSession>();
    public DbSet<LiveSessionBooking> LiveSessionBookings => Set<LiveSessionBooking>();
    public DbSet<ReflectionNote> ReflectionNotes => Set<ReflectionNote>();
    public DbSet<CourseQuestion> CourseQuestions => Set<CourseQuestion>();
    public DbSet<CourseReview> CourseReviews => Set<CourseReview>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<EmailOtpVerification> EmailOtpVerifications => Set<EmailOtpVerification>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<NotificationItem> Notifications => Set<NotificationItem>();
    public DbSet<PricingSettings> PricingSettings => Set<PricingSettings>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("Users", "dbo");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasMaxLength(64);
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(16).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
            e.Property(x => x.PdHoursTarget).HasPrecision(5, 2);
            e.Property(x => x.RowVer).IsRowVersion();
            e.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.ToTable("RefreshTokens", "dbo");
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(64).IsFixedLength().IsRequired();
            e.Property(x => x.ReplacedByTokenHash).HasMaxLength(64).IsFixedLength();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasOne(x => x.User)
                .WithMany(u => u.RefreshTokens)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Category>(e =>
        {
            e.ToTable("Categories", "dbo");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasMaxLength(64);
            e.Property(x => x.Slug).HasMaxLength(100).IsRequired();
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.ColorVariant).HasMaxLength(16).IsRequired();
            e.HasIndex(x => x.Slug).IsUnique();
        });

        modelBuilder.Entity<Course>(e =>
        {
            e.ToTable("Courses", "dbo");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasMaxLength(64);
            e.Property(x => x.Title).HasMaxLength(240).IsRequired();
            e.Property(x => x.Subtitle).HasMaxLength(360).IsRequired();
            e.Property(x => x.Rating).HasPrecision(3, 2);
            e.Property(x => x.PdHours).HasPrecision(5, 2);
            e.Property(x => x.OnlinePriceInr).HasPrecision(12, 2);
            e.Property(x => x.OfflinePriceInr).HasPrecision(12, 2);
            e.Property(x => x.LivePriceInr).HasPrecision(12, 2);
            e.Property(x => x.BasePriceInr).HasPrecision(12, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.TargetAudienceRole).HasConversion<string>().HasMaxLength(16).IsRequired();
            e.Property(x => x.RowVer).IsRowVersion();
            e.HasOne(x => x.Category)
                .WithMany(c => c.Courses)
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CourseModule>(e =>
        {
            e.ToTable("CourseModules", "dbo");
            e.HasKey(x => x.Id);
            e.HasOne(x => x.Course)
                .WithMany(c => c.Modules)
                .HasForeignKey(x => x.CourseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CourseLesson>(e =>
        {
            e.ToTable("CourseLessons", "dbo");
            e.HasKey(x => x.Id);
            e.Property(x => x.LessonType).HasConversion<string>().HasMaxLength(16).IsRequired();
            e.HasOne(x => x.Module)
                .WithMany(m => m.Lessons)
                .HasForeignKey(x => x.ModuleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<QuizQuestion>(e =>
        {
            e.ToTable("QuizQuestions", "dbo");
            e.HasKey(x => x.Id);
            e.HasOne(x => x.Lesson)
                .WithMany(l => l.QuizQuestions)
                .HasForeignKey(x => x.LessonId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CourseMaterial>(e =>
        {
            e.ToTable("CourseMaterials", "dbo");
            e.HasKey(x => x.Id);
            e.HasOne(x => x.Course)
                .WithMany(c => c.Materials)
                .HasForeignKey(x => x.CourseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Enrollment>(e =>
        {
            e.ToTable("Enrollments", "dbo");
            e.HasKey(x => x.Id);
            e.Property(x => x.AccessFormat).HasConversion<string>().HasMaxLength(16).IsRequired();
            e.HasIndex(x => new { x.TeacherId, x.CourseId }).IsUnique();
            e.HasOne(x => x.Teacher).WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EnrollmentLessonProgress>(e =>
        {
            e.ToTable("EnrollmentLessonProgress", "dbo");
            e.HasKey(x => new { x.EnrollmentId, x.LessonId });
            e.HasOne(x => x.Enrollment)
                .WithMany(enr => enr.LessonProgress)
                .HasForeignKey(x => x.EnrollmentId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Lesson)
                .WithMany()
                .HasForeignKey(x => x.LessonId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Purchase>(e =>
        {
            e.ToTable("Purchases", "dbo");
            e.HasKey(x => x.Id);
            e.Property(x => x.Reference).HasMaxLength(64).IsRequired();
            e.Property(x => x.AccessFormat).HasConversion<string>().HasMaxLength(16).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
            e.Property(x => x.RowVer).IsRowVersion();
            e.HasIndex(x => x.Reference).IsUnique();
            e.HasOne(x => x.Teacher).WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PaymentWebhookEvent>(e =>
        {
            e.ToTable("PaymentWebhookEvents", "dbo");
            e.HasKey(x => x.Id);
            e.Property(x => x.PayloadHash).HasMaxLength(64).IsFixedLength().IsRequired();
            e.HasIndex(x => x.EventId).IsUnique();
        });

        modelBuilder.Entity<LiveSession>(e =>
        {
            e.ToTable("LiveSessions", "dbo");
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            e.Property(x => x.SeatPriceInr).HasPrecision(12, 2);
            e.HasIndex(x => x.MeetingRoomCode).IsUnique();
            e.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<LiveSessionBooking>(e =>
        {
            e.ToTable("LiveSessionBookings", "dbo");
            e.HasKey(x => new { x.LiveSessionId, x.TeacherId });
            e.HasOne(x => x.LiveSession)
                .WithMany(s => s.Bookings)
                .HasForeignKey(x => x.LiveSessionId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Teacher).WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ReflectionNote>(e =>
        {
            e.ToTable("ReflectionNotes", "dbo");
            e.HasKey(x => x.Id);
        });

        modelBuilder.Entity<CourseQuestion>(e =>
        {
            e.ToTable("CourseQuestions", "dbo");
            e.HasKey(x => x.Id);
        });

        modelBuilder.Entity<NotificationItem>(e =>
        {
            e.ToTable("Notifications", "dbo");
            e.HasKey(x => x.Id);
        });

        modelBuilder.Entity<PricingSettings>(e =>
        {
            e.ToTable("PricingSettings", "dbo");
            e.HasKey(x => x.Id);
            e.Property(x => x.OfflineAddonInr).HasPrecision(12, 2);
            e.Property(x => x.LiveSeatDefaultInr).HasPrecision(12, 2);
            e.Property(x => x.PlatformFeePercent).HasPrecision(5, 2);
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("AuditLogs", "dbo");
            e.HasKey(x => x.Id);
        });

        modelBuilder.Entity<CourseReview>(e =>
        {
            e.ToTable("CourseReviews", "dbo");
            e.HasKey(x => x.Id);
        });

        modelBuilder.Entity<Announcement>(e =>
        {
            e.ToTable("Announcements", "dbo");
            e.HasKey(x => x.Id);
        });

        modelBuilder.Entity<EmailOtpVerification>(e =>
        {
            e.ToTable("EmailOtpVerifications", "dbo");
            e.HasKey(x => x.Id);
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.OtpHash).HasMaxLength(64).IsFixedLength().IsRequired();
            e.HasIndex(x => x.Email);
        });

        modelBuilder.Entity<Coupon>(e =>
        {
            e.ToTable("Coupons", "dbo");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasMaxLength(64);
            e.Property(x => x.Code).HasMaxLength(40).IsRequired();
            e.Property(x => x.Title).HasMaxLength(160).IsRequired();
            e.Property(x => x.Description).HasMaxLength(600);
            e.Property(x => x.Audience).HasMaxLength(20).IsRequired();
            e.Property(x => x.Scope).HasMaxLength(20).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
        });
    }
}
