using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using After5.Domain;
using Microsoft.IdentityModel.Tokens;

namespace After5.Api;

internal static class AuthTokens
{
    internal static IResult Issue(User user, IConfiguration config)
    {
        var token = new JwtSecurityToken(config["Jwt:Issuer"], config["Jwt:Audience"],
            [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Role, user.Role.ToString()),
             new Claim("auth_version", user.AuthVersion.ToString()), new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())],
            expires: DateTime.UtcNow.AddMinutes(15), signingCredentials: new(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!)), SecurityAlgorithms.HmacSha256));
        return Results.Ok(new { user = new { user.Id, user.Name, phone = user.Phone ?? "", user.Email, role = user.Role.ToString() },
            accessToken = new JwtSecurityTokenHandler().WriteToken(token), expiresIn = 900 });
    }
}
