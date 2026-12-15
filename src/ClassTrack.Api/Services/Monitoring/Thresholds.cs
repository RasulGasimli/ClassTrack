namespace ClassTrack.Api.Services.Monitoring;

// Every alert threshold in one place, each with its one-sentence reason (rubric).
// docs/monitoring.md lists the same values.
public static class Thresholds
{
    // System
    public const int ServerErrorsPerMinute = 5;
    public const string ServerErrorsReason =
        "Normal use gives 0 server errors, so 5 in one minute means a real bug or outage that many users are hitting, not one bad request.";

    public const int DbFailedChecksInARow = 3;
    public const string DbReason =
        "One failed check (every 15 s) can be a short blip; 3 in a row (about 45 s) means the database is really down and every page is failing.";

    public const double AvgResponseMs = 1000;
    public const int AvgResponseMinRequests = 20;
    public const string ResponseReason =
        "Pages start to feel slow above about 1 second, and our normal average is far below that; 20 requests are needed so one slow call does not trigger it.";

    // Security
    public const int FailedLoginsPerAccount = 10;
    public static readonly TimeSpan FailedLoginsWindow = TimeSpan.FromMinutes(5);
    public const string FailedLoginsReason =
        "A person who mistypes fails a few times; 10 failures on one account within 5 minutes looks like password guessing.";

    // Business
    public const double CompletionAtDeadlinePercent = 50;
    public const string CompletionReason =
        "If less than half of the assigned problems are done when the deadline passes, the teacher should follow up with the group while it is still fresh.";

    // AI
    public const int AiFailuresInARow = 3;
    public const string AiFailuresReason =
        "One failure can be a short rate limit; 3 in a row means teachers are only getting fallback answers.";

    public const double AiAvgResponseMs = 8000;
    public const int AiAvgResponseCalls = 5;
    public const string AiResponseReason =
        "Our AI timeout is 15 s; an average above 8 s over the last calls means the feature feels broken and is close to timing out.";
}
