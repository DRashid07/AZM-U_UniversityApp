using System.Text;
using System.Threading.RateLimiting;
using Azmiu.Api.Academic;
using Azmiu.Api.Announcements;
using Azmiu.Api.Auth;
using Azmiu.Api.Data;
using Azmiu.Api.Email;
using Azmiu.Api.Entities;
using Azmiu.Api.Hosting;
using Azmiu.Api.Outbox;
using Azmiu.Api.Schedule;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: true);
builder.Configuration.AddEnvironmentVariables();
builder.Configuration.AddCommandLine(args);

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
    .AddJwtBearer(options => options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwtOptions.Issuer,
        ValidateAudience = true,
        ValidAudience = jwtOptions.Audience,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
        ClockSkew = TimeSpan.FromSeconds(30)
    });

builder.Services.AddAuthorization();

var authPermitLimit = builder.Configuration.GetValue<int?>("RateLimiting:Auth:PermitLimit") ?? 120;
var socialPermitLimit = builder.Configuration.GetValue<int?>("RateLimiting:Social:PermitLimit") ?? 20;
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
});

builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection(EmailOptions.SectionName));
var emailOptions = builder.Configuration.GetSection(EmailOptions.SectionName).Get<EmailOptions>() ?? new EmailOptions();
if (!builder.Environment.IsDevelopment())
{
    if (!emailOptions.UseSmtp)
        throw new InvalidOperationException("Email:Smtp:Host produksiya mühitində təyin olunmalıdır — əks halda təsdiq məktubları tələbələrə göndərilmir.");
    if (string.IsNullOrWhiteSpace(builder.Configuration["Web:BaseUrl"]))
        throw new InvalidOperationException("Web:BaseUrl produksiya mühitində təyin olunmalıdır — məktublardakı təsdiq linkləri bu ünvana aparır.");
}
if (emailOptions.UseSmtp)
    builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
else
    builder.Services.AddScoped<IEmailSender, LoggingEmailSender>();

builder.Services.AddAzmiuDataProtection(builder.Configuration, builder.Environment);
builder.Services.AddSingleton<OutboxSignal>();
builder.Services.AddScoped<IOutboxWriter, OutboxWriter>();
builder.Services.AddHostedService<OutboxProcessor>();

builder.Services.AddMemoryCache();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IRefreshTokenService, RefreshTokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ISemesterService, SemesterService>();
builder.Services.AddScoped<IAcademicService, AcademicService>();
builder.Services.AddScoped<IScheduleService, ScheduleService>();
builder.Services.AddScoped<IAnnouncementService, AnnouncementService>();

builder.Services.AddForwardedHeadersSupport(builder.Configuration, builder.Environment);
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database")
    .AddCheck<OutboxHealthCheck>("outbox");

var app = builder.Build();

var migrateOnStartup = app.Configuration.GetValue<bool?>("Database:MigrateOnStartup") ?? app.Environment.IsDevelopment();
await DbInitializer.InitializeAsync(app.Services, new DbInitializerRun(
    Migrate: migrateOnStartup,
    SeedAdmin: !string.IsNullOrWhiteSpace(app.Configuration["SeedAdmin:Email"]),
    SeedDemo: app.Configuration.GetValue<bool?>("Seed:DemoData") ?? app.Environment.IsDevelopment()));

app.UseForwardedHeadersSupport(app.Configuration, app.Environment);

if (!app.Environment.IsDevelopment())
    app.UseHsts();

app.UseSecurityHeaders();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options => options.WithTitle("AZMİU API"));
}

app.MapGet("/health/live", () => Results.Json(new { status = "Healthy" }));
app.MapHealthChecks("/health/ready");

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();

app.Run();

public partial class Program { }
