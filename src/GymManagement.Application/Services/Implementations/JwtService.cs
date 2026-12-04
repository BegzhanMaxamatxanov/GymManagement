using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using GymManagementApi.Models;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace GymManagementApi.Services.Implementations;

public class JwtService : IJwtService
{
    private readonly IConfiguration _configuration;
    private readonly IClubClock _clock;

    public JwtService(IConfiguration configuration, IClubClock clock)
    {
        _configuration = configuration;
        _clock = clock;
    }

    public TimeSpan Lifetime => TimeSpan.FromMinutes(
        int.TryParse(_configuration["Jwt:ExpiresInMinutes"], out var minutes) && minutes > 0 ? minutes : 120);

    public string GenerateToken(User user)
    {
        var key = _configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key) || key.Length < 32)
        {
            throw new InvalidOperationException("Jwt:Key configuration is missing or must be at least 32 characters.");
        }

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"] ?? "GymManagementApi",
            audience: _configuration["Jwt:Audience"] ?? "GymManagementApi",
            claims: new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Name),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role.ToString()),
                new Claim(AppClaims.SecurityStamp, user.SecurityStamp)
            },
            expires: _clock.UtcNow.Add(Lifetime),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
