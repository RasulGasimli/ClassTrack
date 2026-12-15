using System.Text.Json;

namespace ClassTrack.Api.Services.Ai;

// Output check for AI tag suggestions (rubric: "output is checked against rules").
// Rules: the answer must be JSON with a "tags" list of strings; only tags that
// already exist are kept; duplicates are removed; at most 4 tags.
public static class TagOutputValidator
{
    public const int MaxTags = 4;

    public static (List<string> Tags, string? Error) Validate(string? raw, IReadOnlyCollection<string> allowed)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(raw))
            return (result, "Empty answer.");

        string text = StripCodeFence(raw.Trim());

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(text);
        }
        catch (JsonException)
        {
            return (result, "Answer is not valid JSON.");
        }

        using (doc)
        {
            JsonElement list;
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("tags", out var tagsProperty) &&
                tagsProperty.ValueKind == JsonValueKind.Array)
                list = tagsProperty;
            else if (doc.RootElement.ValueKind == JsonValueKind.Array)
                list = doc.RootElement;
            else
                return (result, "JSON does not contain a \"tags\" list.");

            var allowedSet = new HashSet<string>(allowed, StringComparer.OrdinalIgnoreCase);
            foreach (var item in list.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String)
                    continue;
                string name = (item.GetString() ?? "").Trim().ToLowerInvariant();
                if (allowedSet.Contains(name) && !result.Contains(name))
                    result.Add(name);
                if (result.Count == MaxTags)
                    break;
            }
        }

        return result.Count == 0
            ? (result, "None of the suggested tags exist in the tag list.")
            : (result, null);
    }

    // Some models wrap JSON in ```json ... ``` even when asked not to.
    private static string StripCodeFence(string text)
    {
        if (!text.StartsWith("```"))
            return text;
        int newLine = text.IndexOf('\n');
        text = newLine >= 0 ? text[(newLine + 1)..] : "";
        if (text.EndsWith("```"))
            text = text[..^3];
        return text.Trim();
    }
}
