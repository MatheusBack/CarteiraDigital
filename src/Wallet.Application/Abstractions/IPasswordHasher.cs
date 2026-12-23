namespace Wallet.Application.Abstractions;

/// <summary>Guarda e confere senhas. A implementação (PBKDF2) fica na infraestrutura.</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string passwordHash);
}
