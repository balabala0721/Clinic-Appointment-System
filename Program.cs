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

QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddScoped<DrugInventoryPdfService>();
builder.Services.AddScoped<ReportPdfService>();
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

app.MapControllerRoute(name: "default", pattern: "{controller=Account}/{action=Login}/{id?}");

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
        var applied = await db.Database.GetAppliedMigrationsAsync();
        var stale = applied.Where(m => !known.Contains(m)).ToList();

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

            var baselineMigration = known.Order(StringComparer.Ordinal).First();
            var productVersion = typeof(DbContext).Assembly.GetName().Version?.ToString(3)
                ?? throw new InvalidOperationException("Could not determine the EF Core product version.");

            app.Logger.LogWarning(
                "Reconciled obsolete local EF migration history entries ({StaleMigrations}) to baseline {BaselineMigration}; " +
                "the existing complete table schema was not recreated or dropped.",
                string.Join(", ", stale), baselineMigration);

            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
                SELECT {baselineMigration}, {productVersion}
                WHERE NOT EXISTS (
                    SELECT 1 FROM [__EFMigrationsHistory]
                    WHERE [MigrationId] = {baselineMigration})
                """);

            applied = await db.Database.GetAppliedMigrationsAsync();
        }

        if (!applied.Any())
        {
            var creator = db.Database.GetService<IRelationalDatabaseCreator>();
            if (await creator.HasTablesAsync())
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

                var baselineMigration = known.Order(StringComparer.Ordinal).First();
                var productVersion = typeof(DbContext).Assembly.GetName().Version?.ToString(3)
                    ?? throw new InvalidOperationException("Could not determine the EF Core product version.");

                app.Logger.LogWarning(
                    "Existing database contains all mapped tables but no EF migration history. " +
                    "Recording baseline migration {Migration} without modifying existing tables; verify its columns and constraints match this build.",
                    baselineMigration);
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
                    VALUES ({baselineMigration}, {productVersion})
                    """);
            }
        }

        await db.Database.MigrateAsync();
        await ReportViews.EnsureReportViewsAsync(db);
        await DevDataSeeder.SeedAsync(db);      // TEMPORARY - remove with the test login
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
