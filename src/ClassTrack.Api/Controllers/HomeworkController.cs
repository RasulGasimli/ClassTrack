using System.Globalization;
using ClassTrack.Api.Data;
using ClassTrack.Api.Entities;
using ClassTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClassTrack.Api.Controllers;

public class HomeworkInput
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public int GroupId { get; set; }
    public string? DueDate { get; set; }
    public List<int>? ProblemIds { get; set; }
}

// FR-04: teachers assign homework (problems + due date) to their groups.
// FR-05 / FR-06: students see their homework and mark their own problems completed.
[Authorize]
[Route("api/v1/homework")]
public class HomeworkController : ApiControllerBase
{
    public const int MaxProblemsPerHomework = 20;
    private readonly AppDbContext db;

    public HomeworkController(AppDbContext db)
    {
        this.db = db;
    }

    // GET api/v1/homework — a teacher sees homework of their groups,
    // a student sees homework of the groups they belong to.
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        if (CurrentUserRole == Roles.Teacher)
        {
            var rows = await db.Homeworks.AsNoTracking()
                .Where(h => h.Group!.TeacherId == CurrentUserId)
                .OrderBy(h => h.DueDateUtc)
                .Select(h => new
                {
                    h.Id,
                    h.Title,
                    h.Description,
                    h.GroupId,
                    GroupName = h.Group!.Name,
                    h.DueDateUtc,
                    ProblemCount = h.Problems.Count,
                    StudentCount = h.Group.Members.Count,
                    CompletedCount = h.Completions.Count
                })
                .ToListAsync();

            var result = rows.Select(h => new
            {
                h.Id,
                h.Title,
                h.Description,
                h.GroupId,
                groupName = h.GroupName,
                dueDate = DateUtil.AsUtc(h.DueDateUtc),
                isOverdue = h.DueDateUtc < DateTime.UtcNow,
                problemCount = h.ProblemCount,
                studentCount = h.StudentCount,
                completionPercent = ProgressService.Percent(h.CompletedCount, h.ProblemCount * h.StudentCount)
            });

            return Ok(Success("Homework retrieved successfully.", result));
        }

        var groupIds = await StudentGroupIdsAsync();
        var homeworks = await db.Homeworks.AsNoTracking()
            .Where(h => groupIds.Contains(h.GroupId))
            .Include(h => h.Group)
            .Include(h => h.Problems).ThenInclude(p => p.Tags)
            .AsSplitQuery()
            .OrderBy(h => h.DueDateUtc)
            .ToListAsync();

        var done = await StudentCompletionsAsync();
        return Ok(Success("Homework retrieved successfully.", homeworks.Select(h => ToStudentDto(h, done))));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var homework = await db.Homeworks.AsNoTracking()
            .Include(h => h.Group).ThenInclude(g => g!.Members)
            .Include(h => h.Problems).ThenInclude(p => p.Tags)
            .AsSplitQuery()
            .FirstOrDefaultAsync(h => h.Id == id);

        if (homework == null || !CanSee(homework))
            return NotFoundError("Homework");

        if (CurrentUserRole == Roles.Student)
            return Ok(Success("Homework retrieved successfully.", ToStudentDto(homework, await StudentCompletionsAsync())));

        return Ok(Success("Homework retrieved successfully.", new
        {
            homework.Id,
            homework.Title,
            homework.Description,
            homework.GroupId,
            groupName = homework.Group!.Name,
            dueDate = DateUtil.AsUtc(homework.DueDateUtc),
            problems = homework.Problems.OrderBy(p => p.Title).Select(p => new
            {
                p.Id,
                p.Title,
                tags = p.Tags.Select(t => t.Name).OrderBy(n => n).ToList()
            })
        }));
    }

    [Authorize(Roles = Roles.Teacher)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] HomeworkInput? input)
    {
        var (errors, dueUtc, problems) = await ValidateAsync(input, requireFutureDate: true);
        if (errors.Count > 0)
            return ValidationFailed(errors);

        var homework = new Homework
        {
            Title = input!.Title!.Trim(),
            Description = input.Description?.Trim() ?? "",
            GroupId = input.GroupId,
            DueDateUtc = dueUtc,
            Problems = problems
        };
        db.Homeworks.Add(homework);
        await db.SaveChangesAsync();

        return StatusCode(201, Success("Homework created successfully.", new { homework.Id, homework.Title }));
    }

    [Authorize(Roles = Roles.Teacher)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] HomeworkInput? input)
    {
        var homework = await db.Homeworks.Include(h => h.Problems)
            .FirstOrDefaultAsync(h => h.Id == id && h.Group!.TeacherId == CurrentUserId);
        if (homework == null)
            return NotFoundError("Homework");

        // A changed due date must be in the future; an unchanged one may already be past.
        var (errors, dueUtc, problems) = await ValidateAsync(input, requireFutureDate: false);
        if (errors.Count == 0 && Math.Abs((dueUtc - homework.DueDateUtc).TotalSeconds) > 1 && dueUtc <= DateTime.UtcNow)
            errors.Add(new FieldError("dueDate", "A new due date must be in the future."));
        if (errors.Count > 0)
            return ValidationFailed(errors);

        if (dueUtc > DateTime.UtcNow)
            homework.LowCompletionAlertSent = false;

        homework.Title = input!.Title!.Trim();
        homework.Description = input.Description?.Trim() ?? "";
        homework.GroupId = input.GroupId;
        homework.DueDateUtc = dueUtc;
        homework.Problems.Clear();
        homework.Problems.AddRange(problems);
        await db.SaveChangesAsync();

        return Ok(Success("Homework updated successfully.", new { homework.Id, homework.Title }));
    }

    [Authorize(Roles = Roles.Teacher)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var homework = await db.Homeworks.FirstOrDefaultAsync(h => h.Id == id && h.Group!.TeacherId == CurrentUserId);
        if (homework == null)
            return NotFoundError("Homework");

        db.Homeworks.Remove(homework);
        await db.SaveChangesAsync();

        return Ok(Success("Homework deleted successfully.", null));
    }

    // UC-4: a student marks one of their assigned problems as completed.
    [Authorize(Roles = Roles.Student)]
    [HttpPost("{id:int}/problems/{problemId:int}/complete")]
    public async Task<IActionResult> Complete(int id, int problemId)
    {
        var check = await FindStudentProblemAsync(id, problemId);
        if (check != null)
            return check;

        bool exists = await db.Completions.AnyAsync(c =>
            c.StudentId == CurrentUserId && c.HomeworkId == id && c.ProblemId == problemId);
        if (!exists)
        {
            db.Completions.Add(new Completion { StudentId = CurrentUserId, HomeworkId = id, ProblemId = problemId });
            await db.SaveChangesAsync();
        }

        return Ok(Success("Problem marked as completed.", new { homeworkId = id, problemId, completed = true }));
    }

    // UC-4, alternative path: undo.
    [Authorize(Roles = Roles.Student)]
    [HttpDelete("{id:int}/problems/{problemId:int}/complete")]
    public async Task<IActionResult> Uncomplete(int id, int problemId)
    {
        var check = await FindStudentProblemAsync(id, problemId);
        if (check != null)
            return check;

        var completion = await db.Completions.FirstOrDefaultAsync(c =>
            c.StudentId == CurrentUserId && c.HomeworkId == id && c.ProblemId == problemId);
        if (completion != null)
        {
            db.Completions.Remove(completion);
            await db.SaveChangesAsync();
        }

        return Ok(Success("Problem marked as not completed.", new { homeworkId = id, problemId, completed = false }));
    }

    // Returns an error result if the student may not mark this problem, otherwise null.
    private async Task<IActionResult?> FindStudentProblemAsync(int homeworkId, int problemId)
    {
        var homework = await db.Homeworks.AsNoTracking()
            .Include(h => h.Problems)
            .FirstOrDefaultAsync(h => h.Id == homeworkId && h.Group!.Members.Any(m => m.StudentId == CurrentUserId));
        if (homework == null)
            return NotFoundError("Homework");
        if (!homework.Problems.Any(p => p.Id == problemId))
            return NotFoundError("Problem in this homework");
        return null;
    }

    private bool CanSee(Homework homework) =>
        CurrentUserRole == Roles.Teacher
            ? homework.Group!.TeacherId == CurrentUserId
            : homework.Group!.Members.Any(m => m.StudentId == CurrentUserId);

    private async Task<List<int>> StudentGroupIdsAsync() =>
        await db.GroupMembers.Where(m => m.StudentId == CurrentUserId).Select(m => m.GroupId).ToListAsync();

    private async Task<HashSet<(int HomeworkId, int ProblemId)>> StudentCompletionsAsync()
    {
        var rows = await db.Completions.AsNoTracking()
            .Where(c => c.StudentId == CurrentUserId)
            .Select(c => new { c.HomeworkId, c.ProblemId })
            .ToListAsync();
        return rows.Select(r => (r.HomeworkId, r.ProblemId)).ToHashSet();
    }

    private static object ToStudentDto(Homework h, HashSet<(int HomeworkId, int ProblemId)> done)
    {
        var problems = h.Problems.OrderBy(p => p.Title).Select(p => new
        {
            p.Id,
            p.Title,
            p.Description,
            tags = p.Tags.Select(t => t.Name).OrderBy(n => n).ToList(),
            completed = done.Contains((h.Id, p.Id))
        }).ToList();
        int completed = problems.Count(p => p.completed);

        return new
        {
            h.Id,
            h.Title,
            h.Description,
            groupName = h.Group?.Name,
            dueDate = DateUtil.AsUtc(h.DueDateUtc),
            isOverdue = h.DueDateUtc < DateTime.UtcNow,
            problems,
            completed,
            total = problems.Count,
            percent = ProgressService.Percent(completed, problems.Count)
        };
    }

    private async Task<(List<FieldError> Errors, DateTime DueUtc, List<Problem> Problems)> ValidateAsync(
        HomeworkInput? input, bool requireFutureDate)
    {
        var errors = new List<FieldError>();
        var problems = new List<Problem>();
        DateTime dueUtc = default;

        if (input == null)
        {
            errors.Add(new FieldError("body", "A JSON request body is required."));
            return (errors, dueUtc, problems);
        }

        string title = input.Title?.Trim() ?? "";
        if (title.Length == 0)
            errors.Add(new FieldError("title", "Title is required."));
        else if (title.Length < 3 || title.Length > 150)
            errors.Add(new FieldError("title", "Title must contain between 3 and 150 characters."));

        if ((input.Description?.Trim().Length ?? 0) > 2000)
            errors.Add(new FieldError("description", "Description must not exceed 2000 characters."));

        bool ownsGroup = await db.Groups.AnyAsync(g => g.Id == input.GroupId && g.TeacherId == CurrentUserId);
        if (!ownsGroup)
            errors.Add(new FieldError("groupId", "Choose one of your groups."));

        if (string.IsNullOrWhiteSpace(input.DueDate))
            errors.Add(new FieldError("dueDate", "Due date is required."));
        else if (!DateTimeOffset.TryParse(input.DueDate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
            errors.Add(new FieldError("dueDate", "Due date must be a valid date, for example 2026-12-20T18:00:00+04:00."));
        else
        {
            dueUtc = parsed.UtcDateTime;
            if (requireFutureDate && dueUtc <= DateTime.UtcNow)
                errors.Add(new FieldError("dueDate", "Due date must be in the future."));
        }

        var problemIds = (input.ProblemIds ?? new List<int>()).Distinct().ToList();
        if (problemIds.Count == 0)
            errors.Add(new FieldError("problemIds", "Select at least one problem."));
        else if (problemIds.Count > MaxProblemsPerHomework)
            errors.Add(new FieldError("problemIds", $"A homework can have at most {MaxProblemsPerHomework} problems."));
        else
        {
            problems = await db.Problems.Where(p => problemIds.Contains(p.Id) && p.TeacherId == CurrentUserId).ToListAsync();
            if (problems.Count != problemIds.Count)
                errors.Add(new FieldError("problemIds", "One or more problems do not exist in your problem bank."));
        }

        return (errors, dueUtc, problems);
    }
}
