using System.Text.RegularExpressions;
using ClassTrack.Api.Data;
using ClassTrack.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClassTrack.Api.Controllers;

public class ProblemInput
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public List<int>? TagIds { get; set; }
}

public class TagInput
{
    public string? Name { get; set; }
}

// FR-03: teachers create, edit, tag, search and delete their own problems.
[Authorize(Roles = Roles.Teacher)]
[Route("api/v1/problems")]
public class ProblemsController : ApiControllerBase
{
    public const int MaxTagsPerProblem = 6;
    private readonly AppDbContext db;

    public ProblemsController(AppDbContext db)
    {
        this.db = db;
    }

    // GET api/v1/problems?search=sort&tag=arrays
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] string? tag)
    {
        var query = db.Problems.AsNoTracking().Where(p => p.TeacherId == CurrentUserId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            query = query.Where(p => p.Title.Contains(term) || p.Description.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(tag))
        {
            string tagName = tag.Trim().ToLowerInvariant();
            query = query.Where(p => p.Tags.Any(t => t.Name == tagName));
        }

        var problems = await query
            .OrderBy(p => p.Title)
            .Select(p => new
            {
                p.Id,
                p.Title,
                p.Description,
                tags = p.Tags.OrderBy(t => t.Name).Select(t => new { t.Id, t.Name }).ToList(),
                usedInHomework = p.Homeworks.Count
            })
            .ToListAsync();

        return Ok(Success("Problems retrieved successfully.", problems));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var problem = await db.Problems.AsNoTracking()
            .Where(p => p.Id == id && p.TeacherId == CurrentUserId)
            .Select(p => new
            {
                p.Id,
                p.Title,
                p.Description,
                tags = p.Tags.OrderBy(t => t.Name).Select(t => new { t.Id, t.Name }).ToList()
            })
            .FirstOrDefaultAsync();

        if (problem == null)
            return NotFoundError("Problem");

        return Ok(Success("Problem retrieved successfully.", problem));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ProblemInput? input)
    {
        var (errors, tags) = await ValidateAsync(input);
        if (errors.Count > 0)
            return ValidationFailed(errors);

        var problem = new Problem
        {
            Title = input!.Title!.Trim(),
            Description = input.Description!.Trim(),
            TeacherId = CurrentUserId,
            Tags = tags
        };
        db.Problems.Add(problem);
        await db.SaveChangesAsync();

        return StatusCode(201, Success("Problem created successfully.", ToDto(problem)));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] ProblemInput? input)
    {
        var problem = await db.Problems.Include(p => p.Tags)
            .FirstOrDefaultAsync(p => p.Id == id && p.TeacherId == CurrentUserId);
        if (problem == null)
            return NotFoundError("Problem");

        var (errors, tags) = await ValidateAsync(input);
        if (errors.Count > 0)
            return ValidationFailed(errors);

        problem.Title = input!.Title!.Trim();
        problem.Description = input.Description!.Trim();
        problem.Tags.Clear();
        problem.Tags.AddRange(tags);
        await db.SaveChangesAsync();

        return Ok(Success("Problem updated successfully.", ToDto(problem)));
    }

    // A problem that is part of homework cannot be deleted, so students' records stay correct.
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var problem = await db.Problems.FirstOrDefaultAsync(p => p.Id == id && p.TeacherId == CurrentUserId);
        if (problem == null)
            return NotFoundError("Problem");

        if (await db.Homeworks.AnyAsync(h => h.Problems.Any(p => p.Id == id)))
            return Conflict(Error("IN_USE", "This problem is used in homework. Remove it from the homework first."));

        db.Problems.Remove(problem);
        await db.SaveChangesAsync();

        return Ok(Success("Problem deleted successfully.", null));
    }

    private static object ToDto(Problem p) => new
    {
        p.Id,
        p.Title,
        p.Description,
        tags = p.Tags.OrderBy(t => t.Name).Select(t => new { t.Id, t.Name }).ToList()
    };

    private async Task<(List<FieldError> Errors, List<Tag> Tags)> ValidateAsync(ProblemInput? input)
    {
        var errors = new List<FieldError>();
        var tags = new List<Tag>();

        if (input == null)
        {
            errors.Add(new FieldError("body", "A JSON request body is required."));
            return (errors, tags);
        }

        string title = input.Title?.Trim() ?? "";
        if (title.Length == 0)
            errors.Add(new FieldError("title", "Title is required."));
        else if (title.Length < 3 || title.Length > 150)
            errors.Add(new FieldError("title", "Title must contain between 3 and 150 characters."));

        string description = input.Description?.Trim() ?? "";
        if (description.Length == 0)
            errors.Add(new FieldError("description", "Description is required."));
        else if (description.Length < 10 || description.Length > 4000)
            errors.Add(new FieldError("description", "Description must contain between 10 and 4000 characters."));

        var tagIds = (input.TagIds ?? new List<int>()).Distinct().ToList();
        if (tagIds.Count > MaxTagsPerProblem)
            errors.Add(new FieldError("tagIds", $"A problem can have at most {MaxTagsPerProblem} tags."));
        else if (tagIds.Count > 0)
        {
            tags = await db.Tags.Where(t => tagIds.Contains(t.Id)).ToListAsync();
            if (tags.Count != tagIds.Count)
                errors.Add(new FieldError("tagIds", "One or more tags do not exist."));
        }

        return (errors, tags);
    }
}

// Tags are shared by all teachers; anyone signed in can read them, teachers can add new ones.
[Authorize]
[Route("api/v1/tags")]
public class TagsController : ApiControllerBase
{
    private static readonly Regex TagPattern = new("^[a-z0-9]+(-[a-z0-9]+)*$");
    private readonly AppDbContext db;

    public TagsController(AppDbContext db)
    {
        this.db = db;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var tags = await db.Tags.AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new { t.Id, t.Name, problemCount = t.Problems.Count })
            .ToListAsync();

        return Ok(Success("Tags retrieved successfully.", tags));
    }

    [Authorize(Roles = Roles.Teacher)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] TagInput? input)
    {
        string name = input?.Name?.Trim().ToLowerInvariant() ?? "";
        if (name.Length < 2 || name.Length > 50 || !TagPattern.IsMatch(name))
            return ValidationFailed(new List<FieldError>
            {
                new("name", "Use 2–50 lowercase letters, digits and dashes, for example \"two-pointers\".")
            });

        if (await db.Tags.AnyAsync(t => t.Name == name))
            return Conflict(Error("DUPLICATE", "This tag already exists."));

        var tag = new Tag { Name = name };
        db.Tags.Add(tag);
        await db.SaveChangesAsync();

        return StatusCode(201, Success("Tag created successfully.", new { tag.Id, tag.Name }));
    }
}
