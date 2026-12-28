using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace ClientOps.Api.Controllers;

public record LoginRequest(string Email, string Password);

[ApiController]
[Route("api/auth")]
public class AuthController(IConfiguration config) : ControllerBase
{
    // Demo user store. In production this is replaced by the client identity
    // provider (Entra ID / OIDC) or ASP.NET Core Identity with hashed passwords.
    private static readonly Dictionary<string, (string Password, string Role)> Users = new()
    {
        ["demo@fde.io"] = ("demo1234", "Forward Deployed Engineer"),
    };

    [HttpPost("login")]
    public IActionResult Login(LoginRequest request)
    {
        var email = request.Email?.Trim().ToLowerInvariant() ?? "";
        if (!Users.TryGetValue(email, out var user) || user.Password != request.Password)
            return Unauthorized(new { message = "Invalid email or password." });

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(
            config["Jwt:Key"] ?? "dev-only-change-me-in-production-32chars!"));
        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"] ?? "clientops",
            audience: config["Jwt:Audience"] ?? "clientops",
            claims: new[]
            {
                new Claim(ClaimTypes.Email, email),
                new Claim(ClaimTypes.Role, user.Role),
            },
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return Ok(new
        {
            token = new JwtSecurityTokenHandler().WriteToken(token),
            email,
            role = user.Role,
        });
    }
}
