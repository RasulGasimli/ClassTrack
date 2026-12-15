using Microsoft.AspNetCore.Mvc;

namespace ClassTrack.Api.Controllers;

[Route("api/v1/greeting")]
public class GreetingController : ControllerBase
{
    [HttpGet]
    public ContentResult Get()
    {
        string html = @"
<!DOCTYPE html>
<html lang='en'>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1'>
    <title>ClassTrack API</title>
    <style>
        body { font-family: Arial, sans-serif; background: #f3f5f9; color: #202938; margin: 0; padding: 30px; }
        main { max-width: 850px; margin: auto; background: white; padding: 30px; border-radius: 12px; }
        h1 { color: #2457a7; }
        h2 { margin-top: 28px; }
        li { margin: 9px 0; }
        code { background: #edf1f7; padding: 3px 6px; border-radius: 4px; }
        .status { color: #187342; font-weight: bold; }
    </style>
</head>
<body>
<main>
    <h1>Welcome to ClassTrack</h1>
    <p>ClassTrack helps teachers manage students, programming problems, homework and progress in one place.</p>

    <h2>Team members</h2>
    <ul>
        <li>Rasul Gasimli - 20356 - Backend, frontend, AI integration, monitoring, testing.</li>
    </ul>

    <h2>Main endpoints</h2>
    <ul>
        <li><code>GET /health</code> — API and database status.</li>
        <li><code>POST /api/v1/auth/login</code> — Sign in, returns a token.</li>
        <li><code>/api/v1/groups</code>, <code>/api/v1/students</code> — Groups and members (teachers).</li>
        <li><code>/api/v1/problems</code>, <code>/api/v1/tags</code> — Problem bank with tags and search.</li>
        <li><code>/api/v1/homework</code> — Homework; students mark problems completed.</li>
        <li><code>/api/v1/progress</code> — Progress by student and group.</li>
    </ul>

    <p class='status'>API is running — version v1</p>
</main>
</body>
</html>";

        return Content(html, "text/html; charset=utf-8");
    }
}
