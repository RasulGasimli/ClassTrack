namespace ClassTrack.Api.Services.Ai;

// Fallback when the AI fails: suggests tags by looking for simple keywords.
// It is also the baseline the AI is compared against in the evaluation.
public static class KeywordTagger
{
    private static readonly Dictionary<string, string[]> Keywords = new()
    {
        ["arrays"] = new[] { "array", "list of", "index", "subarray", "element" },
        ["strings"] = new[] { "string", "character", "word", "sentence", "palindrome", "anagram", "prefix" },
        ["hashing"] = new[] { "hash", "dictionary", "lookup", "map ", "duplicate", "anagram", "frequency" },
        ["two-pointers"] = new[] { "two pointer", "both ends", "in place", "palindrome", "pair" },
        ["sorting"] = new[] { "sort", "order", "merge", "largest", "smallest" },
        ["binary-search"] = new[] { "binary search", "sorted array", "log n", "o(log n)", "first bad", "square root" },
        ["recursion"] = new[] { "recurs", "permutation", "subset", "backtrack" },
        ["dynamic-programming"] = new[] { "dynamic programming", "memo", "fewest", "ways to", "subsequence", "stairs" },
        ["greedy"] = new[] { "greedy", "maximum number of", "finishes first", "minimum number of", "jump" },
        ["graphs"] = new[] { "graph", "grid", "path", "bfs", "dfs", "island", "node", "edge", "prerequisite" },
        ["trees"] = new[] { "tree", "root", "leaf", "ancestor", "bst" },
        ["math"] = new[] { "prime", "sieve", "divisor", "gcd", "power of", "digit", "square root" }
    };

    public static List<string> Suggest(string text, IReadOnlyCollection<string> allowed, int max = TagOutputValidator.MaxTags)
    {
        string lower = " " + (text ?? "").ToLowerInvariant() + " ";
        var allowedSet = new HashSet<string>(allowed, StringComparer.OrdinalIgnoreCase);

        return Keywords
            .Where(k => allowedSet.Contains(k.Key))
            .Select(k => new { Tag = k.Key, Hits = k.Value.Count(word => lower.Contains(word)) })
            .Where(x => x.Hits > 0)
            .OrderByDescending(x => x.Hits)
            .ThenBy(x => x.Tag)
            .Take(max)
            .Select(x => x.Tag)
            .ToList();
    }
}
