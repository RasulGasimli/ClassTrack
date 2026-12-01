using ClassTrack.Api.Models;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;

namespace ClassTrack.Api.Controllers;

[Route("api/v1/homework")]
public class HomeworkController : ControllerBase
{
    // In-memory mock data. It resets whenever the application restarts.
    private static readonly List<Homework> homeworkList = new()
    {
        new Homework
        {
            Id = "hw-1001",
            Title = "Introduction to Algorithms",
            Description = "Solve the worksheet about algorithm complexity.",
            GroupId = "group-cs-1",
            DueDate = "2026-12-01T18:00:00",
            OwnerId = "user-a"
        },
        new Homework
        {
            Id = "hw-1002",
            Title = "C# Collections",
            Description = "Practice using lists and dictionaries.",
            GroupId = "group-cs-1",
            DueDate = "2026-12-05T18:00:00",
            OwnerId = "user-a"
        },
        new Homework
        {
            Id = "hw-1003",
            Title = "Database Fundamentals",
            Description = "Create an ER diagram for a school database.",
            GroupId = "group-db-2",
            DueDate = "2026-12-03T18:00:00",
            OwnerId = "user-b"
        },
        new Homework
        {
            Id = "hw-1004",
            Title = "SQL Queries",
            Description = "Write SELECT queries using JOIN.",
            GroupId = "group-db-2",
            DueDate = "2026-12-08T18:00:00",
            OwnerId = "user-b"
        }
    };

    private static int nextId = 1004;

    // GET: api/v1/homework
    // A teacher sees their own homework. Admin sees everything.
    [HttpGet]
    public IActionResult GetAll()
    {
        var user = GetUser();
        if (user == null)
            return Unauthorized(Error("UNAUTHORIZED", "A valid token is required."));

        List<Homework> result;

        if (user.Value.Role == "Administrator")
        {
            result = homeworkList;
        }
        else
        {
            result = homeworkList
                .Where(h => h.OwnerId == user.Value.Id)
                .ToList();
        }

        return Ok(new
        {
            success = true,
            message = "Homework retrieved successfully.",
            data = result,
            meta = new
            {
                total = result.Count,
                page = 1,
                perPage = result.Count
            }
        });
    }

    // GET: api/v1/homework/hw-1001
    [HttpGet("{id}")]
    public IActionResult GetById(string id)
    {
        var user = GetUser();
        if (user == null)
            return Unauthorized(Error("UNAUTHORIZED", "A valid token is required."));

        var homework = FindHomeworkForUser(id, user.Value);
        if (homework == null)
            return NotFound(Error("NOT_FOUND", "Homework was not found."));

        return Ok(Success("Homework retrieved successfully.", homework));
    }

    // POST: api/v1/homework
    [HttpPost]
    public IActionResult Create([FromBody] HomeworkInput? input)
    {
        var user = GetUser();
        if (user == null)
            return Unauthorized(Error("UNAUTHORIZED", "A valid token is required."));

        var errors = Validate(input);
        if (errors.Count > 0)
            return BadRequest(ValidationError(errors));

        var homework = new Homework
        {
            Id = "hw-" + (++nextId),
            Title = input!.Title!.Trim(),
            Description = input.Description!.Trim(),
            GroupId = input.GroupId!.Trim(),
            DueDate = input.DueDate!.Trim(),
            OwnerId = user.Value.Id
        };

        homeworkList.Add(homework);

        return StatusCode(201, Success("Homework created successfully.", homework));
    }

    // PUT: api/v1/homework/hw-1001
    [HttpPut("{id}")]
    public IActionResult Update(string id, [FromBody] HomeworkInput? input)
    {
        var user = GetUser();
        if (user == null)
            return Unauthorized(Error("UNAUTHORIZED", "A valid token is required."));

        var homework = FindHomeworkForUser(id, user.Value);
        if (homework == null)
            return NotFound(Error("NOT_FOUND", "Homework was not found."));

        var errors = Validate(input);
        if (errors.Count > 0)
            return BadRequest(ValidationError(errors));

        homework.Title = input!.Title!.Trim();
        homework.Description = input.Description!.Trim();
        homework.GroupId = input.GroupId!.Trim();
        homework.DueDate = input.DueDate!.Trim();

        return Ok(Success("Homework updated successfully.", homework));
    }

    // DELETE: api/v1/homework/hw-1001
    [HttpDelete("{id}")]
    public IActionResult Delete(string id)
    {
        var user = GetUser();
        if (user == null)
            return Unauthorized(Error("UNAUTHORIZED", "A valid token is required."));

        var homework = FindHomeworkForUser(id, user.Value);
        if (homework == null)
            return NotFound(Error("NOT_FOUND", "Homework was not found."));

        homeworkList.Remove(homework);

        return Ok(Success("Homework deleted successfully.", null));
    }

    // Reads the mock token from the Authorization header.
    // Example: Authorization: Bearer user-a-token
    private (string Id, string Role)? GetUser()
    {
        string header = Request.Headers["Authorization"].ToString();

        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return null;

        string token = header.Substring(7).Trim();

        if (token == "user-a-token")
            return ("user-a", "Teacher");

        if (token == "user-b-token")
            return ("user-b", "Teacher");

        if (token == "admin-token")
            return ("admin", "Administrator");

        return null;
    }

    // Finds a homework item only when the current user is allowed to see it.
    private Homework? FindHomeworkForUser(string id, (string Id, string Role) user)
    {
        var homework = homeworkList.FirstOrDefault(h => h.Id == id);

        if (homework == null)
            return null;

        if (user.Role == "Administrator" || homework.OwnerId == user.Id)
            return homework;

        return null;
    }

    // Checks the fields sent by the user.
    private List<object> Validate(HomeworkInput? input)
    {
        var errors = new List<object>();

        if (input == null)
        {
            errors.Add(new { field = "body", message = "A JSON request body is required." });
            return errors;
        }

        if (string.IsNullOrWhiteSpace(input.Title))
            errors.Add(new { field = "title", message = "Title is required." });
        else if (input.Title.Trim().Length < 3 || input.Title.Trim().Length > 100)
            errors.Add(new { field = "title", message = "Title must contain between 3 and 100 characters." });

        if (string.IsNullOrWhiteSpace(input.Description))
            errors.Add(new { field = "description", message = "Description is required." });
        else if (input.Description.Trim().Length > 1000)
            errors.Add(new { field = "description", message = "Description must not exceed 1000 characters." });

        if (string.IsNullOrWhiteSpace(input.GroupId))
            errors.Add(new { field = "groupId", message = "Group ID is required." });
        else if (input.GroupId.Trim().Length > 50)
            errors.Add(new { field = "groupId", message = "Group ID must not exceed 50 characters." });

        if (string.IsNullOrWhiteSpace(input.DueDate))
            errors.Add(new { field = "dueDate", message = "Due date is required." });
        else if (!DateTimeOffset.TryParse(input.DueDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            errors.Add(new { field = "dueDate", message = "Due date must be a valid date, for example 2026-12-15T18:00:00+04:00." });

        return errors;
    }

    private object Success(string message, object? data)
    {
        return new
        {
            success = true,
            message,
            data
        };
    }

    private object Error(string code, string message)
    {
        return new
        {
            success = false,
            error = new { code, message }
        };
    }

    private object ValidationError(List<object> details)
    {
        return new
        {
            success = false,
            error = new
            {
                code = "VALIDATION_ERROR",
                message = "The request contains invalid or missing fields.",
                details
            }
        };
    }
}
