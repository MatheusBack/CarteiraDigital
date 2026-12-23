using System.Security.Cryptography;
using System.Text;

using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace Wallet.Api.Auth;

/// <summary>Nomes de políticas de autorização.</summary>
internal static class AuthPolicies
{
    public const string Admin = "admin";
}

/// <summary>Claims do token. "sub" é o id da conta (ou "admin"); "role" é "customer" ou "admin".</summary>
internal static class AuthClaims
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string CustomerRole = "customer";
    public const string AdminRole = "admin";
}

/// <summary>
/// Configuração do JWT. A chave de assinatura não tem valor padrão: em produção vem de variável de ambiente
/// (<c>Jwt__SigningKey</c>). Sem ela, a API nem sobe.
/// </summary>
internal sealed record JwtSettings(string Issuer, string Audience, string SigningKey, int LifetimeMinutes)
{
    public const string Section = "Jwt";
    public const int MinimumKeyLength = 32;

    public static JwtSettings From(IConfiguration configuration)
    {
        var section = configuration.GetSection(Section);
        var key = section["SigningKey"] ?? string.Empty;
        if (key.Length < MinimumKeyLength)
        {
            throw new InvalidOperationException(
                $"Configure 'Jwt:SigningKey' com pelo menos {MinimumKeyLength} caracteres.");
        }

        return new JwtSettings(
            section["Issuer"] ?? "wallet-api",
            section["Audience"] ?? "wallet-clients",
            key,
            int.TryParse(section["LifetimeMinutes"], out var minutes) ? minutes : 15);
    }

    public SymmetricSecurityKey CreateKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}

/// <summary>Chave que emite tokens de administrador (<c>POST /auth/admin/token</c>). Sem valor, o acesso admin fica desligado.</summary>
internal sealed record AdminSettings(string? ApiKey)
{
    public const string Section = "Admin";

    public static AdminSettings From(IConfiguration configuration) =>
        new(configuration.GetSection(Section)["ApiKey"]);
}

internal static class AdminKey
{
    public static bool Matches(string provided, string? expected)
    {
        if (string.IsNullOrEmpty(expected))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(provided),
            Encoding.UTF8.GetBytes(expected));
    }
}
