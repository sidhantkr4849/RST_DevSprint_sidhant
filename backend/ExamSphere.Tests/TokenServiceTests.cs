using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.Extensions.Configuration;

namespace ExamSphere.Tests;

public sealed class TokenServiceTests
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Jwt:SigningKey"] = "test-only-signing-key-with-more-than-32-bytes",
        ["Jwt:Issuer"] = "ExamSphere.Tests",
        ["Jwt:Audience"] = "ExamSphere.Tests.Client",
        ["Jwt:LifetimeMinutes"] = "15"
    }).Build();

    [Fact]
    public void Create_issues_short_lived_signed_token_with_identity_and_roles()
    {
        var service = new TokenService(Configuration);
        var user = new ApplicationUser { Id = "user-1", Email = "student@example.test", DisplayName = "Test Student" };

        var (serialized, expires) = service.Create(user, ["STUDENT"]);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(serialized);

        Assert.Equal("ExamSphere.Tests", token.Issuer);
        Assert.Contains(token.Audiences, x => x == "ExamSphere.Tests.Client");
        Assert.Equal("user-1", token.Subject);
        Assert.Contains(token.Claims, c => c.Type == ClaimTypes.Role && c.Value == "STUDENT");
        Assert.InRange(expires, DateTimeOffset.UtcNow.AddMinutes(14), DateTimeOffset.UtcNow.AddMinutes(16));
        Assert.True(token.ValidTo > DateTime.UtcNow);
    }

    [Fact]
    public void Create_clamps_configured_lifetime_to_two_hours()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = "test-only-signing-key-with-more-than-32-bytes",
            ["Jwt:Issuer"] = "ExamSphere.Tests",
            ["Jwt:Audience"] = "ExamSphere.Tests.Client",
            ["Jwt:LifetimeMinutes"] = "1000"
        }).Build();

        var (_, expires) = new TokenService(config).Create(new ApplicationUser { Id = "u", Email = "a@b.test" }, []);
        Assert.InRange(expires, DateTimeOffset.UtcNow.AddMinutes(119), DateTimeOffset.UtcNow.AddMinutes(121));
    }
}
