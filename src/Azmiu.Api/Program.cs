using System.Text;
using System.Threading.RateLimiting;
using Azmiu.Api.Academic;
using Azmiu.Api.Admin;
using Azmiu.Api.Announcements;
using Azmiu.Api.Audit;
using Azmiu.Api.Auth;
using Azmiu.Api.Cloud;
using Azmiu.Api.Contact;
using Azmiu.Api.Data;
using Azmiu.Api.Email;
using Azmiu.Api.Entities;
using Azmiu.Api.Hosting;
using Azmiu.Api.Notifications;
using Azmiu.Api.OpenApi;
using Azmiu.Api.Outbox;
using Azmiu.Api.Profile;
using Azmiu.Api.Reports;
using Azmiu.Api.Schedule;
using Azmiu.Api.SiteContent;
using Azmiu.Api.Storage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.IdentityModel.Tokens;

var runMode = HostRunModeParser.Parse(args);
var hostArgs = HostRunModeParser.StripModeArgs(args);

var builder = WebApplication.CreateBuilder(hostArgs);

builder.Configuration.AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: true);
builder.Configuration.AddEnvironmentVariables();
builder.Configuration.AddCommandLine(hostArgs);

ProductionGuard.Validate(builder.Configuration, builder.Environment, runMode);

builder.Services.AddAzmiuDatabase(builder.Configuration, builder.Environment);

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireDigit = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddRoles<ApplicationRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

// Təsdiq məktubundakı "24 saat" mətni ilə eyni qalmalıdır.
builder.Services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(24));

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwtOptions.Key) || jwtOptions.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key konfiqurasiyada təyin olunmalı və ən azı 32 simvol olmalıdır.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            // 2FA ara tokeni ayrıca audience daşıyır (TokenService.TwoFactorAudience) — burada keçmir.
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
            ClockSkew = TimeSpan.FromSeconds(30)
        };
        options.Events = new JwtBearerEvents
        {
            // İkinci qat: xüsusi təyinatlı token (purpose claim) heç vaxt access token sayılmır.
            OnTokenValidated = async context =>
            {
                if (context.Principal?.HasClaim(c => c.Type == TokenService.PurposeClaim) == true)
                {
                    context.Fail("Bu token giriş üçün deyil.");
                    return;
                }

                // Admin bloku access tokenin vaxtı bitənə qədər gözləmir.
                var sub = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (Guid.TryParse(sub, out var userId) &&
                    await context.HttpContext.RequestServices.GetRequiredService<BlockedUsers>().IsBlockedAsync(userId, context.HttpContext.RequestAborted))
                    context.Fail("Hesab bloklanıb.");
            }
        };
    });

builder.Services.AddAuthorization();

var authPermitLimit = builder.Configuration.GetValue<int?>("RateLimiting:Auth:PermitLimit") ?? 120;
var socialPermitLimit = builder.Configuration.GetValue<int?>("RateLimiting:Social:PermitLimit") ?? 20;
var contactPermitLimit = builder.Configuration.GetValue<int?>("RateLimiting:Contact:PermitLimit") ?? 60;
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = authPermitLimit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

    options.AddPolicy("social", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                ?? httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = socialPermitLimit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

    // Anonim müraciətlər Web-dən gəlir (IP Web-inkidir) — bu, ümumi tavandır; hər ziyarətçinin (IPv6-da /64) limiti
    // Web-dədir. Daxil olmuş istifadəçi öz kvotası ilə yazır: anonim spam tavanı doldursa da, onun müraciəti keçir.
    options.AddPolicy("contact", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                ?? httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = contactPermitLimit, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
});

builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection(EmailOptions.SectionName));
var emailOptions = builder.Configuration.GetSection(EmailOptions.SectionName).Get<EmailOptions>() ?? new EmailOptions();
if (emailOptions.UseSmtp)
    builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
else
    builder.Services.AddScoped<IEmailSender, LoggingEmailSender>();

builder.Services.AddAzmiuDataProtection(builder.Configuration, builder.Environment);
builder.Services.AddSingleton<OutboxSignal>();
builder.Services.AddScoped<IOutboxWriter, OutboxWriter>();
if (runMode == HostRunMode.Normal)
    builder.Services.AddHostedService<OutboxProcessor>();

builder.Services.AddMemoryCache();
// Audit qeydləri sorğunun istifadəçisini və IP-sini oxuyur.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IRefreshTokenService, RefreshTokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ISemesterService, SemesterService>();
builder.Services.AddScoped<IAcademicService, AcademicService>();
builder.Services.AddScoped<IScheduleService, ScheduleService>();
builder.Services.AddScoped<IScheduleDocuments, ScheduleDocuments>();
builder.Services.AddScoped<IAnnouncementService, AnnouncementService>();
builder.Services.AddScoped<ITeacherAdminService, TeacherAdminService>();
builder.Services.AddAzmiuFileStorage(builder.Configuration);
builder.Services.AddScoped<ICloudService, CloudService>();
builder.Services.AddSingleton<PortalUrls>();
builder.Services.AddSingleton<BlockedUsers>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<DeadlineReminders>();
builder.Services.AddScoped<IProfileService, ProfileService>();
builder.Services.AddScoped<IAccountRemoval, AccountRemoval>();
builder.Services.AddScoped<IUserAdminService, UserAdminService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IScheduleTransferService, ScheduleTransferService>();
builder.Services.AddScoped<IContactService, ContactService>();
builder.Services.AddScoped<ISiteContentService, SiteContentService>();
if (runMode == HostRunMode.Normal)
{
    builder.Services.AddHostedService<DeadlineReminderService>();
    builder.Services.AddHostedService<AnnouncementCleanupService>();
}

builder.Services.AddForwardedHeadersSupport(builder.Configuration, builder.Environment);
builder.Services.AddControllers();
builder.Services.AddAzmiuApiDocs(builder.Configuration, builder.Environment);

builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[] { "application/json", "application/problem+json" });
});
builder.Services.AddAzmiuOutputCache(builder.Configuration);

var migrateOnStartup = builder.Configuration.GetValue<bool?>("Database:MigrateOnStartup") ?? builder.Environment.IsDevelopment();
var healthChecks = builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database", tags: new[] { HealthTags.Ready })
    .AddCheck<OutboxHealthCheck>("outbox", tags: new[] { HealthTags.Startup })
    .AddCheck<StorageHealthCheck>("storage", tags: new[] { HealthTags.Startup });
if (!migrateOnStartup)
    healthChecks.AddCheck<PendingMigrationsHealthCheck>("pending-migrations", tags: new[] { HealthTags.Startup });

var app = builder.Build();

var seedAdminConfigured = !string.IsNullOrWhiteSpace(app.Configuration["SeedAdmin:Email"]);
if (runMode != HostRunMode.Normal)
{
    if (runMode == HostRunMode.BootstrapAdmin &&
        (!seedAdminConfigured || string.IsNullOrWhiteSpace(app.Configuration["SeedAdmin:Password"])))
        throw new InvalidOperationException($"{HostRunModeParser.BootstrapAdminArg} üçün SeedAdmin:Email və SeedAdmin:Password təyin olunmalıdır.");

    var maintenance = runMode == HostRunMode.MigrateOnly
        ? new DbInitializerRun(
            Migrate: true,
            SeedCore: true,
            SeedAdmin: seedAdminConfigured,
            SeedDemo: app.Configuration.GetValue<bool?>("Seed:DemoData") ?? false)
        : new DbInitializerRun(Migrate: false, SeedCore: true, SeedAdmin: true, SeedDemo: false);

    await DbInitializer.InitializeAsync(app.Services, maintenance);
    app.Logger.LogInformation("Baxım rejimi tamamlandı: {Mode}", runMode);
    return;
}

var startupRun = new DbInitializerRun(
    Migrate: migrateOnStartup,
    SeedCore: migrateOnStartup,
    SeedAdmin: migrateOnStartup && seedAdminConfigured,
    SeedDemo: app.Configuration.GetValue<bool?>("Seed:DemoData") ?? app.Environment.IsDevelopment());
if (startupRun.Migrate || startupRun.SeedDemo)
    await DbInitializer.InitializeAsync(app.Services, startupRun);

app.UseForwardedHeadersSupport(app.Configuration, app.Environment);

if (!app.Environment.IsDevelopment())
    app.UseHsts();

app.UseSecurityHeaders();

// Auth cavabları sıxılmır (BREACH): tokenlər sıxılma ölçüsündən təxmin edilə bilməsin.
app.UseWhen(
    ctx => !ctx.Request.Path.StartsWithSegments("/api/auth"),
    branch => branch.UseResponseCompression());

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(HealthTags.Ready) });
app.MapHealthChecks("/health/startup", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(HealthTags.Ready) || check.Tags.Contains(HealthTags.Startup)
});

app.UseAuthentication();
app.UseAuthorization();
app.UseOutputCache();
app.UseRateLimiter();

// Sənədlər: inkişafda açıq, produksiyada standart olaraq bağlı (açılarsa yalnız Admin rolu üçün).
app.MapAzmiuApiDocs();
app.MapControllers();

app.Run();

public partial class Program { }
