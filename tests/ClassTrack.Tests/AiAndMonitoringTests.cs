using ClassTrack.Api.Services;
using ClassTrack.Api.Services.Ai;
using ClassTrack.Api.Services.Monitoring;

namespace ClassTrack.Tests;

// Output checks, fallbacks and alert format: the logic the AI feature and
// monitoring depend on.
public class AiAndMonitoringTests
{
    private static readonly string[] Allowed = { "arrays", "strings", "hashing", "graphs", "math", "sorting" };

    [Fact]
    public void Valid_ai_answer_keeps_only_existing_tags()
    {
        var (tags, error) = TagOutputValidator.Validate("{\"tags\": [\"Arrays\", \"hashing\", \"quantum\", \"arrays\"]}", Allowed);
        Assert.Null(error);
        Assert.Equal(new[] { "arrays", "hashing" }, tags);
    }

    [Fact]
    public void Ai_answer_in_code_fence_is_accepted()
    {
        var (tags, error) = TagOutputValidator.Validate("```json\n{\"tags\": [\"graphs\"]}\n```", Allowed);
        Assert.Null(error);
        Assert.Equal(new[] { "graphs" }, tags);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json at all")]
    [InlineData("{\"labels\": [\"arrays\"]}")]
    [InlineData("{\"tags\": [\"unknown\", \"other\"]}")]
    public void Invalid_ai_answers_are_rejected(string raw)
    {
        var (tags, error) = TagOutputValidator.Validate(raw, Allowed);
        Assert.NotNull(error);
        Assert.Empty(tags);
    }

    [Fact]
    public void At_most_four_tags_are_kept()
    {
        var (tags, _) = TagOutputValidator.Validate("[\"arrays\",\"strings\",\"hashing\",\"graphs\",\"math\"]", Allowed);
        Assert.Equal(TagOutputValidator.MaxTags, tags.Count);
    }

    [Fact]
    public void Keyword_fallback_finds_graph_problems()
    {
        var tags = KeywordTagger.Suggest("Count islands in a grid using BFS from each land cell.", Allowed);
        Assert.Contains("graphs", tags);
    }

    private static GroupProgress SampleProgress() => new(1, "CS-101", 1, 3, 40,
        new List<StudentProgress>
        {
            new(1, "Nigar Mammadova", 5, 6, 83.3),
            new(2, "Murad Ismayilov", 2, 6, 33.3),
            new(3, "Elvin Rzayev", 0, 6, 0)
        },
        new List<HomeworkProgress>
        {
            new(1, "Week 1", DateTime.UtcNow, 3, 6, 9, 66.7),
            new(2, "Week 2", DateTime.UtcNow, 3, 1, 9, 11.1)
        });

    [Fact]
    public void Summary_check_accepts_plain_text_about_the_group()
    {
        var (text, error) = GroupSummaryService.Validate("**Nigar** is doing well; Murad and Elvin are behind.", SampleProgress());
        Assert.Null(error);
        Assert.DoesNotContain("**", text);
    }

    [Theory]
    [InlineData("Everyone is doing great.")]                       // names no student
    [InlineData("Contact nigar@classtrack.local about Nigar.")]    // contains an email
    [InlineData("{\"summary\": \"Nigar leads\"}")]                // JSON, not text
    public void Summary_check_rejects_bad_answers(string raw)
    {
        var (_, error) = GroupSummaryService.Validate(raw, SampleProgress());
        Assert.NotNull(error);
    }

    [Fact]
    public void Summary_check_rejects_too_long_answers()
    {
        var (_, error) = GroupSummaryService.Validate("Nigar " + new string('x', 700), SampleProgress());
        Assert.NotNull(error);
    }

    [Fact]
    public void Rule_based_summary_names_students_behind_and_weakest_homework()
    {
        string summary = GroupSummaryService.BuildRuleBasedSummary(SampleProgress());
        Assert.Contains("Nigar Mammadova leads", summary);
        Assert.Contains("Murad Ismayilov", summary);
        Assert.Contains("Elvin Rzayev", summary);
        Assert.Contains("Week 2", summary);
    }

    [Theory]
    [InlineData(0, 0, 0.0)]
    [InlineData(1, 3, 33.3)]
    [InlineData(3, 3, 100.0)]
    public void Percent_is_rounded_and_safe_for_zero(int done, int total, double expected)
    {
        Assert.Equal(expected, ProgressService.Percent(done, total));
    }

    [Fact]
    public void Alert_message_contains_metric_value_and_threshold()
    {
        string text = AlertService.Format("ALERT", "Database check failed", "database_failed_checks_in_a_row", "3", ">= 3",
            "database-down", new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc));
        Assert.Contains("metric: database_failed_checks_in_a_row", text);
        Assert.Contains("value: 3", text);
        Assert.Contains("threshold: >= 3", text);
        Assert.Contains("docs/monitoring.md#database-down", text);
    }

    [Fact]
    public void Ai_failures_are_counted_in_a_row_and_reset_on_success()
    {
        var metrics = new AiMetrics();
        metrics.Record("suggest-tags", false, 100, "timeout");
        metrics.Record("suggest-tags", false, 100, "timeout");
        Assert.Equal(2, metrics.ConsecutiveFailures);
        metrics.Record("suggest-tags", true, 100, null);
        Assert.Equal(0, metrics.ConsecutiveFailures);
    }

    [Fact]
    public void Failed_logins_are_counted_per_account()
    {
        var state = new MonitoringState();
        for (int i = 0; i < 9; i++)
            state.RecordFailedLogin("a@test.local", TimeSpan.FromMinutes(5));
        Assert.Equal(10, state.RecordFailedLogin("a@test.local", TimeSpan.FromMinutes(5)));
        Assert.Equal(1, state.RecordFailedLogin("b@test.local", TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void Evaluation_scores_hit_rate_precision_and_errors()
    {
        var score = TagEvaluation.Score(new List<(string[] Expected, List<string> Predicted, bool Ok, long Ms)>
        {
            (new[] { "arrays", "hashing" }, new List<string> { "arrays", "sorting" }, true, 100),
            (new[] { "graphs" }, new List<string> { "graphs" }, true, 300),
            (new[] { "math" }, new List<string>(), false, 15000)
        });
        Assert.Equal(1, score.Failed);
        Assert.Equal(33.3, score.ErrorRatePercent);
        Assert.Equal(66.7, score.HitRatePercent);
        Assert.Equal(75.0, score.PrecisionPercent);
        Assert.Equal(75.0, score.RecallPercent);
    }
}
