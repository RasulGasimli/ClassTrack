using ClassTrack.Api.Data;
using ClassTrack.Api.Entities;
using ClassTrack.Api.Services;
using ClassTrack.Api.Services.Ai;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClassTrack.Api.Controllers;

public class SuggestTagsInput
{
    public string? Title { get; set; }
    public string? Description { get; set; }
}

// The two AI features (FR-09, FR-10) and the AI evaluation.
// All Gemini calls happen here on the server; the browser never sees the key.
[Authorize(Roles = Roles.Teacher)]
[Route("api/v1/ai")]
public class AiController : ApiControllerBase
{
    private readonly AppDbContext db;
    private readonly TagSuggestionService tagSuggestions;
    private readonly GroupSummaryService summaries;
    private readonly ProgressService progress;
    private readonly TagEvaluation evaluation;

    public AiController(AppDbContext db, TagSuggestionService tagSuggestions, GroupSummaryService summaries,
        ProgressService progress, TagEvaluation evaluation)
    {
        this.db = db;
        this.tagSuggestions = tagSuggestions;
        this.summaries = summaries;
        this.progress = progress;
        this.evaluation = evaluation;
    }

    // POST api/v1/ai/suggest-tags  — UC-2
    [HttpPost("suggest-tags")]
    public async Task<IActionResult> SuggestTags([FromBody] SuggestTagsInput? input, CancellationToken cancellationToken)
    {
        var errors = new List<FieldError>();
        string title = input?.Title?.Trim() ?? "";
        string description = input?.Description?.Trim() ?? "";
        if (title.Length < 3)
            errors.Add(new FieldError("title", "Enter a title (at least 3 characters) before asking for tags."));
        if (description.Length < 10)
            errors.Add(new FieldError("description", "Enter a description (at least 10 characters) before asking for tags."));
        if (title.Length > 150 || description.Length > 4000)
            errors.Add(new FieldError("description", "Title or description is too long."));
        if (errors.Count > 0)
            return ValidationFailed(errors);

        var allTags = await db.Tags.AsNoTracking().OrderBy(t => t.Name).ToListAsync(cancellationToken);
        var result = await tagSuggestions.SuggestAsync(title, description, allTags.Select(t => t.Name).ToList(), cancellationToken);

        var tags = allTags
            .Where(t => result.Tags.Contains(t.Name))
            .Select(t => new { t.Id, t.Name })
            .ToList();

        return Ok(Success(result.Message, new
        {
            tags,
            source = result.Source,
            message = result.Message,
            elapsedMs = result.ElapsedMs
        }));
    }

    // POST api/v1/ai/groups/3/summary  — UC-5
    [HttpPost("groups/{groupId:int}/summary")]
    public async Task<IActionResult> SummarizeGroup(int groupId, CancellationToken cancellationToken)
    {
        var groupProgress = await progress.GetGroupProgressAsync(groupId);
        if (groupProgress == null || groupProgress.TeacherId != CurrentUserId)
            return NotFoundError("Group");

        var result = await summaries.SummarizeAsync(groupProgress, cancellationToken);
        return Ok(Success("Summary created.", new
        {
            summary = result.Summary,
            source = result.Source,
            elapsedMs = result.ElapsedMs,
            failureReason = result.FailureReason
        }));
    }

    // POST api/v1/ai/evaluate?delayMs=2500 — runs the 20-problem test set (takes about a minute).
    [HttpPost("evaluate")]
    public async Task<IActionResult> Evaluate([FromQuery] int delayMs = 2500, CancellationToken cancellationToken = default)
    {
        var allowed = await db.Tags.AsNoTracking().Select(t => t.Name).ToListAsync(cancellationToken);
        var report = await evaluation.RunAsync(allowed, Math.Clamp(delayMs, 0, 10000), cancellationToken);
        return Ok(Success("Evaluation finished.", report));
    }
}
