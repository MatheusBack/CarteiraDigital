using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

using Microsoft.IdentityModel.Tokens;

namespace Wallet.Api.Auth;

internal sealed record TokenDto(string AccessToken, string TokenType, int ExpiresIn);

internal sealed class TokenService(JwtSettings settings, TimeProvider clock)
{
    public TokenDto ForAccount(Guid accountId) => Issue(accountId.ToString(), AuthClaims.CustomerRole);

    public TokenDto ForAdmin() => Issue("admin", AuthClaims.AdminRole);

    private TokenDto Issue(string subject, string role)
    {
        var now = clock.GetUtcNow();

        var token = new JwtSecurityToken(
            issuer: settings.Issuer,
            audience: settings.Audience,
            claims: [new Claim(AuthClaims.Subject, subject), new Claim(AuthClaims.Role, role)],
            notBefore: now.UtcDateTime,
            expires: now.AddMinutes(settings.LifetimeMinutes).UtcDateTime,
            signingCredentials: new SigningCredentials(settings.CreateKey(), SecurityAlgorithms.HmacSha256));

        return new TokenDto(
            new JwtSecurityTokenHandler().WriteToken(token),
            "Bearer",
            settings.LifetimeMinutes * 60);
    }
}
