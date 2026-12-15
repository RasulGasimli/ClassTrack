namespace ClassTrack.Api.Services.Monitoring;

// In-memory counters for the live metrics. Reset when the API restarts, which is
// fine for alerting on what is happening right now.
public class MonitoringState
{
    private readonly object gate = new();
    private readonly Queue<DateTime> serverErrors = new();
    private readonly Queue<(DateTime At, long Ms)> requests = new();
    private readonly Dictionary<string, Queue<DateTime>> failedLogins = new();

    public int DbConsecutiveFailures { get; set; }
    public bool DbAlertActive { get; set; }
    public DateTime? LastDbCheckUtc { get; set; }
    public bool? LastDbCheckOk { get; set; }
    public DateTime? LastBusinessCheckUtc { get; set; }

    public void RecordRequest(long elapsedMs, int statusCode)
    {
        var now = DateTime.UtcNow;
        lock (gate)
        {
            requests.Enqueue((now, elapsedMs));
            if (statusCode >= 500)
                serverErrors.Enqueue(now);
            Trim(now);
        }
    }

    public int ServerErrorsInLast(TimeSpan window)
    {
        var since = DateTime.UtcNow - window;
        lock (gate)
            return serverErrors.Count(t => t >= since);
    }

    public (double AverageMs, int Count) ResponseTime(TimeSpan window)
    {
        var since = DateTime.UtcNow - window;
        lock (gate)
        {
            var recent = requests.Where(r => r.At >= since).ToList();
            return (recent.Count == 0 ? 0 : Math.Round(recent.Average(r => r.Ms), 1), recent.Count);
        }
    }

    // Returns how many failed sign-ins this account had in the window, including this one.
    public int RecordFailedLogin(string account, TimeSpan window)
    {
        var now = DateTime.UtcNow;
        lock (gate)
        {
            if (!failedLogins.TryGetValue(account, out var queue))
                failedLogins[account] = queue = new Queue<DateTime>();
            queue.Enqueue(now);
            while (queue.Count > 0 && queue.Peek() < now - window)
                queue.Dequeue();
            return queue.Count;
        }
    }

    public int MaxFailedLoginsInLast(TimeSpan window)
    {
        var since = DateTime.UtcNow - window;
        lock (gate)
            return failedLogins.Values.Select(q => q.Count(t => t >= since)).DefaultIfEmpty(0).Max();
    }

    private void Trim(DateTime now)
    {
        while (serverErrors.Count > 0 && serverErrors.Peek() < now.AddMinutes(-10))
            serverErrors.Dequeue();
        while (requests.Count > 0 && (requests.Peek().At < now.AddMinutes(-10) || requests.Count > 5000))
            requests.Dequeue();
    }
}
