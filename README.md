# EMRC Learning Hub — Backend API (.NET 8)

Standalone **Clean Architecture .NET 8 Web API** repository for **EMRC Learning Hub** (EMRC · Osmania University, Hyderabad), built separately from `emrclearning-frontend`.

## Architecture

```text
OULearningHub.slnx
├── db/
│   ├── Run-Migrations.ps1                     # DB-First T-SQL migration runner
│   └── migrations/
│       ├── V001__InitialSchema.sql            # Azure SQL DDL (Tables, Constraints, Indexes, __SchemaMigrations)
│       ├── V002__SeedData.sql                 # Idempotent EMRC OU Categories, Sample Courses, Quizzes, Pricing
│       └── V003__AnalyticsViewsAndProcs.sql   # Revenue Views & Admin Dashboard Stored Procedures
├── src/
│   ├── OULearningHub.Domain/                  # Entities, Enums (Teacher & Admin roles only), Exceptions
│   ├── OULearningHub.Application/             # DTOs, Service Interfaces, Typed Options
│   ├── OULearningHub.Infrastructure/          # DB-First EF Core DbContext, Azure Blob Storage, Razorpay, PBKDF2/JWT/Audit
│   └── OULearningHub.Api/                     # ASP.NET Core 8 Web API Controllers, Rate Limiting, Security Headers
└── tests/
    └── OULearningHub.Tests/                   # xUnit tests for Security, Razorpay HMAC, Blob validation & Course/Quiz workflows
```

## Database-First (DB-First) Workflow

1. Author or update versioned T-SQL migration scripts under `db/migrations/`.
2. Execute them against Azure SQL / SQL Server:
   ```powershell
   .\db\Run-Migrations.ps1 -ServerInstance "yourserver.database.windows.net" -Database "OULearningHubDb" -Username "sqladmin" -Password $env:SQL_PASSWORD
   ```
3. (Optional) Synchronize EF Core models directly from Azure SQL using DB-First scaffolding:
   ```bash
   dotnet ef dbcontext scaffold "$env:ConnectionStrings__AzureSql" Microsoft.EntityFrameworkCore.SqlServer \
     --project src/OULearningHub.Infrastructure \
     --startup-project src/OULearningHub.Api \
     --context OULearningHubDbContext \
     --output-dir Persistence/Scaffolded \
     --force
   ```

## Security Standards Implemented

- **Roles**: Strictly enforces `Teacher` and `Admin` roles only (public registration locks role to `Teacher`).
- **Authentication**: PBKDF2-SHA256 (`PasswordHasher`) + 15-min JWT Bearer + SHA-256 hashed rotating `RefreshTokens` + account lockout after 5 failed attempts.
- **Razorpay Security**: Server-side INR-to-paise pricing lookup, Idempotency key deduplication, timing-safe (`CryptographicOperations.FixedTimeEquals`) HMAC-SHA256 payment & webhook signature verification, and `PaymentWebhookEvents` duplicate webhook protection.
- **Azure Blob Storage**: Private blob containers (`PublicAccessType.None`), file extension & MIME allowlists, magic-byte file header inspection, path-traversal filename sanitization, and short-lived Read-only SAS URLs issued only to enrolled teachers or admins.
- **HTTP Hardening**: Built-in Rate Limiting (`auth`, `payments`, global), strict CORS allowlist, security headers (`X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Cache-Control: no-store`), RFC 7807 `ProblemDetails` global exception handling, and immutable `dbo.AuditLogs`.

## Quick Start

```bash
# Restore, build & run tests
dotnet test OULearningHub.slnx

# Run API in Development mode (configure secrets via .env or dotnet user-secrets)
dotnet run --project src/OULearningHub.Api
```
