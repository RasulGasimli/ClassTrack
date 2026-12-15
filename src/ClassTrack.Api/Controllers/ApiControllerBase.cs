using Microsoft.AspNetCore.Mvc;

namespace ClassTrack.Api.Controllers;

// Shared helpers for every API controller: the same JSON shape for
// success and error answers, and the signed-in user's id and role.
[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    // The id stored in the token's "sub" claim.
    protected int CurrentUserId => int.Parse(User.FindFirst("sub")!.Value);

    protected string CurrentUserRole => User.FindFirst("role")?.Value ?? "";

    protected static object Success(string message, object? data) => new
    {
        success = true,
        message,
        data
    };

    protected static object Error(string code, string message) => new
    {
        success = false,
        error = new { code, message }
    };

    protected IActionResult NotFoundError(string what) =>
        NotFound(Error("NOT_FOUND", $"{what} was not found."));

    protected IActionResult ValidationFailed(List<FieldError> details) =>
        BadRequest(new
        {
            success = false,
            error = new
            {
                code = "VALIDATION_ERROR",
                message = "The request contains invalid or missing fields.",
                details
            }
        });
}

// One problem with one field of a request.
public record FieldError(string Field, string Message);
