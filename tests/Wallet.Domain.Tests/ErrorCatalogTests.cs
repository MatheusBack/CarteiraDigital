using Wallet.Domain.Common;

namespace Wallet.Domain.Tests;

/// <summary>
/// O código e o texto de cada erro de negócio são contrato: o código vai no campo <c>code</c> e o texto no
/// <c>title</c> das respostas <c>application/problem+json</c>. Mudar qualquer um dos dois precisa ser consciente.
/// </summary>
public class ErrorCatalogTests
{
    [Fact]
    public void Domain_errors_keep_their_codes_and_messages()
    {
        Error[] catalog =
        [
            Errors.InvalidAmount,
            Errors.InsufficientFunds,
            Errors.AccountBlocked,
            Errors.DestinationAccountBlocked,
            Errors.SameAccount,
            Errors.DailyLimitExceeded,
            Errors.DepositLimitExceeded,
        ];

        catalog.ShouldBe(
        [
            new Error("invalid-amount", "O valor da operação deve ser maior que zero."),
            new Error("insufficient-funds", "Saldo insuficiente."),
            new Error("account-blocked", "A conta está bloqueada."),
            new Error("destination-account-blocked", "A conta de destino está bloqueada."),
            new Error("same-account", "Não é possível transferir para a própria conta."),
            new Error("daily-limit-exceeded", "Limite diário de transferências excedido."),
            new Error("deposit-limit-exceeded", "O valor excede o limite por depósito."),
        ]);
    }
}
