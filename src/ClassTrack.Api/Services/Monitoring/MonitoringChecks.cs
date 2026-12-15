using System.Globalization;
using ClassTrack.Api.Data;
using ClassTrack.Api.Services.Ai;
using Microsoft.EntityFrameworkCore;

namespace ClassTrack.Api.Services.Monitoring;

// Compares the live metrics with their thresholds and sends alerts (FR-12).
// Some checks run on each event (errors, failed logins, AI calls), the others
// every 15 seconds from MonitoringWorker (database, response time, business).
public class MonitoringChecks
{
    private readonly MonitoringState state;
    private readonly AlertService alerts;
    private readonly AiMetrics aiMetrics;

    public MonitoringChecks(MonitoringState state, AlertService alerts, AiMetrics aiMetrics)
    {
        this.state = state;
        this.alerts = alerts;
        this.aiMetrics = aiMetrics;
    }

    private static string N(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    // Called by the request middleware after every API request.
    public void OnRequest(long elapsedMs, int statusCode)
    {
        state.RecordRequest(elapsedMs, statusCode);
        if (statusCode < 500)
            return;

        int errors = state.ServerErrorsInLast(TimeSpan.FromMinutes(1));
        if (errors >= Thresholds.ServerErrorsPerMinute)
            _ = alerts.SendAsync("api-errors", "ALERT", "Too many server errors",
                "api_server_errors_per_minute", errors.ToString(), $">= {Thresholds.ServerErrorsPerMinute} per minute",
                "api-server-errors");
    }

    // Called by sign-in when a password is wrong. accountId is null for unknown emails.
    public void OnFailedLogin(string email, int? accountId)
    {
        int count = state.RecordFailedLogin(email, Thresholds.FailedLoginsWindow);
        if (count >= Thresholds.FailedLoginsPerAccount)
        {
            string account = accountId.HasValue ? $"account #{accountId}" : "an unknown account";
            _ = alerts.SendAsync($"failed-logins:{email}", "ALERT", $"Repeated failed sign-ins for {account}",
                "failed_logins_per_account_5min", count.ToString(), $">= {Thresholds.FailedLoginsPerAccount} in 5 minutes",
                "failed-logins");
        }
    }

    // Called after every AI call (subscribed in MonitoringWorker).
    public void OnAiCall(AiCall call, int consecutiveFailures)
    {
        if (!call.Success && consecutiveFailures >= Thresholds.AiFailuresInARow)
            _ = alerts.SendAsync("ai-failures", "WARNING", "AI requests are failing (fallback in use)",
                "ai_consecutive_failures", consecutiveFailures.ToString(), $">= {Thresholds.AiFailuresInARow} in a row",
                "ai-failures");

        var last = aiMetrics.Recent(TimeSpan.FromMinutes(30)).TakeLast(Thresholds.AiAvgResponseCalls).ToList();
        if (last.Count >= Thresholds.AiAvgResponseCalls)
        {
            double avg = last.Average(c => c.ElapsedMs);
            if (avg > Thresholds.AiAvgResponseMs)
                _ = alerts.SendAsync("ai-slow", "WARNING", "AI responses are slow",
                    "ai_avg_response_ms_last_5_calls", N(avg), $"> {N(Thresholds.AiAvgResponseMs)} ms", "ai-slow");
        }
    }

    // Every 15 seconds.
    public async Task RunPeriodicAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        await CheckDatabaseAsync(db, cancellationToken);

        var (avgMs, count) = state.ResponseTime(TimeSpan.FromMinutes(5));
        if (count >= Thresholds.AvgResponseMinRequests && avgMs > Thresholds.AvgResponseMs)
            _ = alerts.SendAsync("slow-api", "WARNING", "API responses are slow",
                "api_avg_response_ms_5min", N(avgMs), $"> {N(Thresholds.AvgResponseMs)} ms", "slow-api");

        if (state.LastDbCheckOk == true)
            await CheckHomeworkDeadlinesAsync(db, cancellationToken);
    }

    private async Task CheckDatabaseAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        bool ok;
        try
        {
            ok = await db.Database.CanConnectAsync(cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            ok = false;
        }

        state.LastDbCheckUtc = DateTime.UtcNow;
        state.LastDbCheckOk = ok;

        if (ok)
        {
            if (state.DbAlertActive)
            {
                state.DbAlertActive = false;
                _ = alerts.SendAsync("db-resolved", "RESOLVED", "Database is reachable again",
                    "database_failed_checks_in_a_row", "0", $">= {Thresholds.DbFailedChecksInARow}", "database-down",
                    ignoreCooldown: true);
            }
            state.DbConsecutiveFailures = 0;
            return;
        }

        state.DbConsecutiveFailures++;
        if (state.DbConsecutiveFailures >= Thresholds.DbFailedChecksInARow && !state.DbAlertActive)
        {
            state.DbAlertActive = true;
            _ = alerts.SendAsync("db-down", "ALERT", "Database check failed",
                "database_failed_checks_in_a_row", state.DbConsecutiveFailures.ToString(),
                $">= {Thresholds.DbFailedChecksInARow}", "database-down", ignoreCooldown: true);
        }
    }

    // Business metric: homework whose deadline just passed with low completion.
    private async Task CheckHomeworkDeadlinesAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var due = await db.Homeworks
            .Where(h => !h.LowCompletionAlertSent && h.DueDateUtc <= now)
            .ToListAsync(cancellationToken);
        if (due.Count == 0)
            return;

        foreach (var homework in due)
        {
            var numbers = await db.Homeworks
                .Where(h => h.Id == homework.Id)
                .Select(h => new
                {
                    GroupName = h.Group!.Name,
                    Problems = h.Problems.Count,
                    Students = h.Group.Members.Count,
                    Completed = h.Completions.Count
                })
                .FirstAsync(cancellationToken);

            int possible = numbers.Problems * numbers.Students;
            double percent = ProgressService.Percent(numbers.Completed, possible);
            if (possible > 0 && percent < Thresholds.CompletionAtDeadlinePercent)
                _ = alerts.SendAsync($"homework-{homework.Id}", "ALERT",
                    $"Low completion at deadline: homework #{homework.Id} \"{homework.Title}\" ({numbers.GroupName})",
                    "homework_completion_at_deadline_percent", N(percent),
                    $"< {N(Thresholds.CompletionAtDeadlinePercent)}%", "low-completion", ignoreCooldown: true);

            homework.LowCompletionAlertSent = true;
        }

        await db.SaveChangesAsync(cancellationToken);
        state.LastBusinessCheckUtc = now;
    }
}
