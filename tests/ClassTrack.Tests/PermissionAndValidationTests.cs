using System.Text;
using ClassTrack.Api.Controllers;
using ClassTrack.Api.Entities;
using ClassTrack.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using static ClassTrack.Tests.TestData;

namespace ClassTrack.Tests;

// Server-side checks: sign-in, roles/ownership (FR-08) and input validation.
public class PermissionAndValidationTests
{
    private static AuthController Auth(TestData data)
    {
        var settings = new JwtSettings(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(new string('k', 48))),
            "ClassTrack", "ClassTrack", TimeSpan.FromHours(1));
        return new AuthController(data.Db, new TokenService(settings), new PasswordHasher<User>(), Monitoring());
    }

    [Fact]
    public async Task Login_with_correct_password_succeeds()
    {
        var data = new TestData();
        var result = await Auth(data).Login(new LoginInput { Email = "A@TEST.local ", Password = Password });
        Assert.Equal(200, Status(result));
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401()
    {
        var data = new TestData();
        var result = await Auth(data).Login(new LoginInput { Email = "a@test.local", Password = "wrong" });
        Assert.Equal(401, Status(result));
    }

    [Fact]
    public async Task Login_without_fields_returns_400()
    {
        var data = new TestData();
        var result = await Auth(data).Login(new LoginInput());
        Assert.Equal(400, Status(result));
    }

    [Fact]
    public async Task Teacher_cannot_open_another_teachers_group()
    {
        var data = new TestData();
        var controller = As(new GroupsController(data.Db), data.TeacherA);
        Assert.Equal(200, Status(await controller.GetById(data.GroupA.Id)));
        Assert.Equal(404, Status(await controller.GetById(data.GroupB.Id)));
    }

    [Fact]
    public async Task Teacher_cannot_create_duplicate_group_name()
    {
        var data = new TestData();
        var controller = As(new GroupsController(data.Db), data.TeacherA);
        var result = await controller.Create(new GroupInput { Name = "Group A" });
        Assert.Equal(409, Status(result));
    }

    [Fact]
    public async Task Homework_with_past_due_date_is_rejected()
    {
        var data = new TestData();
        var controller = As(new HomeworkController(data.Db), data.TeacherA);
        var result = await controller.Create(new HomeworkInput
        {
            Title = "Late homework",
            GroupId = data.GroupA.Id,
            DueDate = DateTime.UtcNow.AddDays(-1).ToString("o"),
            ProblemIds = new List<int> { data.ProblemA1.Id }
        });
        Assert.Equal(400, Status(result));
        Assert.Equal(1, await data.Db.Homeworks.CountAsync());
    }

    [Fact]
    public async Task Homework_cannot_use_another_teachers_group_or_problems()
    {
        var data = new TestData();
        var controller = As(new HomeworkController(data.Db), data.TeacherA);
        var result = await controller.Create(new HomeworkInput
        {
            Title = "Not mine",
            GroupId = data.GroupB.Id,
            DueDate = DateTime.UtcNow.AddDays(2).ToString("o"),
            ProblemIds = new List<int> { data.ProblemB1.Id }
        });
        Assert.Equal(400, Status(result));
    }

    [Fact]
    public async Task Valid_homework_is_created()
    {
        var data = new TestData();
        var controller = As(new HomeworkController(data.Db), data.TeacherA);
        var result = await controller.Create(new HomeworkInput
        {
            Title = "Week 2",
            GroupId = data.GroupA.Id,
            DueDate = DateTime.UtcNow.AddDays(2).ToString("o"),
            ProblemIds = new List<int> { data.ProblemA1.Id, data.ProblemA2.Id }
        });
        Assert.Equal(201, Status(result));
        Assert.Equal(2, await data.Db.Homeworks.CountAsync());
    }

    [Fact]
    public async Task Student_marks_assigned_problem_once()
    {
        var data = new TestData();
        var controller = As(new HomeworkController(data.Db), data.StudentIn);
        Assert.Equal(200, Status(await controller.Complete(data.HomeworkA.Id, data.ProblemA1.Id)));
        Assert.Equal(200, Status(await controller.Complete(data.HomeworkA.Id, data.ProblemA1.Id)));
        Assert.Equal(1, await data.Db.Completions.CountAsync());
    }

    [Fact]
    public async Task Student_cannot_mark_problem_that_is_not_in_the_homework()
    {
        var data = new TestData();
        var controller = As(new HomeworkController(data.Db), data.StudentIn);
        Assert.Equal(404, Status(await controller.Complete(data.HomeworkA.Id, data.ProblemA2.Id)));
        Assert.Equal(0, await data.Db.Completions.CountAsync());
    }

    [Fact]
    public async Task Student_outside_the_group_cannot_mark_problems()
    {
        var data = new TestData();
        var controller = As(new HomeworkController(data.Db), data.StudentOut);
        Assert.Equal(404, Status(await controller.Complete(data.HomeworkA.Id, data.ProblemA1.Id)));
    }

    [Fact]
    public async Task Problem_validation_rejects_short_title_and_unknown_tag()
    {
        var data = new TestData();
        var controller = As(new ProblemsController(data.Db), data.TeacherA);
        var result = await controller.Create(new ProblemInput
        {
            Title = "X",
            Description = "Long enough description.",
            TagIds = new List<int> { 999 }
        });
        Assert.Equal(400, Status(result));
    }
}
