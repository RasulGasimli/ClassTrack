var builder = WebApplication.CreateBuilder(args);

// This project uses controllers to define its API endpoints.
builder.Services.AddControllers();

var app = builder.Build();

app.MapControllers();

app.Run();
