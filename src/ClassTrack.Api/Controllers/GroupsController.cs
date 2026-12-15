using ClassTrack.Api.Data;
using ClassTrack.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClassTrack.Api.Controllers;

public class GroupInput
{
    public string? Name { get; set; }
}

public class AddStudentInput
{
    public int StudentId { get; set; }
}

// FR-02: teachers manage their own groups and the students in them.
// Every query is filtered by the signed-in teacher's id (FR-08).
[Authorize(Roles = Roles.Teacher)]
[Route("api/v1/groups")]
public class GroupsController : ApiControllerBase
{
    private readonly AppDbContext db;

    public GroupsController(AppDbContext db)
    {
        this.db = db;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var groups = await db.Groups.AsNoTracking()
            .Where(g => g.TeacherId == CurrentUserId)
            .OrderBy(g => g.Name)
            .Select(g => new
            {
                g.Id,
                g.Name,
                studentCount = g.Members.Count,
                homeworkCount = g.Homeworks.Count
            })
            .ToListAsync();

        return Ok(Success("Groups retrieved successfully.", groups));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var group = await db.Groups.AsNoTracking()
            .Where(g => g.Id == id && g.TeacherId == CurrentUserId)
            .Select(g => new
            {
                g.Id,
                g.Name,
                students = g.Members
                    .OrderBy(m => m.Student!.FullName)
                    .Select(m => new { m.Student!.Id, m.Student.FullName, m.Student.Email })
                    .ToList()
            })
            .FirstOrDefaultAsync();

        if (group == null)
            return NotFoundError("Group");

        return Ok(Success("Group retrieved successfully.", group));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] GroupInput? input)
    {
        var errors = Validate(input);
        if (errors.Count > 0)
            return ValidationFailed(errors);

        string name = input!.Name!.Trim();
        if (await db.Groups.AnyAsync(g => g.TeacherId == CurrentUserId && g.Name == name))
            return Conflict(Error("DUPLICATE", "You already have a group with this name."));

        var group = new Group { Name = name, TeacherId = CurrentUserId };
        db.Groups.Add(group);
        await db.SaveChangesAsync();

        return StatusCode(201, Success("Group created successfully.", new { group.Id, group.Name }));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] GroupInput? input)
    {
        var group = await db.Groups.FirstOrDefaultAsync(g => g.Id == id && g.TeacherId == CurrentUserId);
        if (group == null)
            return NotFoundError("Group");

        var errors = Validate(input);
        if (errors.Count > 0)
            return ValidationFailed(errors);

        string name = input!.Name!.Trim();
        if (await db.Groups.AnyAsync(g => g.TeacherId == CurrentUserId && g.Name == name && g.Id != id))
            return Conflict(Error("DUPLICATE", "You already have a group with this name."));

        group.Name = name;
        await db.SaveChangesAsync();

        return Ok(Success("Group updated successfully.", new { group.Id, group.Name }));
    }

    // Deleting a group also deletes its homework and completion records.
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var group = await db.Groups.FirstOrDefaultAsync(g => g.Id == id && g.TeacherId == CurrentUserId);
        if (group == null)
            return NotFoundError("Group");

        db.Groups.Remove(group);
        await db.SaveChangesAsync();

        return Ok(Success("Group deleted successfully.", null));
    }

    [HttpPost("{id:int}/students")]
    public async Task<IActionResult> AddStudent(int id, [FromBody] AddStudentInput? input)
    {
        var group = await db.Groups.FirstOrDefaultAsync(g => g.Id == id && g.TeacherId == CurrentUserId);
        if (group == null)
            return NotFoundError("Group");

        int studentId = input?.StudentId ?? 0;
        var student = await db.Users.FirstOrDefaultAsync(u => u.Id == studentId && u.Role == Roles.Student);
        if (student == null)
            return ValidationFailed(new List<FieldError> { new("studentId", "Choose an existing student.") });

        if (await db.GroupMembers.AnyAsync(m => m.GroupId == id && m.StudentId == studentId))
            return Conflict(Error("DUPLICATE", "This student is already in the group."));

        db.GroupMembers.Add(new GroupMember { GroupId = id, StudentId = studentId });
        await db.SaveChangesAsync();

        return StatusCode(201, Success("Student added to the group.", new { student.Id, student.FullName, student.Email }));
    }

    [HttpDelete("{id:int}/students/{studentId:int}")]
    public async Task<IActionResult> RemoveStudent(int id, int studentId)
    {
        bool ownsGroup = await db.Groups.AnyAsync(g => g.Id == id && g.TeacherId == CurrentUserId);
        if (!ownsGroup)
            return NotFoundError("Group");

        var member = await db.GroupMembers.FirstOrDefaultAsync(m => m.GroupId == id && m.StudentId == studentId);
        if (member == null)
            return NotFoundError("Student in this group");

        db.GroupMembers.Remove(member);
        await db.SaveChangesAsync();

        return Ok(Success("Student removed from the group.", null));
    }

    private static List<FieldError> Validate(GroupInput? input)
    {
        var errors = new List<FieldError>();
        string name = input?.Name?.Trim() ?? "";
        if (name.Length == 0)
            errors.Add(new FieldError("name", "Group name is required."));
        else if (name.Length < 2 || name.Length > 100)
            errors.Add(new FieldError("name", "Group name must contain between 2 and 100 characters."));
        return errors;
    }
}

// Teachers need the list of student accounts to add them to groups.
[Authorize(Roles = Roles.Teacher)]
[Route("api/v1/students")]
public class StudentsController : ApiControllerBase
{
    private readonly AppDbContext db;

    public StudentsController(AppDbContext db)
    {
        this.db = db;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var students = await db.Users.AsNoTracking()
            .Where(u => u.Role == Roles.Student)
            .OrderBy(u => u.FullName)
            .Select(u => new { u.Id, u.FullName, u.Email })
            .ToListAsync();

        return Ok(Success("Students retrieved successfully.", students));
    }
}
