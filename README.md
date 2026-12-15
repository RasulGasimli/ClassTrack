# ClassTrack

ClassTrack is a web application that helps teachers manage students, programming problems, homework and progress in one place. Teachers organize students into groups, build a tagged problem bank and assign homework with deadlines. Students see their homework and tick the problems they have completed, and teachers follow progress by student and by group. Two AI features suggest tags for problems and summarize a group's progress, and a monitoring system sends Telegram alerts when something goes wrong.

CSCI 3509 – Intro to Software Engineering, term project. Author: Rasul Gasimli (20356).

## Features

| Area | What it does | Requirement |
|---|---|---|
| Sign-in | Email + password (hashed), signed JWT token, Teacher / Student roles checked on the server | FR-01, FR-08 |
| Groups | Teachers create groups and add or remove students | FR-02 |
| Problem bank | Create, edit, tag, search and delete problems | FR-03 |
| Homework | Assign problems to a group with a due date | FR-04 |
| Student homework | Students see their homework and mark problems completed (or undo) | FR-05, FR-06 |
| Progress | Students see their own progress; teachers see it by student and by homework | FR-07 |
| AI tag suggestions | Gemini suggests tags from the existing tag list; answer checked; keyword fallback | FR-09 |
| AI group summary | Gemini writes a short summary from the numbers; answer checked; rule-based fallback | FR-10 |
| Frontend | Responsive React app talking to the REST API | FR-11 |
| Monitoring | `/health`, system/security/business/AI metrics, Telegram alerts, GitHub Actions check | FR-12 |

More detail: [use cases](docs/use-cases.md) · [AI feature and evaluation](docs/ai-feature.md) · [monitoring and response steps](docs/monitoring.md) · [AI-use disclosure](docs/ai-use-disclosure.md)

## Tech stack

- **Frontend:** React (Vite), plain CSS
- **Backend:** C#, ASP.NET Core Web API (.NET 10), Entity Framework Core
- **Database:** SQL Server Express
- **AI:** Google Gemini API (called only from the backend)
- **Monitoring:** ASP.NET Core Health Checks, a background monitoring service, Telegram Bot API, GitHub Actions
- **Tests:** xUnit with the EF Core in-memory provider

```
Browser (React, :5173) ──/api──▶ ASP.NET Core API (:5080) ──▶ SQL Server Express
                                        │
                                        ├──▶ Google Gemini (AI features)
                                        └──▶ Telegram Bot API (alerts)
GitHub Actions ──every 5 min──▶ /health ──▶ Telegram (if down)
```

## Set up from scratch (Windows)

### 1. Install

- [.NET SDK 10 or newer](https://dotnet.microsoft.com/download)
- [Node.js LTS](https://nodejs.org) — or `winget install OpenJS.NodeJS.LTS`
- [SQL Server Express](https://www.microsoft.com/sql-server/sql-server-downloads) with the default instance name `SQLEXPRESS`
- Git

If PowerShell refuses to run `npm` ("running scripts is disabled"), run once:
`Set-ExecutionPolicy -Scope CurrentUser RemoteSigned`

### 2. Get the code

```powershell
git clone https://github.com/RasulGasimli/ClassTrack.git
cd ClassTrack
```

### 3. Configure secrets (never committed)

```powershell
cd src/ClassTrack.Api
dotnet user-secrets set "Gemini:ApiKey" "<key from https://aistudio.google.com/apikey>"
dotnet user-secrets set "Telegram:BotToken" "<token from @BotFather>"
dotnet user-secrets set "Telegram:ChatId" "<your chat id>"
```

Optional: `dotnet user-secrets set "Jwt:Key" "<any random text of 32+ characters>"` keeps users signed in across API restarts.
Without the Gemini key the AI features use their fallbacks; without Telegram, alerts are only logged.

The database connection is in `src/ClassTrack.Api/appsettings.json` (`Server=.\SQLEXPRESS;Database=ClassTrack;Trusted_Connection=True`). Change it if your SQL Server instance has another name.

### 4. Run the backend

```powershell
cd src/ClassTrack.Api
dotnet run
```

On first start the API creates the `ClassTrack` database from the migrations and fills it with demo data. Check http://localhost:5080/health — it should say `Healthy`.

### 5. Run the frontend (second terminal)

```powershell
cd client
npm install
npm run dev
```

Open http://localhost:5173.

### Demo accounts

All passwords: `Demo123!`

| Role | Email |
|---|---|
| Teacher | `leyla@classtrack.local`, `kamran@classtrack.local` |
| Student | `nigar@classtrack.local`, `murad@classtrack.local`, `aydan@classtrack.local`, `elvin@classtrack.local`, `sabina@classtrack.local`, `tural@classtrack.local` |

## Automated tests

```powershell
dotnet test
```

The tests cover sign-in, role and ownership checks, input validation, marking problems, the AI output checks and fallbacks, the evaluation scoring and the alert format.

## AI evaluation

Sign in as a teacher and call `POST /api/v1/ai/evaluate` (about a minute). It runs 20 problems with known tags and reports hit rate, precision, recall, error rate and response time for Gemini and for the keyword baseline. Results are in [docs/ai-feature.md](docs/ai-feature.md).

## API overview

All endpoints are under `/api/v1` and need `Authorization: Bearer <token>` except sign-in. Answers have the form `{ "success": true, "message": ..., "data": ... }` or `{ "success": false, "error": { "code", "message", "details" } }`.

| Method | Endpoint | Who |
|---|---|---|
| POST | `/auth/login`, GET `/auth/me` | anyone / signed in |
| GET, POST, PUT, DELETE | `/groups`, `/groups/{id}`, `/groups/{id}/students` | teacher |
| GET | `/students` | teacher |
| GET, POST | `/tags` | signed in / teacher |
| GET, POST, PUT, DELETE | `/problems?search=&tag=`, `/problems/{id}` | teacher |
| GET | `/homework`, `/homework/{id}` | teacher or student |
| POST, PUT, DELETE | `/homework`, `/homework/{id}` | teacher |
| POST, DELETE | `/homework/{id}/problems/{problemId}/complete` | student |
| GET | `/progress/groups/{groupId}` / `/progress/me` | teacher / student |
| POST | `/ai/suggest-tags`, `/ai/groups/{id}/summary`, `/ai/evaluate` | teacher |
| GET, POST | `/monitoring/metrics`, `/monitoring/test-alert`, `/monitoring/simulate/...` | teacher |
| GET | `/health` (outside `/api/v1`) | anyone |

Ready-made requests: [examples/requests.http](examples/requests.http).

## Project structure

```
client/                     React frontend (pages/, components/, api.js)
src/ClassTrack.Api/
  Controllers/              REST endpoints
  Entities/                 Database tables
  Data/                     DbContext (keys, constraints) and demo data
  Migrations/               EF Core migrations
  Services/                 Tokens, progress, AI (Ai/), monitoring (Monitoring/)
tests/ClassTrack.Tests/     xUnit tests
docs/                       Use cases, AI feature, monitoring, AI-use disclosure
.github/workflows/          Backend health check
```
