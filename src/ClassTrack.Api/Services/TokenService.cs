using System.Security.Claims;
using ClassTrack.Api.Entities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ClassTrack.Api.Services;

// Settings shared by the token creator and the token checker in Program.cs.
public record JwtSettings(SymmetricSecurityKey SigningKey, string Issuer, string Audience, TimeSpan Lifetime);

// Creates the signed token (JWT) that the frontend sends with every request.
// The token holds the user's id, name, email and role, and expires after a few hours.
public class TokenService
{
    private readonly JwtSettings settings;

    public TokenService(JwtSettings settings)
    {
        this.settings = settings;
    }

    public string CreateToken(User user)
    {
        var claims = new List<Claim>
        {
            new("sub", user.Id.ToString()),
            new("name", user.FullName),
            new("email", user.Email),
            new("role", user.Role)
        };

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            Expires = DateTime.UtcNow.Add(settings.Lifetime),
            SigningCredentials = new SigningCredentials(settings.SigningKey, SecurityAlgorithms.HmacSha256)
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}
