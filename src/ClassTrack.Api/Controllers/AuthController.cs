using ClassTrack.Api.Data;
using ClassTrack.Api.Entities;
using ClassTrack.Api.Services;
using ClassTrack.Api.Services.Monitoring;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClassTrack.Api.Controllers;

public class LoginInput
{
    public string? Email { get; set; }
    public string? Password { get; set; }
}

// UC-1: sign in. Returns a signed token and the user's role.
[Route("api/v1/auth")]
public class AuthController : ApiControllerBase
{
    private readonly AppDbContext db;
    private readonly TokenService tokens;
    private readonly IPasswordHasher<User> hasher;
    private readonly MonitoringChecks monitoring;

    public AuthController(AppDbContext db, TokenService tokens, IPasswordHasher<User> hasher, MonitoringChecks monitoring)
    {
        this.db = db;
        this.tokens = tokens;
        this.hasher = hasher;
        this.monitoring = monitoring;
    }

    // POST api/v1/auth/login
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginInput? input)
    {
        var errors = new List<FieldError>();
        if (string.IsNullOrWhiteSpace(input?.Email))
            errors.Add(new FieldError("email", "Email is required."));
        if (string.IsNullOrWhiteSpace(input?.Password))
            errors.Add(new FieldError("password", "Password is required."));
        if (errors.Count > 0)
            return ValidationFailed(errors);

        string email = input!.Email!.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);

        bool passwordOk = user != null &&
            hasher.VerifyHashedPassword(user, user.PasswordHash, input.Password!) != PasswordVerificationResult.Failed;

        if (user == null || !passwordOk)
        {
            monitoring.OnFailedLogin(email, user?.Id);
            // The same message for a wrong email and a wrong password,
            // so the answer does not reveal which accounts exist.
            return Unauthorized(Error("INVALID_CREDENTIALS", "Email or password is incorrect."));
        }

        return Ok(Success("Signed in successfully.", new
        {
            token = tokens.CreateToken(user),
            user = new { user.Id, user.FullName, user.Email, user.Role }
        }));
    }

    // GET api/v1/auth/me — who is signed in.
    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var user = await db.Users.FindAsync(CurrentUserId);
        if (user == null)
            return NotFoundError("User");

        return Ok(Success("Current user.", new { user.Id, user.FullName, user.Email, user.Role }));
    }
}
