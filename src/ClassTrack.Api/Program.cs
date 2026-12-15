using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using ClassTrack.Api.Data;
using ClassTrack.Api.Entities;
using ClassTrack.Api.Services;
using ClassTrack.Api.Services.Ai;
using ClassTrack.Api.Services.Monitoring;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// This project uses controllers to define its API endpoints.
builder.Services.AddControllers();

// Database: SQL Server Express, connection string in appsettings.json.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("ClassTrack")));

// Sign-in: passwords are stored as salted hashes, and each request carries a
// signed token (JWT). The signing key comes from configuration (user secrets
// or an environment variable "Jwt__Key"). If none is set, a random key is made
// at start-up, which simply signs everyone out when the API restarts.
string? configuredKey = builder.Configuration["Jwt:Key"];
string jwtKey = !string.IsNullOrWhiteSpace(configuredKey) && configuredKey.Length >= 32
    ? configuredKey
    : Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
var jwtSettings = new JwtSettings(
    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)), "ClassTrack", "ClassTrack", TimeSpan.FromHours(8));

builder.Services.AddSingleton(jwtSettings);
builder.Services.AddSingleton<TokenService>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = jwtSettings.SigningKey,
            ValidateLifetime = true,
            NameClaimType = "name",
            RoleClaimType = "role"
        };
    });
builder.Services.AddAuthorization();

// Application services.
builder.Services.AddScoped<ProgressService>();

// AI (Gemini). The key is read from user secrets or the environment, never from the frontend.
builder.Services.AddHttpClient<GeminiClient>();
builder.Services.AddSingleton<AiMetrics>();
builder.Services.AddScoped<TagSuggestionService>();
builder.Services.AddScoped<GroupSummaryService>();
builder.Services.AddScoped<TagEvaluation>();

// Monitoring and alerting (FR-12): live metrics, checks every 15 s, Telegram alerts.
builder.Services.AddHttpClient("telegram");
builder.Services.AddSingleton<MonitoringState>();
builder.Services.AddSingleton<AlertService>();
builder.Services.AddSingleton<MonitoringChecks>();
builder.Services.AddHostedService<MonitoringWorker>();

// Health checks: /health answers "Healthy" only when the API is up
// and the database can be reached (used later by monitoring, FR-12).
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database");

var app = builder.Build();

// Create or update the tables from the migrations, then add demo data
// if the database is empty.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
    DbSeeder.Seed(db);
}

// Measures every API request (response time, server errors) and turns unhandled
// errors into a JSON 500 answer instead of a crash page.
app.Use(async (context, next) =>
{
    var watch = Stopwatch.StartNew();
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Unhandled error on {Path}", context.Request.Path);
        if (!context.Response.HasStarted)
        {
            context.Response.StatusCode = 500;
            await context.Response.WriteAsJsonAsync(new
            {
                success = false,
                error = new { code = "SERVER_ERROR", message = "Something went wrong on the server." }
            });
        }
        else
        {
            throw;
        }
    }
    finally
    {
        if (context.Request.Path.StartsWithSegments("/api"))
            context.RequestServices.GetRequiredService<MonitoringChecks>()
                .OnRequest(watch.ElapsedMilliseconds, context.Response.StatusCode);
    }
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
