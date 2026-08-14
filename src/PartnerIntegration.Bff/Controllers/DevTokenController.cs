using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace PartnerIntegration.Bff.Controllers;

/// <summary>
/// DEV-ONLY convenience endpoint that mints a valid JWT so the secured API can be
/// exercised from Swagger / requests.http without standing up a full identity provider.
///
/// It is only mapped when the app runs in the Development environment (guarded in
/// <c>Program.cs</c>). In production, tokens would be issued by your IdP / gateway.
/// </summary>
[ApiController]
[Route("api/v1/dev")]
public sealed class DevTokenController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;

    public DevTokenController(IConfiguration configuration, IHostEnvironment environment)
    {
        _configuration = configuration;
        _environment = environment;
    }

    [HttpPost("token")]
    public IActionResult IssueToken()
    {
        // Never expose a token mint outside of Development.
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        var jwt = _configuration.GetSection("Jwt");
        var signingKey = jwt["SigningKey"] ?? "dev-only-super-secret-signing-key-change-me-please-32b";

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: jwt["Issuer"] ?? "partner-integration-bff",
            audience: jwt["Audience"] ?? "partner-integration-clients",
            claims: new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, "dev-partner-client"),
                new Claim("scope", "partner.transactions.write")
            },
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credentials);

        return Ok(new { access_token = new JwtSecurityTokenHandler().WriteToken(token) });
    }
}
