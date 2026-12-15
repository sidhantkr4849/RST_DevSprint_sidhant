using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ExamSphere.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace ExamSphere.Api.Services;

public interface ITokenService
{
    (string Token, DateTimeOffset ExpiresAtUtc) Create(ApplicationUser user, IEnumerable<string> roles);
}

public sealed class TokenService(IConfiguration configuration) : ITokenService
{
    public (string Token, DateTimeOffset ExpiresAtUtc) Create(ApplicationUser user, IEnumerable<string> roles)
    {
        var expires = DateTimeOffset.UtcNow.AddMinutes(int.TryParse(configuration["Jwt:LifetimeMinutes"], out var m) ? Math.Clamp(m, 5, 120) : 30);
        var claims = new List<Claim> { new(JwtRegisteredClaimNames.Sub, user.Id), new(JwtRegisteredClaimNames.Email, user.Email!), new(ClaimTypes.Name, user.DisplayName), new("security_stamp", user.SecurityStamp ?? string.Empty) };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"]!));
        var token = new JwtSecurityToken(configuration["Jwt:Issuer"], configuration["Jwt:Audience"], claims,
            expires: expires.UtcDateTime, signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
