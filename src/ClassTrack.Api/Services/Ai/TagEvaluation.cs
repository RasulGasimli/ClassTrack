namespace ClassTrack.Api.Services.Ai;

public record EvalCase(string Title, string Description, string[] Expected);

public record EvalRow(string Title, string[] Expected, List<string> Ai, string? AiError, long AiMs, List<string> Keyword);

public record MethodScore(int Answered, int Failed, double ErrorRatePercent, double HitRatePercent,
    double PrecisionPercent, double RecallPercent, double AvgMs, long P95Ms, long MaxMs);

public record EvalReport(DateTime RunAtUtc, string Model, int Cases, MethodScore Ai, MethodScore KeywordBaseline, List<EvalRow> Rows);

// Measures the AI tag suggestion on a fixed test set of 20 problems with known
// tags (rubric: "measured result on a test set"). The keyword fallback is
// scored on the same set as a baseline, so the numbers show what the AI adds.
//  - Hit rate: at least one suggested tag is correct.
//  - Precision: share of suggested tags that are correct.
//  - Recall: share of expected tags that were suggested.
//  - Error rate: AI calls that failed or gave an invalid answer.
public class TagEvaluation
{
    public static readonly EvalCase[] Cases =
    {
        new("Contains Duplicate", "Return true if any value appears at least twice in the integer array, otherwise false. Aim for linear time.", new[] { "arrays", "hashing" }),
        new("Longest Common Prefix", "Find the longest common prefix shared by all words in a list of strings.", new[] { "strings" }),
        new("Move Zeroes", "Move all zeros to the end of the array while keeping the order of the other elements, modifying the array in place.", new[] { "arrays", "two-pointers" }),
        new("Sort Colors", "Given an array with values 0, 1 and 2, sort it in a single pass without using a library sort.", new[] { "arrays", "sorting", "two-pointers" }),
        new("First Bad Version", "Versions are numbered 1..n and every version after a bad one is also bad. Find the first bad version with as few checks as possible.", new[] { "binary-search" }),
        new("Climbing Stairs", "You can climb 1 or 2 steps at a time. Count the distinct ways to reach the top of a staircase with n steps.", new[] { "dynamic-programming", "recursion" }),
        new("Jump Game", "Each element is the maximum jump length from that position. Decide if you can reach the last index starting from the first.", new[] { "greedy", "arrays" }),
        new("Course Schedule", "Given courses and their prerequisite pairs, decide whether it is possible to finish all courses (detect a cycle).", new[] { "graphs" }),
        new("Lowest Common Ancestor in a BST", "Given a binary search tree and two nodes, find their lowest common ancestor.", new[] { "trees" }),
        new("Greatest Common Divisor", "Compute the greatest common divisor of two positive integers using Euclid's algorithm.", new[] { "math", "recursion" }),
        new("Valid Anagram", "Decide whether two words contain exactly the same letters with the same counts.", new[] { "strings", "hashing", "sorting" }),
        new("Kth Largest Element", "Find the k-th largest element in an unsorted array of integers.", new[] { "arrays", "sorting" }),
        new("Permutations", "Return all possible orderings of a list of distinct integers.", new[] { "recursion" }),
        new("Longest Increasing Subsequence", "Find the length of the longest strictly increasing subsequence of an array; an O(n log n) solution exists.", new[] { "dynamic-programming", "binary-search" }),
        new("Minimum Number of Platforms", "Given train arrival and departure times, find the minimum number of platforms so that no train waits.", new[] { "greedy", "sorting" }),
        new("Clone Graph", "Return a deep copy of a connected undirected graph given one of its nodes, remembering already copied nodes.", new[] { "graphs", "hashing" }),
        new("Invert Binary Tree", "Mirror a binary tree by swapping the left and right child of every node.", new[] { "trees", "recursion" }),
        new("Power of Two", "Decide whether an integer is a power of two.", new[] { "math" }),
        new("Container With Most Water", "Given heights of vertical lines, pick two lines that hold the most water, moving inwards from both ends.", new[] { "arrays", "two-pointers", "greedy" }),
        new("Integer Square Root", "Return the integer part of the square root of a non-negative integer without using a library function.", new[] { "math", "binary-search" })
    };

    private readonly TagSuggestionService suggestions;
    private readonly GeminiClient gemini;

    public TagEvaluation(TagSuggestionService suggestions, GeminiClient gemini)
    {
        this.suggestions = suggestions;
        this.gemini = gemini;
    }

    public async Task<EvalReport> RunAsync(IReadOnlyCollection<string> allowed, int delayMs, CancellationToken cancellationToken)
    {
        var rows = new List<EvalRow>();
        foreach (var c in Cases)
        {
            var ai = await suggestions.TryAiAsync(c.Title, c.Description, allowed, cancellationToken);
            var keyword = KeywordTagger.Suggest(c.Title + " " + c.Description, allowed);
            rows.Add(new EvalRow(c.Title, c.Expected, ai.Tags, ai.Error, ai.ElapsedMs, keyword));

            // Stay under the free tier's requests-per-minute limit.
            if (delayMs > 0)
                await Task.Delay(delayMs, cancellationToken);
        }

        var aiScore = Score(rows.Select(r => (r.Expected, r.Ai, r.AiError == null, r.AiMs)).ToList());
        var keywordScore = Score(rows.Select(r => (r.Expected, r.Keyword, true, 0L)).ToList());
        return new EvalReport(DateTime.UtcNow, gemini.Model, Cases.Length, aiScore, keywordScore, rows);
    }

    public static MethodScore Score(List<(string[] Expected, List<string> Predicted, bool Ok, long Ms)> results)
    {
        var ok = results.Where(r => r.Ok).ToList();
        int failed = results.Count - ok.Count;

        double Avg(IEnumerable<double> values) => values.Any() ? values.Average() : 0;
        double R(double v) => Math.Round(v, 1);

        // Hit rate counts failures as misses; precision and recall are over valid answers.
        double hit = results.Count == 0 ? 0 : 100.0 * ok.Count(r => r.Predicted.Intersect(r.Expected).Any()) / results.Count;
        double precision = 100 * Avg(ok.Select(r => r.Predicted.Count == 0 ? 0 : (double)r.Predicted.Intersect(r.Expected).Count() / r.Predicted.Count));
        double recall = 100 * Avg(ok.Select(r => (double)r.Predicted.Intersect(r.Expected).Count() / r.Expected.Length));

        var times = results.Select(r => r.Ms).OrderBy(t => t).ToList();
        long p95 = times.Count == 0 ? 0 : times[Math.Min(times.Count - 1, (int)Math.Ceiling(0.95 * times.Count) - 1)];

        return new MethodScore(ok.Count, failed, R(results.Count == 0 ? 0 : 100.0 * failed / results.Count), R(hit),
            R(precision), R(recall), R(times.Count == 0 ? 0 : times.Average()), p95, times.Count == 0 ? 0 : times.Max());
    }
}
