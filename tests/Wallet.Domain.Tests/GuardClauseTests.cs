using Wallet.Domain.Accounts;
using Wallet.Domain.Common;
using Wallet.Domain.Tests.Builders;
using Wallet.Domain.Transfers;

using static Wallet.Domain.Tests.Builders.AccountBuilder;

namespace Wallet.Domain.Tests;

/// <summary>
/// Proteções contra uso incorreto do código: argumentos nulos e valores impossíveis lançam exceção, e a
/// mensagem explica o motivo. Estes testes nasceram dos mutantes que o Stryker.NET encontrou vivos.
/// </summary>
public class GuardClauseTests
{
    private readonly DateTimeOffset _now = TestClock.Start;

    // ---------- Mensagens das exceções ----------

    [Fact]
    public void Negative_cents_message_shows_the_value() =>
        Should.Throw<DomainException>(() => Money.FromCents(-5))
            .Message.ShouldBe("Valor negativo não é permitido: -5 centavos.");

    [Fact]
    public void Negative_reais_message_shows_the_value() =>
        Should.Throw<DomainException>(() => Money.FromReais(-0.01m))
            .Message.ShouldStartWith("Valor negativo não é permitido:");

    [Fact]
    public void Too_many_decimal_places_message_explains_the_rule() =>
        Should.Throw<DomainException>(() => Money.FromReais(0.001m))
            .Message.ShouldStartWith("O valor deve ter no máximo 2 casas decimais:");

    [Fact]
    public void Negative_subtraction_message_explains_the_rule() =>
        Should.Throw<DomainException>(() => Money.FromReais(1m) - Money.FromReais(2m))
            .Message.ShouldBe("O resultado da subtração seria negativo.");

    [Fact]
    public void Invalid_cpf_message() =>
        Should.Throw<DomainException>(() => Cpf.Parse("123")).Message.ShouldBe("CPF inválido.");

    [Fact]
    public void Missing_holder_name_message() =>
        Should.Throw<DomainException>(() => Account.Open(" ", Cpf.Parse("52998224725"), _now))
            .Message.ShouldBe("O nome do titular é obrigatório.");

    [Fact]
    public void Long_holder_name_message_shows_the_maximum() =>
        Should.Throw<DomainException>(() =>
                Account.Open(new string('a', Account.MaxHolderNameLength + 1), Cpf.Parse("52998224725"), _now))
            .Message.ShouldBe($"O nome do titular deve ter no máximo {Account.MaxHolderNameLength} caracteres.");

    [Fact]
    public void Transfer_record_messages_explain_each_rule()
    {
        var account = Guid.NewGuid();

        Should.Throw<DomainException>(() =>
                Transfer.Record(Guid.NewGuid(), account, account, Money.FromReais(1m), TransferStatus.Completed, _now))
            .Message.ShouldBe("Origem e destino de uma transferência devem ser diferentes.");
        Should.Throw<DomainException>(() =>
                Transfer.Record(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Money.Zero, TransferStatus.Completed, _now))
            .Message.ShouldBe("O valor de uma transferência deve ser maior que zero.");
        Should.Throw<DomainException>(() =>
                Transfer.Record(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Money.FromReais(1m), (TransferStatus)99, _now))
            .Message.ShouldBe("Situação de transferência inválida: 99.");
    }

    // ---------- Argumentos nulos ----------

    [Fact]
    public void Account_requires_a_document() =>
        Should.Throw<ArgumentNullException>(() => Account.Open("Maria", null!, _now));

    [Fact]
    public void Daily_limit_policy_requires_a_time_zone() =>
        Should.Throw<ArgumentNullException>(() => new DailyLimitPolicy(Money.FromReais(1m), null!));

    [Fact]
    public void Daily_limit_policy_requires_an_account()
    {
        Should.Throw<ArgumentNullException>(() => DailyLimitPolicy.Default.Allows(null!, Money.FromReais(1m), _now));
        Should.Throw<ArgumentNullException>(() => DailyLimitPolicy.Default.TransferredOutOn(null!, DateOnly.FromDateTime(_now.DateTime)));
    }

    [Fact]
    public void Transfer_service_requires_both_accounts_and_the_policy()
    {
        var account = AnAccount().WithBalance(10m).Build();
        var amount = Money.FromReais(1m);

        Should.Throw<ArgumentNullException>(() =>
            TransferService.Execute(null!, account, amount, Guid.NewGuid(), _now, DailyLimitPolicy.Default));
        Should.Throw<ArgumentNullException>(() =>
            TransferService.Execute(account, null!, amount, Guid.NewGuid(), _now, DailyLimitPolicy.Default));
        Should.Throw<ArgumentNullException>(() =>
            TransferService.Execute(account, AnAccount().Build(), amount, Guid.NewGuid(), _now, null!));
    }

    [Fact]
    public void Failed_result_requires_an_error() =>
        Should.Throw<ArgumentNullException>(() => Result.Fail(null!));

    // ---------- Detalhes que os mutantes mostraram sem teste ----------

    [Fact]
    public void Equal_amounts_are_not_less_than_each_other()
    {
        var amount = Money.FromReais(10m);
        var sameAmount = Money.FromCents(10_00);

        (amount < sameAmount).ShouldBeFalse();
        (Money.FromReais(9.99m) < amount).ShouldBeTrue();
    }

    [Fact]
    public void Result_describes_itself_for_logs_and_test_failures()
    {
        Result.Ok().ToString().ShouldBe("Ok");
        Result.Fail(Errors.InsufficientFunds).ToString().ShouldBe("Fail(insufficient-funds)");
    }

    [Fact]
    public void Default_policy_uses_the_brasilia_time_zone() =>
        DailyLimitPolicy.SaoPaulo.Id.ShouldBe("America/Sao_Paulo");

    [Fact]
    public void New_account_has_no_password_until_one_is_set()
    {
        var account = AnAccount().Build();

        account.PasswordHash.ShouldBeEmpty();

        account.SetPasswordHash("v1.100000.salt.hash");
        account.PasswordHash.ShouldBe("v1.100000.salt.hash");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Password_hash_cannot_be_blank(string hash) =>
        Should.Throw<ArgumentException>(() => AnAccount().Build().SetPasswordHash(hash));

    [Fact]
    public void Transfer_credit_is_refused_for_a_blocked_destination_or_zero_amount()
    {
        AnAccount().Blocked().Build()
            .CreditFromTransfer(Money.FromReais(1m), Guid.NewGuid(), _now).Error.ShouldBe(Errors.DestinationAccountBlocked);
        AnAccount().Build()
            .CreditFromTransfer(Money.Zero, Guid.NewGuid(), _now).Error.ShouldBe(Errors.InvalidAmount);
    }
}
