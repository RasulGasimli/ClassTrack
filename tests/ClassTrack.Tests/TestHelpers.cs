using System.Security.Claims;
using ClassTrack.Api.Data;
using ClassTrack.Api.Entities;
using ClassTrack.Api.Services.Ai;
using ClassTrack.Api.Services.Monitoring;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace ClassTrack.Tests;

// Shared setup: an in-memory database with two teachers, two students,
// one group per teacher, problems and one homework.
public class TestData
{
    public const string Password = "Secret123!";

    public AppDbContext Db { get; }
    public User TeacherA { get; } = new() { FullName = "Teacher A", Email = "a@test.local", Role = Roles.Teacher };
    public User TeacherB { get; } = new() { FullName = "Teacher B", Email = "b@test.local", Role = Roles.Teacher };
    public User StudentIn { get; } = new() { FullName = "Student In", Email = "in@test.local", Role = Roles.Student };
    public User StudentOut { get; } = new() { FullName = "Student Out", Email = "out@test.local", Role = Roles.Student };
    public Group GroupA { get; private set; } = null!;
    public Group GroupB { get; private set; } = null!;
    public Problem ProblemA1 { get; private set; } = null!;
    public Problem ProblemA2 { get; private set; } = null!;
    public Problem ProblemB1 { get; private set; } = null!;
    public Homework HomeworkA { get; private set; } = null!;

    public TestData()
    {
        Db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

        var hasher = new PasswordHasher<User>();
        foreach (var user in new[] { TeacherA, TeacherB, StudentIn, StudentOut })
            user.PasswordHash = hasher.HashPassword(user, Password);
        Db.Users.AddRange(TeacherA, TeacherB, StudentIn, StudentOut);

        GroupA = new Group { Name = "Group A", Teacher = TeacherA };
        GroupA.Members.Add(new GroupMember { Student = StudentIn });
        GroupB = new Group { Name = "Group B", Teacher = TeacherB };
        Db.Groups.AddRange(GroupA, GroupB);

        ProblemA1 = new Problem { Title = "Problem A1", Description = "First problem of teacher A.", Teacher = TeacherA };
        ProblemA2 = new Problem { Title = "Problem A2", Description = "Second problem of teacher A.", Teacher = TeacherA };
        ProblemB1 = new Problem { Title = "Problem B1", Description = "A problem of teacher B.", Teacher = TeacherB };
        Db.Problems.AddRange(ProblemA1, ProblemA2, ProblemB1);

        HomeworkA = new Homework
        {
            Title = "Homework A",
            Group = GroupA,
            DueDateUtc = DateTime.UtcNow.AddDays(3),
            Problems = new List<Problem> { ProblemA1 }
        };
        Db.Homeworks.Add(HomeworkA);
        Db.SaveChanges();
    }

    // Puts a signed-in user (id + role claims, as in the real token) on a controller.
    public static T As<T>(T controller, User user) where T : ControllerBase
    {
        var identity = new ClaimsIdentity(new[]
        {
            new Claim("sub", user.Id.ToString()),
            new Claim("role", user.Role)
        }, "test");
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
        return controller;
    }

    public static int Status(IActionResult result) =>
        Assert.IsAssignableFrom<IStatusCodeActionResult>(result).StatusCode ?? 200;

    public static MonitoringChecks Monitoring() =>
        new(new MonitoringState(),
            new AlertService(new SimpleHttpClientFactory(), new ConfigurationBuilder().Build(), NullLogger<AlertService>.Instance),
            new AiMetrics());

    private class SimpleHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }
}
