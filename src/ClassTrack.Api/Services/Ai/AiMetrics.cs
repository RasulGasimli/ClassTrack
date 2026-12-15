using System.Collections.Concurrent;

namespace ClassTrack.Api.Services.Ai;

public record AiCall(DateTime AtUtc, string Feature, bool Success, long ElapsedMs, string? Error);

// Remembers recent AI calls in memory, for the AI metrics in monitoring
// (failures in a row, fallback rate, response time).
public class AiMetrics
{
    private readonly ConcurrentQueue<AiCall> calls = new();
    private int consecutiveFailures;

    public event Action<AiCall, int>? CallRecorded;

    public int ConsecutiveFailures => consecutiveFailures;

    public void Record(string feature, bool success, long elapsedMs, string? error)
    {
        var call = new AiCall(DateTime.UtcNow, feature, success, elapsedMs, error);
        calls.Enqueue(call);
        while (calls.Count > 200 && calls.TryDequeue(out _))
        {
        }

        int failures;
        if (success)
        {
            Interlocked.Exchange(ref consecutiveFailures, 0);
            failures = 0;
        }
        else
        {
            failures = Interlocked.Increment(ref consecutiveFailures);
        }

        CallRecorded?.Invoke(call, failures);
    }

    public List<AiCall> Recent(TimeSpan window)
    {
        var since = DateTime.UtcNow - window;
        return calls.Where(c => c.AtUtc >= since).ToList();
    }
}
