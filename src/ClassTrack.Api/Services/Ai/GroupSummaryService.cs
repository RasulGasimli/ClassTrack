using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace ClassTrack.Api.Services.Ai;

public record GroupSummary(string Summary, string Source, long ElapsedMs, string? FailureReason);

// FR-10 / UC-5: a short written summary of a group's recorded progress.
// Only names and numbers are sent (no emails). The answer is checked and, if it
// fails, a summary is built from the same numbers by fixed rules.
public class GroupSummaryService
{
    public const int MaxLength = 600;
    private readonly GeminiClient gemini;
    private readonly AiMetrics metrics;
    private readonly ILogger<GroupSummaryService> logger;

    public GroupSummaryService(GeminiClient gemini, AiMetrics metrics, ILogger<GroupSummaryService> logger)
    {
        this.gemini = gemini;
        this.metrics = metrics;
        this.logger = logger;
    }

    public async Task<GroupSummary> SummarizeAsync(GroupProgress progress, CancellationToken cancellationToken = default)
    {
        if (progress.Homeworks.Count == 0 || progress.StudentCount == 0)
            return new GroupSummary(
                "No homework data yet. Assign homework to this group and the summary will appear once students start completing problems.",
                "no-data", 0, null);

        var watch = Stopwatch.StartNew();
        string? error;
        try
        {
            string raw = await gemini.GenerateAsync(BuildPrompt(progress), jsonOutput: false, cancellationToken);
            var (text, validationError) = Validate(raw, progress);
            if (validationError == null)
            {
                metrics.Record("group-summary", true, watch.ElapsedMilliseconds, null);
                return new GroupSummary(text!, "ai", watch.ElapsedMilliseconds, null);
            }
            error = "Invalid AI answer: " + validationError;
        }
        catch (GeminiException ex)
        {
            error = ex.Message;
        }

        metrics.Record("group-summary", false, watch.ElapsedMilliseconds, error);
        logger.LogWarning("AI group summary failed, using rule-based summary: {Reason}", error);
        return new GroupSummary(BuildRuleBasedSummary(progress), "fallback", watch.ElapsedMilliseconds, error);
    }

    public static string BuildPrompt(GroupProgress p)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("You help a programming teacher. Write a short summary of this group's homework progress.");
        sb.AppendLine("Rules: plain text, no markdown, 2 to 4 sentences, under 500 characters.");
        sb.AppendLine("Mention the overall completion, who is doing well, which students are behind (below 50%), and the weakest homework.");
        sb.AppendLine("Use only the names and numbers below. Do not invent anything.");
        sb.AppendLine();
        sb.AppendLine($"Group: {p.GroupName}");
        sb.AppendLine($"Overall completion: {p.OverallPercent.ToString(inv)}%");
        sb.AppendLine("Students (completed/assigned problems, percent):");
        foreach (var s in p.Students)
            sb.AppendLine($"- {s.FullName}: {s.Completed}/{s.Assigned}, {s.Percent.ToString(inv)}%");
        sb.AppendLine("Homework (percent of all students' problems completed):");
        foreach (var h in p.Homeworks)
            sb.AppendLine($"- {h.Title}: {h.Percent.ToString(inv)}%, due {h.DueDateUtc:yyyy-MM-dd}");
        return sb.ToString();
    }

    // Output check: plain text, not too long, no emails or JSON, and it must
    // name at least one real student of the group.
    public static (string? Text, string? Error) Validate(string? raw, GroupProgress p)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return (null, "Empty answer.");

        string text = raw.Replace("**", "").Replace("#", "").Trim();
        if (text.StartsWith("{") || text.StartsWith("["))
            return (null, "Answer is not plain text.");
        if (text.Length > MaxLength)
            return (null, $"Answer is longer than {MaxLength} characters.");
        if (text.Contains('@'))
            return (null, "Answer contains an email address.");

        bool namesStudent = p.Students.Any(s =>
            text.Contains(s.FullName.Split(' ')[0], StringComparison.OrdinalIgnoreCase));
        if (!namesStudent)
            return (null, "Answer does not mention any student of the group.");

        return (text, null);
    }

    // Fallback: the same kind of summary, built from the numbers by fixed rules.
    public static string BuildRuleBasedSummary(GroupProgress p)
    {
        var inv = CultureInfo.InvariantCulture;
        var parts = new List<string>
        {
            $"{p.GroupName} has completed {p.OverallPercent.ToString(inv)}% of all assigned problems."
        };

        var top = p.Students.OrderByDescending(s => s.Percent).FirstOrDefault();
        if (top != null && top.Percent > 0)
            parts.Add($"{top.FullName} leads with {top.Percent.ToString(inv)}%.");

        var behind = p.Students.Where(s => s.Percent < 50).Select(s => $"{s.FullName} ({s.Percent.ToString(inv)}%)").ToList();
        parts.Add(behind.Count > 0
            ? $"Below 50%: {string.Join(", ", behind)}."
            : "Every student is at 50% or above.");

        var weakest = p.Homeworks.OrderBy(h => h.Percent).FirstOrDefault();
        if (weakest != null)
            parts.Add($"The weakest homework is \"{weakest.Title}\" at {weakest.Percent.ToString(inv)}%.");

        return string.Join(" ", parts);
    }
}
