using Microsoft.EntityFrameworkCore;

namespace ClassTrack.Api.Data;

// The connection between our C# code and the SQL Server database.
// Tables (DbSet properties) are added in task 2: Teacher, Student, Group,
// Problem, Tag, Homework and Completion.
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }
}
