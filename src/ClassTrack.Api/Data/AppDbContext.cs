using ClassTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace ClassTrack.Api.Data;

// The connection between our C# code and the SQL Server database.
// Each DbSet is one table. Keys, unique indexes, foreign keys and checks
// are configured below so the database itself protects the data.
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Group> Groups => Set<Group>();
    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<Problem> Problems => Set<Problem>();
    public DbSet<Homework> Homeworks => Set<Homework>();
    public DbSet<Completion> Completions => Set<Completion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Users: one account per email, role must be Teacher or Student.
        modelBuilder.Entity<User>(user =>
        {
            user.HasIndex(u => u.Email).IsUnique();
            user.ToTable(t => t.HasCheckConstraint("CK_Users_Role", "[Role] IN ('Teacher', 'Student')"));
        });

        // Groups: a teacher cannot have two groups with the same name.
        modelBuilder.Entity<Group>(group =>
        {
            group.HasIndex(g => new { g.TeacherId, g.Name }).IsUnique();
            group.HasOne(g => g.Teacher).WithMany().HasForeignKey(g => g.TeacherId).OnDelete(DeleteBehavior.Restrict);
        });

        // Group membership: composite primary key (GroupId, StudentId).
        modelBuilder.Entity<GroupMember>(member =>
        {
            member.HasKey(m => new { m.GroupId, m.StudentId });
            member.HasOne(m => m.Group).WithMany(g => g.Members).HasForeignKey(m => m.GroupId).OnDelete(DeleteBehavior.Cascade);
            member.HasOne(m => m.Student).WithMany().HasForeignKey(m => m.StudentId).OnDelete(DeleteBehavior.Restrict);
        });

        // Tags: names are unique.
        modelBuilder.Entity<Tag>().HasIndex(t => t.Name).IsUnique();

        // Problems: owned by a teacher, many-to-many with tags.
        modelBuilder.Entity<Problem>(problem =>
        {
            problem.HasOne(p => p.Teacher).WithMany().HasForeignKey(p => p.TeacherId).OnDelete(DeleteBehavior.Restrict);
            problem.HasMany(p => p.Tags).WithMany(t => t.Problems).UsingEntity(j => j.ToTable("ProblemTags"));
        });

        // Homework: belongs to a group, many-to-many with problems.
        modelBuilder.Entity<Homework>(homework =>
        {
            homework.HasOne(h => h.Group).WithMany(g => g.Homeworks).HasForeignKey(h => h.GroupId).OnDelete(DeleteBehavior.Cascade);
            homework.HasMany(h => h.Problems).WithMany(p => p.Homeworks).UsingEntity(j => j.ToTable("HomeworkProblems"));
        });

        // Completions: a student completes a problem of a homework only once.
        modelBuilder.Entity<Completion>(completion =>
        {
            completion.HasIndex(c => new { c.StudentId, c.HomeworkId, c.ProblemId }).IsUnique();
            completion.HasOne(c => c.Student).WithMany().HasForeignKey(c => c.StudentId).OnDelete(DeleteBehavior.Restrict);
            completion.HasOne(c => c.Homework).WithMany(h => h.Completions).HasForeignKey(c => c.HomeworkId).OnDelete(DeleteBehavior.Cascade);
            completion.HasOne(c => c.Problem).WithMany().HasForeignKey(c => c.ProblemId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
