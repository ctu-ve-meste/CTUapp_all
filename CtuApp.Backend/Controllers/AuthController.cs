using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(IConfiguration config) : ControllerBase
{
    [HttpPost("register")]
    [EnableRateLimiting("strict")]
    public IActionResult RegisterDevice([FromBody] DeviceRegistrationDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.DeviceId) || dto.DeviceId.Length > 50)
            return BadRequest("Neplatné DeviceId.");

        var adminDeviceId = config["Admin:DeviceId"];
        if (!string.IsNullOrEmpty(adminDeviceId) && dto.DeviceId == adminDeviceId)
        {
            return Forbid(); // Odmítne přístup s kódem 403
        }

        var jwtKey = config["Jwt:Key"] ?? throw new InvalidOperationException("Chybí JWT klíč.");
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var claims = new[] { new Claim("DeviceId", dto.DeviceId) };

        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddYears(5),
            signingCredentials: credentials);

        return Ok(new { Token = new JwtSecurityTokenHandler().WriteToken(token) });
    }
}

public class DeviceRegistrationDto
{
    public string DeviceId { get; set; } = string.Empty;
}