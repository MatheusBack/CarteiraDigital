using Wallet.Application.Abstractions;
using Wallet.Application.Common;
using Wallet.Domain.Accounts;

namespace Wallet.Application.Accounts;

public sealed record OpenAccountCommand(string? HolderName, string? Document, string? Password);

public sealed class OpenAccountHandler(
    IAccountRepository accounts,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    TimeProvider clock)
{
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;

    public async Task<Result<AccountView>> HandleAsync(OpenAccountCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!Cpf.TryParse(command.Document, out var document))
        {
            return AppErrors.InvalidDocument;
        }

        var name = command.HolderName?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > Account.MaxHolderNameLength)
        {
            return AppErrors.InvalidHolderName;
        }

        var password = command.Password;
        if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength || password.Length > MaxPasswordLength)
        {
            return AppErrors.InvalidPassword;
        }

        // O hash é caro de propósito: calculado fora da transação, para não segurar conexões.
        var passwordHash = passwordHasher.Hash(password);

        return await unitOfWork.ExecuteInTransactionAsync<Result<AccountView>>(
            async ct =>
            {
                if (await accounts.DocumentExistsAsync(document, ct))
                {
                    return AppErrors.DocumentAlreadyRegistered;
                }

                var account = Account.Open(name, document, clock.GetUtcNow());
                account.SetPasswordHash(passwordHash);
                accounts.Add(account);
                return AccountView.From(account);
            },
            cancellationToken);
    }
}
