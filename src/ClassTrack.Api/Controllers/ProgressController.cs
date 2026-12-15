using ClassTrack.Api.Data;
using ClassTrack.Api.Entities;
using ClassTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClassTrack.Api.Controllers;

// FR-07: students see their own progress; teachers see progress by student and by group.
[Authorize]
[Route("api/v1/progress")]
public class ProgressController : ApiControllerBase
{
    private readonly AppDbContext db;
    private readonly ProgressService progress;

    public ProgressController(AppDbContext db, ProgressService progress)
    {
        this.db = db;
        this.progress = progress;
    }

    // GET api/v1/progress/groups/3
    [Authorize(Roles = Roles.Teacher)]
    [HttpGet("groups/{groupId:int}")]
    public async Task<IActionResult> ForGroup(int groupId)
    {
        var result = await progress.GetGroupProgressAsync(groupId);
        if (result == null || result.TeacherId != CurrentUserId)
            return NotFoundError("Group");

        return Ok(Success("Group progress retrieved successfully.", result));
    }

    // GET api/v1/progress/me
    [Authorize(Roles = Roles.Student)]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var groupIds = await db.GroupMembers
            .Where(m => m.StudentId == CurrentUserId)
            .Select(m => m.GroupId)
            .ToListAsync();

        var homeworks = await db.Homeworks.AsNoTracking()
            .Where(h => groupIds.Contains(h.GroupId))
            .OrderBy(h => h.DueDateUtc)
            .Select(h => new
            {
                h.Id,
                h.Title,
                GroupName = h.Group!.Name,
                h.DueDateUtc,
                Total = h.Problems.Count,
                Completed = h.Completions.Count(c => c.StudentId == CurrentUserId)
            })
            .ToListAsync();

        int completed = homeworks.Sum(h => h.Completed);
        int total = homeworks.Sum(h => h.Total);

        return Ok(Success("Your progress.", new
        {
            completed,
            total,
            percent = ProgressService.Percent(completed, total),
            homeworks = homeworks.Select(h => new
            {
                h.Id,
                h.Title,
                groupName = h.GroupName,
                dueDate = DateUtil.AsUtc(h.DueDateUtc),
                completed = h.Completed,
                total = h.Total,
                percent = ProgressService.Percent(h.Completed, h.Total)
            })
        }));
    }
}
