using System.Diagnostics;

namespace ClassTrack.Api.Services.Ai;

public record TagSuggestion(List<string> Tags, string Source, string Message, long ElapsedMs, string? FailureReason);

public record AiAttempt(List<string> Tags, string? Error, long ElapsedMs);

// FR-09 / UC-2: suggests tags for a problem from its title and description.
// The AI may only choose from the existing tags, its answer is validated, and
// any failure falls back to keyword matching. The teacher always approves.
public class TagSuggestionService
{
    private readonly GeminiClient gemini;
    private readonly AiMetrics metrics;
    private readonly ILogger<TagSuggestionService> logger;

    public TagSuggestionService(GeminiClient gemini, AiMetrics metrics, ILogger<TagSuggestionService> logger)
    {
        this.gemini = gemini;
        this.metrics = metrics;
        this.logger = logger;
    }

    public static string BuildPrompt(string title, string description, IEnumerable<string> allowed) =>
        "You label programming exercises for a teacher.\n" +
        $"Allowed tags: {string.Join(", ", allowed)}.\n" +
        "Choose 1 to 4 tags from the allowed list that best describe the techniques needed to solve the problem. " +
        "Use only tags from the list, exactly as written.\n" +
        "Answer with JSON only, in this form: {\"tags\": [\"tag-one\", \"tag-two\"]}\n\n" +
        $"Problem title: {title}\n" +
        $"Problem description: {description}";

    // One AI call with output checks, no fallback. Used directly by the evaluation.
    public async Task<AiAttempt> TryAiAsync(string title, string description, IReadOnlyCollection<string> allowed,
        CancellationToken cancellationToken = default)
    {
        var watch = Stopwatch.StartNew();
        string? error;
        var tags = new List<string>();
        try
        {
            string raw = await gemini.GenerateAsync(BuildPrompt(title, description, allowed), jsonOutput: true, cancellationToken);
            (tags, error) = TagOutputValidator.Validate(raw, allowed);
            if (error != null)
                error = "Invalid AI answer: " + error;
        }
        catch (GeminiException ex)
        {
            error = ex.Message;
        }

        watch.Stop();
        metrics.Record("suggest-tags", error == null, watch.ElapsedMilliseconds, error);
        return new AiAttempt(tags, error, watch.ElapsedMilliseconds);
    }

    public async Task<TagSuggestion> SuggestAsync(string title, string description, IReadOnlyCollection<string> allowed,
        CancellationToken cancellationToken = default)
    {
        var attempt = await TryAiAsync(title, description, allowed, cancellationToken);
        if (attempt.Error == null)
            return new TagSuggestion(attempt.Tags, "ai",
                "Suggested by AI from your tag list. Check them before saving.", attempt.ElapsedMs, null);

        logger.LogWarning("AI tag suggestion failed, using keyword fallback: {Reason}", attempt.Error);
        var fallback = KeywordTagger.Suggest(title + " " + description, allowed);
        string message = fallback.Count > 0
            ? $"AI is unavailable ({attempt.Error}). Tags were guessed from keywords — please check them."
            : $"AI is unavailable ({attempt.Error}). Please choose the tags by hand.";
        return new TagSuggestion(fallback, "fallback", message, attempt.ElapsedMs, attempt.Error);
    }
}
