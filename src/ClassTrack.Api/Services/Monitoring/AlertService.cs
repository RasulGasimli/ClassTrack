using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Json;

namespace ClassTrack.Api.Services.Monitoring;

public record SentAlert(DateTime AtUtc, string Level, string Title, string Metric, string Value, string Threshold,
    bool Delivered, string? DeliveryError);

// Sends alerts to the team Telegram channel through the free Telegram Bot API.
// The bot token and chat id come from user secrets or the environment and are never logged.
// Messages never contain passwords, tokens or student information.
public class AlertService
{
    private readonly IHttpClientFactory httpFactory;
    private readonly IConfiguration config;
    private readonly ILogger<AlertService> logger;
    private readonly ConcurrentDictionary<string, DateTime> lastSent = new();
    private readonly ConcurrentQueue<SentAlert> recent = new();

    public AlertService(IHttpClientFactory httpFactory, IConfiguration config, ILogger<AlertService> logger)
    {
        this.httpFactory = httpFactory;
        this.config = config;
        this.logger = logger;
    }

    public bool TelegramConfigured =>
        !string.IsNullOrWhiteSpace(config["Telegram:BotToken"]) && !string.IsNullOrWhiteSpace(config["Telegram:ChatId"]);

    // The same alert is not repeated within this time, so one problem does not flood the channel.
    public TimeSpan Cooldown =>
        TimeSpan.FromMinutes(double.TryParse(config["Monitoring:AlertCooldownMinutes"], NumberStyles.Float,
            CultureInfo.InvariantCulture, out double m) && m >= 0 ? m : 5);

    public IReadOnlyList<SentAlert> Recent => recent.Reverse().Take(20).ToList();

    // The alert text always includes the metric, its value and the threshold.
    public static string Format(string level, string title, string metric, string value, string threshold,
        string runbookAnchor, DateTime atUtc) =>
        $"[{level}] ClassTrack: {title}\n" +
        $"metric: {metric}\n" +
        $"value: {value}\n" +
        $"threshold: {threshold}\n" +
        $"time: {atUtc:yyyy-MM-dd HH:mm:ss} UTC\n" +
        $"response steps: docs/monitoring.md#{runbookAnchor}";

    public async Task<SentAlert?> SendAsync(string key, string level, string title, string metric, string value,
        string threshold, string runbookAnchor, bool ignoreCooldown = false)
    {
        var now = DateTime.UtcNow;
        if (!ignoreCooldown && lastSent.TryGetValue(key, out var previous) && now - previous < Cooldown)
            return null;
        lastSent[key] = now;

        string text = Format(level, title, metric, value, threshold, runbookAnchor, now);
        logger.LogWarning("Alert {Key}: {Text}", key, text.Replace('\n', ' '));

        bool delivered = false;
        string? deliveryError = null;
        if (!TelegramConfigured)
        {
            deliveryError = "Telegram is not configured (Telegram:BotToken / Telegram:ChatId).";
        }
        else
        {
            try
            {
                var client = httpFactory.CreateClient("telegram");
                client.Timeout = TimeSpan.FromSeconds(10);
                var response = await client.PostAsJsonAsync(
                    $"https://api.telegram.org/bot{config["Telegram:BotToken"]}/sendMessage",
                    new Dictionary<string, string> { ["chat_id"] = config["Telegram:ChatId"]!, ["text"] = text });
                delivered = response.IsSuccessStatusCode;
                if (!delivered)
                    deliveryError = $"Telegram returned HTTP {(int)response.StatusCode}.";
            }
            catch (Exception ex)
            {
                deliveryError = "Could not reach Telegram: " + ex.GetType().Name;
            }
        }

        if (deliveryError != null)
            logger.LogError("Alert {Key} was not delivered: {Error}", key, deliveryError);

        var sent = new SentAlert(now, level, title, metric, value, threshold, delivered, deliveryError);
        recent.Enqueue(sent);
        while (recent.Count > 50 && recent.TryDequeue(out _))
        {
        }
        return sent;
    }
}
