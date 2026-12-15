using ClassTrack.Api.Entities;
using ClassTrack.Api.Services.Ai;
using ClassTrack.Api.Services.Monitoring;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClassTrack.Api.Controllers;

public class SimulateInput
{
    public bool Enabled { get; set; }
}

// Live metrics with their thresholds, recent alerts, and demo switches that
// trigger alerts on purpose during the presentation (Development only).
[Authorize(Roles = Roles.Teacher)]
[Route("api/v1/monitoring")]
public class MonitoringController : ApiControllerBase
{
    private readonly MonitoringState state;
    private readonly AlertService alerts;
    private readonly AiMetrics aiMetrics;
    private readonly IWebHostEnvironment env;
    private readonly IConfiguration config;

    public MonitoringController(MonitoringState state, AlertService alerts, AiMetrics aiMetrics,
        IWebHostEnvironment env, IConfiguration config)
    {
        this.state = state;
        this.alerts = alerts;
        this.aiMetrics = aiMetrics;
        this.env = env;
        this.config = config;
    }

    private bool DemoEnabled => env.IsDevelopment() || config["Monitoring:EnableDemoEndpoints"] == "true";

    [HttpGet("metrics")]
    public IActionResult Metrics()
    {
        int errors = state.ServerErrorsInLast(TimeSpan.FromMinutes(1));
        var (avgMs, requestCount) = state.ResponseTime(TimeSpan.FromMinutes(5));
        int maxFailedLogins = state.MaxFailedLoginsInLast(Thresholds.FailedLoginsWindow);
        var aiCalls = aiMetrics.Recent(TimeSpan.FromHours(1));
        var lastAi = aiCalls.TakeLast(Thresholds.AiAvgResponseCalls).ToList();
        double aiAvg = lastAi.Count == 0 ? 0 : Math.Round(lastAi.Average(c => c.ElapsedMs), 0);
        double fallbackRate = aiCalls.Count == 0 ? 0 : Math.Round(100.0 * aiCalls.Count(c => !c.Success) / aiCalls.Count, 1);

        var metrics = new object[]
        {
            Metric("system", "Server errors (last minute)", errors.ToString(), $">= {Thresholds.ServerErrorsPerMinute}",
                errors >= Thresholds.ServerErrorsPerMinute, Thresholds.ServerErrorsReason),
            Metric("system", "Database failed checks in a row", state.DbConsecutiveFailures.ToString(),
                $">= {Thresholds.DbFailedChecksInARow}", state.DbConsecutiveFailures >= Thresholds.DbFailedChecksInARow,
                Thresholds.DbReason),
            Metric("system", $"Average API response, 5 min ({requestCount} requests)", $"{avgMs} ms",
                $"> {Thresholds.AvgResponseMs} ms", requestCount >= Thresholds.AvgResponseMinRequests && avgMs > Thresholds.AvgResponseMs,
                Thresholds.ResponseReason),
            Metric("security", "Most failed sign-ins on one account (5 min)", maxFailedLogins.ToString(),
                $">= {Thresholds.FailedLoginsPerAccount}", maxFailedLogins >= Thresholds.FailedLoginsPerAccount,
                Thresholds.FailedLoginsReason),
            Metric("business", "Homework completion when the deadline passes", "checked at each deadline",
                $"< {Thresholds.CompletionAtDeadlinePercent}%", false, Thresholds.CompletionReason),
            Metric("ai", "AI failures in a row", aiMetrics.ConsecutiveFailures.ToString(),
                $">= {Thresholds.AiFailuresInARow}", aiMetrics.ConsecutiveFailures >= Thresholds.AiFailuresInARow,
                Thresholds.AiFailuresReason),
            Metric("ai", $"AI average response (last {lastAi.Count} calls)", $"{aiAvg} ms",
                $"> {Thresholds.AiAvgResponseMs} ms",
                lastAi.Count >= Thresholds.AiAvgResponseCalls && aiAvg > Thresholds.AiAvgResponseMs, Thresholds.AiResponseReason),
            Metric("ai", "AI fallback rate (last hour)", $"{fallbackRate}% of {aiCalls.Count} calls", "info only", false,
                "Shows how often teachers got a fallback instead of an AI answer.")
        };

        return Ok(Success("Monitoring metrics.", new
        {
            metrics,
            alerts = alerts.Recent,
            telegramConfigured = alerts.TelegramConfigured,
            aiOutageSimulated = GeminiClient.SimulateFailure,
            demoEnabled = DemoEnabled,
            lastDbCheckUtc = state.LastDbCheckUtc,
            checkIntervalSeconds = (int)MonitoringWorker.Interval.TotalSeconds
        }));
    }

    private static object Metric(string category, string name, string value, string threshold, bool alerting, string reason) =>
        new { category, name, value, threshold, status = alerting ? "alert" : "ok", reason };

    // Sends a test message to check that Telegram works.
    [HttpPost("test-alert")]
    public async Task<IActionResult> TestAlert()
    {
        var sent = await alerts.SendAsync("test", "TEST", "Test alert from the monitoring page",
            "test_alert", "1", "manual", "test-alert", ignoreCooldown: true);
        return sent!.Delivered
            ? Ok(Success("Test alert sent to Telegram.", sent))
            : StatusCode(502, Error("NOT_DELIVERED", sent.DeliveryError ?? "The alert was not delivered."));
    }

    // Demo: make every Gemini call fail, to show the fallback and the AI alert.
    [HttpPost("simulate/ai-outage")]
    public IActionResult SimulateAiOutage([FromBody] SimulateInput? input)
    {
        if (!DemoEnabled)
            return NotFoundError("Endpoint");
        GeminiClient.SimulateFailure = input?.Enabled ?? false;
        return Ok(Success(GeminiClient.SimulateFailure ? "AI outage simulation is ON." : "AI outage simulation is OFF.",
            new { aiOutageSimulated = GeminiClient.SimulateFailure }));
    }

    // Demo: one real unhandled server error (HTTP 500). Five within a minute fire the error alert.
    [HttpPost("simulate/server-error")]
    public IActionResult SimulateServerError()
    {
        if (!DemoEnabled)
            return NotFoundError("Endpoint");
        throw new InvalidOperationException("Simulated server error for the monitoring demo.");
    }
}
