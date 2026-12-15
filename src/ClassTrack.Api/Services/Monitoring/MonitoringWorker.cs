using ClassTrack.Api.Data;
using ClassTrack.Api.Services.Ai;

namespace ClassTrack.Api.Services.Monitoring;

// Runs the periodic checks every 15 seconds and listens to AI calls.
public class MonitoringWorker : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);

    private readonly IServiceScopeFactory scopes;
    private readonly MonitoringChecks checks;
    private readonly AiMetrics aiMetrics;
    private readonly ILogger<MonitoringWorker> logger;

    public MonitoringWorker(IServiceScopeFactory scopes, MonitoringChecks checks, AiMetrics aiMetrics,
        ILogger<MonitoringWorker> logger)
    {
        this.scopes = scopes;
        this.checks = checks;
        this.aiMetrics = aiMetrics;
        this.logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        aiMetrics.CallRecorded += checks.OnAiCall;

        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await checks.RunPeriodicAsync(db, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Monitoring check failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
