using Wallet.Application.Abstractions;
using Wallet.Application.Common;
using Wallet.Domain.Accounts;

namespace Wallet.Application.Accounts;

public sealed record LoginCommand(string? Document, string? Password);

public sealed class LoginHandler(IAccountRepository accounts, IPasswordHasher passwordHasher)
{
    public async Task<Result<AccountView>> HandleAsync(LoginCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var password = command.Password;
        if (!Cpf.TryParse(command.Document, out var document) || string.IsNullOrEmpty(password))
        {
            return AppErrors.InvalidCredentials;
        }

        var account = await accounts.FindByDocumentAsync(document, cancellationToken);

        // Mesma mensagem para CPF inexistente e senha errada: não revela quais CPFs têm conta.
        if (account is null || !passwordHasher.Verify(password, account.PasswordHash))
        {
            return AppErrors.InvalidCredentials;
        }

        return AccountView.From(account);
    }
}
