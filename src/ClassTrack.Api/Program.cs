using ClassTrack.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// This project uses controllers to define its API endpoints.
builder.Services.AddControllers();

// Database: SQL Server Express, connection string in appsettings.json.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("ClassTrack")));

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

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
