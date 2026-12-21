using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

var role = args.Length > 0 ? args[0] : "User";

if (role is not ("User" or "Administrator"))
{
    throw new ArgumentException("Role must be User or Administrator.");
}

var issuer = GetRequiredEnvironmentVariable("Jwt__Issuer");
var audience = GetRequiredEnvironmentVariable("Jwt__Audience");
var encodedKey = GetRequiredEnvironmentVariable("Jwt__Key");

var keyBytes = Convert.FromBase64String(encodedKey);

var signingKey = new SymmetricSecurityKey(keyBytes);
var signingCredentials = new SigningCredentials(
    signingKey,
    SecurityAlgorithms.HmacSha256);

var username = role == "Administrator" ? "demo-admin" : "demo-user";

var claims = new[]
{
    new Claim(JwtRegisteredClaimNames.Sub, username),
    new Claim(ClaimTypes.Name, username),
    new Claim(ClaimTypes.Role, role),
    new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
};

var now = DateTime.UtcNow;

var token = new JwtSecurityToken(
    issuer: issuer,
    audience: audience,
    claims: claims,
    notBefore: now,
    expires: now.AddHours(1),
    signingCredentials: signingCredentials);

var tokenText = new JwtSecurityTokenHandler().WriteToken(token);

Console.WriteLine($"Generated token for role: {role}");
Console.WriteLine(tokenText);

static string GetRequiredEnvironmentVariable(string name)
{
    return Environment.GetEnvironmentVariable(name)
        ?? throw new InvalidOperationException(
            $"Environment variable {name} is missing. Set it in this PowerShell session first.");
}