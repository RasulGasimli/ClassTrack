# Monitoring and Alerting

ClassTrack watches system, security, business and AI metrics. When a metric crosses its threshold, the backend sends a message to the team Telegram channel through the free Telegram Bot API. The live values, thresholds and sent alerts are on the teacher's **Monitoring** page (`GET /api/v1/monitoring/metrics`).

## How it works

- **Request middleware** measures every API request (response time, HTTP 5xx).
- **Sign-in** reports failed passwords per account.
- **AI services** report every Gemini call (success, response time).
- **MonitoringWorker** runs every 15 seconds: database check, average response time, homework deadlines.
- **GitHub Actions** (`.github/workflows/health-check.yml`) checks `/health` from outside every 5 minutes, so an alert is sent even when the backend is completely down.
- **AlertService** sends the Telegram message. The same alert is not repeated within 5 minutes (`Monitoring:AlertCooldownMinutes`).

Secrets (Telegram bot token, chat id, Gemini key) are stored in .NET user secrets or GitHub Actions secrets and never committed. Alerts never contain passwords, tokens or student information (accounts are shown by id only).

## Metrics and thresholds

| Category | Metric | Alert when | Why this threshold |
|---|---|---|---|
| System | `api_server_errors_per_minute` | ≥ 5 HTTP 5xx in 1 minute | Normal use gives 0 server errors, so 5 in one minute means a real bug or outage that many users are hitting, not one bad request. |
| System | `database_failed_checks_in_a_row` | ≥ 3 failed checks (every 15 s) | One failed check can be a short blip; 3 in a row (about 45 s) means the database is really down and every page is failing. |
| System | `api_avg_response_ms_5min` | > 1000 ms (with ≥ 20 requests) | Pages start to feel slow above about 1 second, and our normal average is far below that; 20 requests are needed so one slow call does not trigger it. |
| System | `backend_health_failed_checks` (GitHub Actions) | 3 failed `/health` checks in a row | Retries avoid false alarms from one network hiccup; 3 failures mean the backend is really unreachable. |
| Security | `failed_logins_per_account_5min` | ≥ 10 for one account in 5 minutes | A person who mistypes fails a few times; 10 failures on one account within 5 minutes looks like password guessing. |
| Business | `homework_completion_at_deadline_percent` | < 50% when the deadline passes | If less than half of the assigned problems are done when the deadline passes, the teacher should follow up with the group while it is still fresh. |
| AI | `ai_consecutive_failures` | ≥ 3 failed Gemini calls in a row | One failure can be a short rate limit; 3 in a row means teachers are only getting fallback answers. |
| AI | `ai_avg_response_ms_last_5_calls` | > 8000 ms | Our AI timeout is 15 s; an average above 8 s over the last calls means the feature feels broken and is close to timing out. |
| AI | AI fallback rate (last hour) | shown on the page, no alert | Shows how often teachers got a fallback instead of an AI answer. |

## Alert message format

Every alert includes the metric, its current value and the threshold:

```
[ALERT] ClassTrack: Database check failed
metric: database_failed_checks_in_a_row
value: 3
threshold: >= 3
time: 2026-12-15 10:42:05 UTC
response steps: docs/monitoring.md#database-down
```

Levels: `ALERT` (needs action now), `WARNING` (degraded), `RESOLVED` (back to normal).

## Response steps

<a id="api-server-errors"></a>
### Too many server errors (`api_server_errors_per_minute`)
1. Open the API console window and find the `Unhandled error on ...` log lines and their stack traces.
2. Check which endpoint fails and whether the database alert fired too (a database outage causes 5xx).
3. If a recent change caused it, revert that commit and restart the API (`dotnet run`).
4. Confirm the Monitoring page shows 0 server errors in the last minute.

<a id="database-down"></a>
### Database check failed (`database_failed_checks_in_a_row`)
1. Open **Services** (`services.msc`) and check that **SQL Server (SQLEXPRESS)** is **Running**; start it if not.
2. If it is running, open SSMS and connect to `.\SQLEXPRESS` to see whether the server answers.
3. Check the connection string in `appsettings.json`.
4. Wait for the `[RESOLVED]` message (sent automatically on the next successful check), then open `/health` to confirm "Healthy".

<a id="slow-api"></a>
### API responses are slow (`api_avg_response_ms_5min`)
1. Check CPU and memory of the machine (Task Manager) and whether SQL Server is busy.
2. Look in the API console for slow requests and see which page calls them.
3. Restart the API if memory keeps growing; check that the database alert is not also active.

<a id="failed-logins"></a>
### Repeated failed sign-ins (`failed_logins_per_account_5min`)
1. Note the account id in the alert and check with that user whether it was them.
2. If not, reset the account's password and tell the user.
3. If many accounts are affected, consider blocking the source and adding a sign-in rate limit.

<a id="low-completion"></a>
### Low completion at deadline (`homework_completion_at_deadline_percent`)
1. Open **Progress** for the group named in the alert and see which students are below 50%.
2. Use **Summarize with AI** to get a short overview.
3. Contact the students who are behind, or extend the due date (edit the homework) if the problems were too hard.

<a id="ai-failures"></a>
### AI requests are failing (`ai_consecutive_failures`)
1. Teachers still get fallback tags and summaries, so nothing is blocked; tell them to check tags by hand.
2. Check the API console for the reason: missing key, HTTP 429 (rate limit), HTTP 5xx from Google, or timeout.
3. Check the key with `dotnet user-secrets list` and the Gemini status page; wait if it is a rate limit.
4. On the Monitoring page, make sure the "AI outage" demo switch is OFF.

<a id="ai-slow"></a>
### AI responses are slow (`ai_avg_response_ms_last_5_calls`)
1. Check Google's Gemini status page for incidents.
2. Consider a faster model in `Gemini:Model`; the 15 s timeout keeps the page usable meanwhile.

<a id="backend-down"></a>
### Backend is down (`backend_health_failed_checks`, from GitHub Actions)
1. Check whether the API process is running; start it with `dotnet run` in `src/ClassTrack.Api`.
2. If it starts but `/health` says "Unhealthy", follow the database steps above.
3. If the public address is a tunnel, check that the tunnel is still running.

<a id="test-alert"></a>
### Test alert
Sent with **Send test alert** on the Monitoring page to confirm Telegram works. No action needed.

## Triggering alerts live (demo)

| Alert | How to trigger |
|---|---|
| AI failures | Monitoring → **Turn AI outage ON**, then click **Suggest tags with AI** 3 times (fallback appears each time). Turn it OFF afterwards. |
| Server errors | Monitoring → **Trigger 5 server errors**. |
| Database down | Stop the **SQL Server (SQLEXPRESS)** service; alert after ~45 s. Start it again for the `[RESOLVED]` message. |
| Low completion at deadline | Create homework due in 1–2 minutes for a group; leave it uncompleted until the deadline passes. |
| Failed sign-ins | Sign in 10 times with a wrong password for one account within 5 minutes. |

The demo triggers only exist when the API runs in the Development environment.

## Setup

```powershell
cd src/ClassTrack.Api
dotnet user-secrets set "Telegram:BotToken" "<bot token from @BotFather>"
dotnet user-secrets set "Telegram:ChatId" "<chat id>"
```

For the GitHub Actions check, add repository secrets `HEALTH_URL` (public address of `/health`, for example through a tunnel), `TELEGRAM_BOT_TOKEN` and `TELEGRAM_CHAT_ID`. Without `HEALTH_URL` the workflow skips the check.
