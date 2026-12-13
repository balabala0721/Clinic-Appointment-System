using System.Security.Claims;
using System.Threading.RateLimiting;
using ClinicSystem.Config;
using ClinicSystem.Data;
using ClinicSystem.Services;
using ClinicSystem.Services.Ai;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using ClinicSystem.Services;

QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddScoped<DrugInventoryPdfService>();
builder.Services.AddScoped<ReportPdfService>();
builder.Services.AddScoped<PaymentReceiptPdfService>();
builder.Services.AddHttpContextAccessor();

// ---- Database (one shared DbContext for the whole team)
builder.Services.AddDbContext<ClinicDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("ClinicDb")));

// ---- Auth: placeholder until the Auth module is merged.
// Login must sign in with ClaimTypes.NameIdentifier = UserId and ClaimTypes.Role = Role.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.AccessDeniedPath = "/Account/AccessDenied";
    });

// ---- Appointment + scheduling services (Scoped = one instance per HTTP request)
builder.Services.AddScoped<CurrentUserService>();
builder.Services.AddScoped<SlotService>();
builder.Services.AddScoped<AppointmentService>();
builder.Services.AddScoped<ScheduleService>();

// ---- Medical Visit Record service
builder.Services.AddScoped<MedicalVisitService>();
// Receipt e-mail: Gmail/SMTP sender (settings under "ReceiptEmail"). The old Brevo sender is still in Services/ if needed.
builder.Services.AddScoped<IPaymentReceiptEmailSender, SmtpPaymentReceiptEmailSender>();

// ---- AI services
builder.Services.Configure<GeminiOptions>(builder.Configuration.GetSection("Gemini"));
builder.Services.AddHttpClient<GeminiClient>(c => c.Timeout = TimeSpan.FromSeconds(AiSettings.RequestTimeoutSeconds));
builder.Services.AddScoped<SupportChatService>();
builder.Services.AddScoped<DoctorRecommendationService>();

// ---- Rate limit for AI endpoints: each logged-in user gets N requests per minute.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(Program.AiRateLimitPolicy, http =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: http.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? http.Connection.RemoteIpAddress?.ToString() ?? "anon",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Program.AiRequestsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

builder.Services.AddScoped<PaymentReceiptPdfService>();

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Status/500");
    app.UseHsts();
}

// Friendly pages for 404 and other error codes (StatusController + Views/Status/Index.cshtml)
app.UseStatusCodePagesWithReExecute("/Status/{0}");

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
// Short links such as /Reports or /Profile open that section's Index page (instead of 404)
app.MapControllerRoute(name: "section", pattern: "{controller}/{action=Index}/{id?}");

// Development only: apply pending migrations without deleting existing database data, then add demo data.
// In production, run Update-Database (or a migration script) deliberately instead.
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ClinicDbContext>();
    try
    {
        if (!db.Database.GetMigrations().Any())
            throw new InvalidOperationException(
                "No migrations found. In Package Manager Console run: Add-Migration InitialCreate");

        var known = db.Database.GetMigrations().ToHashSet();
        // A brand-new database does not exist yet: HasTablesAsync would throw. MigrateAsync creates it below.
        var databaseExists = await db.Database.GetService<IRelationalDatabaseCreator>().ExistsAsync();
        var applied = await db.Database.GetAppliedMigrationsAsync();
        var stale = applied.Where(m => !known.Contains(m)).ToList();

        // The steps below record migrations as applied without running them. Only safe if the existing
        // tables really match the current model - an older database (e.g. int IDs) must be rebuilt instead.
        if (databaseExists && (stale.Count > 0 || !applied.Any())
            && await db.Database.GetService<IRelationalDatabaseCreator>().HasTablesAsync())
        {
            var mismatches = await SchemaCheck.FindMismatchesAsync(db);
            if (mismatches.Count > 0)
                throw new InvalidOperationException(
                    "The database was created by an older version of the app and its tables do not match the current code " +
                    $"({mismatches.Count} differences, e.g. {string.Join("; ", mismatches.Take(5))}). Nothing was changed. " +
                    "In development, delete the database and restart the app to recreate it with demo data " +
                    "(Package Manager Console: Drop-Database, or SQL Server Object Explorer > Delete).");
        }

        if (stale.Count > 0)
        {
            var expectedTables = db.Model.GetEntityTypes()
                .Where(entityType => entityType.GetViewName() is null)
                .Select(entityType => new
                {
                    Name = entityType.GetTableName(),
                    Schema = entityType.GetSchema() ?? "dbo"
                })
                .Where(table => table.Name is not null)
                .Distinct()
                .ToArray();
            var tableValues = string.Join(" , ", expectedTables.Select(table =>
                $"(N'{table.Schema.Replace("'", "''", StringComparison.Ordinal)}', " +
                $"N'{table.Name!.Replace("'", "''", StringComparison.Ordinal)}')"));
            var missingTables = await db.Database.SqlQueryRaw<string>($"""
                SELECT QUOTENAME(expected.[Schema]) + N'.' + QUOTENAME(expected.[Name]) AS [Value]
                FROM (VALUES {tableValues}) AS expected([Schema], [Name])
                WHERE OBJECT_ID(QUOTENAME(expected.[Schema]) + N'.' + QUOTENAME(expected.[Name]), N'U') IS NULL
                """).ToListAsync();

            if (missingTables.Count > 0)
            {
                throw new InvalidOperationException(
                    "The database migration history is stale and the existing schema is incomplete. " +
                    $"Missing tables: {string.Join(", ", missingTables)}. " +
                    "The database was not changed; restore the matching migrations or start from a fresh database.");
            }

            foreach (var staleMigration in stale)
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM [__EFMigrationsHistory] WHERE [MigrationId] = {staleMigration}");

            var orderedMigrations = known.Order(StringComparer.Ordinal).ToArray();
            var productVersion = typeof(DbContext).Assembly.GetName().Version?.ToString(3)
                ?? throw new InvalidOperationException("Could not determine the EF Core product version.");

            app.Logger.LogWarning(
                "Reconciled obsolete local EF migration history entries ({StaleMigrations}); " +
                "recording all {MigrationCount} known migrations for the existing complete schema.",
                string.Join(", ", stale), orderedMigrations.Length);

            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'[__EFMigrationsHistory]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [__EFMigrationsHistory] (
                        [MigrationId] nvarchar(150) NOT NULL,
                        [ProductVersion] nvarchar(32) NOT NULL,
                        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
                    );
                END;
                """);

            foreach (var migration in orderedMigrations)
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
                    SELECT {migration}, {productVersion}
                    WHERE NOT EXISTS (
                        SELECT 1 FROM [__EFMigrationsHistory]
                        WHERE [MigrationId] = {migration})
                    """);
            }

            applied = await db.Database.GetAppliedMigrationsAsync();
        }

        if (!applied.Any())
        {
            var creator = db.Database.GetService<IRelationalDatabaseCreator>();
            if (databaseExists && await creator.HasTablesAsync())
            {
                var expectedTables = db.Model.GetEntityTypes()
                    .Where(entityType => entityType.GetViewName() is null)
                    .Select(entityType => new
                    {
                        Name = entityType.GetTableName(),
                        Schema = entityType.GetSchema() ?? "dbo"
                    })
                    .Where(table => table.Name is not null)
                    .Distinct()
                    .ToArray();
                var tableValues = string.Join(", ", expectedTables.Select(table =>
                    $"(N'{table.Schema.Replace("'", "''", StringComparison.Ordinal)}', " +
                    $"N'{table.Name!.Replace("'", "''", StringComparison.Ordinal)}')"));
                var missingTables = await db.Database.SqlQueryRaw<string>($"""
                    SELECT QUOTENAME(expected.[Schema]) + N'.' + QUOTENAME(expected.[Name]) AS [Value]
                    FROM (VALUES {tableValues}) AS expected([Schema], [Name])
                    WHERE OBJECT_ID(QUOTENAME(expected.[Schema]) + N'.' + QUOTENAME(expected.[Name]), N'U') IS NULL
                    """).ToListAsync();

                if (missingTables.Count > 0)
                {
                    throw new InvalidOperationException(
                        "The database has tables but no EF migration history, and its schema is incomplete. " +
                        $"Missing tables: {string.Join(", ", missingTables)}. " +
                        "The database was not changed; reconcile the schema before applying migrations.");
                }

                var orderedMigrations = known.Order(StringComparer.Ordinal).ToArray();
                var productVersion = typeof(DbContext).Assembly.GetName().Version?.ToString(3)
                    ?? throw new InvalidOperationException("Could not determine the EF Core product version.");

                app.Logger.LogWarning(
                    "Existing database contains all mapped tables but no EF migration history. " +
                    "Recording all {MigrationCount} known migrations without modifying existing tables.",
                    orderedMigrations.Length);

                await db.Database.ExecuteSqlRawAsync("""
                    IF OBJECT_ID(N'[__EFMigrationsHistory]', N'U') IS NULL
                    BEGIN
                        CREATE TABLE [__EFMigrationsHistory] (
                            [MigrationId] nvarchar(150) NOT NULL,
                            [ProductVersion] nvarchar(32) NOT NULL,
                            CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
                        );
                    END;
                    """);

                foreach (var migration in orderedMigrations)
                {
                    await db.Database.ExecuteSqlInterpolatedAsync($"""
                        INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
                        SELECT {migration}, {productVersion}
                        WHERE NOT EXISTS (
                            SELECT 1 FROM [__EFMigrationsHistory]
                            WHERE [MigrationId] = {migration})
                        """);
                }
            }
        }

        // Some databases already contain the complete schema but have empty or partial migration history.
        // Treat that existing schema as migrated rather than replaying CREATE TABLE migrations.
        var reconciliationCreator = db.Database.GetService<IRelationalDatabaseCreator>();
        if (databaseExists && await reconciliationCreator.HasTablesAsync())
        {
            var knownMigrations = db.Database.GetMigrations().ToArray();
            var existingTables = db.Model.GetEntityTypes()
                .Where(entityType => entityType.GetViewName() is null)
                .Select(entityType => new
                {
                    Name = entityType.GetTableName(),
                    Schema = entityType.GetSchema() ?? "dbo"
                })
                .Where(table => table.Name is not null)
                .Distinct()
                .ToArray();
            var tableValues = string.Join(", ", existingTables.Select(table =>
                $"(N'{table.Schema.Replace("'", "''", StringComparison.Ordinal)}', " +
                $"N'{table.Name!.Replace("'", "''", StringComparison.Ordinal)}')"));
            var missingTables = await db.Database.SqlQueryRaw<string>($"""
                SELECT QUOTENAME(expected.[Schema]) + N'.' + QUOTENAME(expected.[Name]) AS [Value]
                FROM (VALUES {tableValues}) AS expected([Schema], [Name])
                WHERE OBJECT_ID(QUOTENAME(expected.[Schema]) + N'.' + QUOTENAME(expected.[Name]), N'U') IS NULL
                """).ToListAsync();

            if (missingTables.Count == 0)
            {
                var reconciliationVersion = typeof(DbContext).Assembly.GetName().Version?.ToString(3)
                    ?? throw new InvalidOperationException("Could not determine the EF Core product version.");

                await db.Database.ExecuteSqlRawAsync("""
                    IF OBJECT_ID(N'[__EFMigrationsHistory]', N'U') IS NULL
                    BEGIN
                        CREATE TABLE [__EFMigrationsHistory] (
                            [MigrationId] nvarchar(150) NOT NULL,
                            [ProductVersion] nvarchar(32) NOT NULL,
                            CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
                        );
                    END;
                    """);

                foreach (var migration in knownMigrations)
                {
                    await db.Database.ExecuteSqlInterpolatedAsync($"""
                        INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
                        SELECT {migration}, {reconciliationVersion}
                        WHERE NOT EXISTS (
                            SELECT 1 FROM [__EFMigrationsHistory]
                            WHERE [MigrationId] = {migration})
                        """);
                }
            }
        }

        await db.Database.MigrateAsync();
        await ReportViews.EnsureReportViewsAsync(db);
        await DevDataSeeder.SeedAsync(db);      // TEMPORARY - remove with the test login (also gives demo accounts DevDataSeeder.DemoPassword)
    }
    catch (Exception ex)
    {
        app.Logger.LogCritical(ex,
            "Database migration/seeding failed. Did you run Add-Migration InitialCreate? " +
            "Is the ClinicDb connection string pointing at a reachable SQL Server?");
        throw;
    }
}

app.Run();

public partial class Program
{
    public const string AiRateLimitPolicy = "ai";
    public const int AiRequestsPerMinute = 10;
}
