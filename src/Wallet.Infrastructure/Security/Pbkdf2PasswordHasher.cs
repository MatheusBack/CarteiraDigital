using System.Globalization;
using System.Security.Cryptography;

using Wallet.Application.Abstractions;

namespace Wallet.Infrastructure.Security;

/// <summary>
/// Hash de senha com PBKDF2-SHA256 e salt aleatório de 16 bytes. Formato gravado: <c>v1.{iterações}.{salt}.{hash}</c>.
/// As iterações ficam no próprio hash, então dá para aumentá-las no futuro sem invalidar senhas antigas.
/// </summary>
internal sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const string Version = "v1";
    private const int Iterations = 100_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);

        return string.Join(
            ".",
            Version,
            Iterations.ToString(CultureInfo.InvariantCulture),
            Convert.ToBase64String(salt),
            Convert.ToBase64String(hash));
    }

    public bool Verify(string password, string passwordHash)
    {
        // Conta sem senha definida (ex.: migrada) tem hash vazio: nunca confere.
        var parts = passwordHash.Split('.');
        if (parts.Length != 4
            || parts[0] != Version
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var iterations)
            || iterations < 1)
        {
            return false;
        }

        if (!TryFromBase64(parts[2], out var salt) || !TryFromBase64(parts[3], out var expected))
        {
            return false;
        }

        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);

        // Comparação em tempo constante: não vaza, pelo tempo, quantos bytes batem.
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private static bool TryFromBase64(string value, out byte[] bytes)
    {
        try
        {
            bytes = Convert.FromBase64String(value);
            return true;
        }
        catch (FormatException)
        {
            bytes = [];
            return false;
        }
    }
}
