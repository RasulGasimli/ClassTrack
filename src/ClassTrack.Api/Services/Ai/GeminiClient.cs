using System.Net.Http.Json;
using System.Text.Json;

namespace ClassTrack.Api.Services.Ai;

// Any failure of the AI call: no key, timeout, HTTP error or an empty answer.
public class GeminiException : Exception
{
    public GeminiException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}

// Calls the Google Gemini API from the backend only. The API key never reaches
// the browser: it is read from user secrets or the environment ("Gemini:ApiKey").
public class GeminiClient
{
    private readonly HttpClient http;
    private readonly IConfiguration config;

    // Demo switch: when true, every call fails as if Gemini were down.
    // Turned on and off from the monitoring page/endpoint to show the fallback and the AI alert live.
    public static bool SimulateFailure { get; set; }

    public GeminiClient(HttpClient http, IConfiguration config)
    {
        this.http = http;
        this.config = config;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(config["Gemini:ApiKey"]);

    public string Model => config["Gemini:Model"] is { Length: > 0 } m ? m : "gemini-flash-latest";

    public int TimeoutSeconds => int.TryParse(config["Gemini:TimeoutSeconds"], out int t) && t > 0 ? t : 15;

    public async Task<string> GenerateAsync(string prompt, bool jsonOutput, CancellationToken cancellationToken = default)
    {
        if (SimulateFailure)
            throw new GeminiException("Simulated AI outage (demo switch is on).");
        if (!IsConfigured)
            throw new GeminiException("Gemini API key is not configured.");

        var generationConfig = new Dictionary<string, object> { ["temperature"] = 0.2 };
        if (jsonOutput)
            generationConfig["responseMimeType"] = "application/json";

        var body = new
        {
            contents = new[] { new { role = "user", parts = new[] { new { text = prompt } } } },
            generationConfig
        };

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(TimeoutSeconds));

        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://generativelanguage.googleapis.com/v1beta/models/{Model}:generateContent");
        request.Headers.Add("x-goog-api-key", config["Gemini:ApiKey"]);
        request.Content = JsonContent.Create(body);

        string responseText;
        int status;
        try
        {
            using var response = await http.SendAsync(request, timeout.Token);
            status = (int)response.StatusCode;
            responseText = await response.Content.ReadAsStringAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new GeminiException($"Gemini did not answer within {TimeoutSeconds} s.");
        }
        catch (HttpRequestException ex)
        {
            throw new GeminiException("Could not reach the Gemini API.", ex);
        }

        if (status < 200 || status > 299)
            throw new GeminiException($"Gemini returned HTTP {status}.");

        try
        {
            using var doc = JsonDocument.Parse(responseText);
            string? text = doc.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();

            if (string.IsNullOrWhiteSpace(text))
                throw new GeminiException("Gemini returned an empty answer.");
            return text;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException)
        {
            throw new GeminiException("Gemini's answer did not contain any text.", ex);
        }
    }
}
