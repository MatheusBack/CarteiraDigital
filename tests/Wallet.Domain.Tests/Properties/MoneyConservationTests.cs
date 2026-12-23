using Wallet.Domain.Accounts;
using Wallet.Domain.Tests.Builders;
using Wallet.Domain.Transfers;

using static Wallet.Domain.Tests.Builders.AccountBuilder;

namespace Wallet.Domain.Tests.Properties;

/// <summary>
/// Invariante central do projeto: "dinheiro não surge nem some".
/// Gera sequências aleatórias de depósitos, saques, transferências e bloqueios e verifica
/// as invariantes depois de cada passo.
///
/// A semente de cada sequência é fixa, então uma falha sempre se reproduz. A mensagem de erro
/// mostra a semente e o passo. Isto é uma versão enxuta de propriedade; a versão com FsCheck
/// (com shrinking) está planejada em PROJETO.md, seção 8.3.
/// </summary>
public class MoneyConservationTests
{
    private const int SequenceCount = 300;
    private const int OperationsPerSequence = 200;
    private const int AccountCount = 5;

    [Fact]
    public void Money_is_conserved_across_random_operation_sequences()
    {
        for (var seed = 0; seed < SequenceCount; seed++)
        {
            var bank = new RandomBank(seed, AccountCount);

            for (var step = 0; step < OperationsPerSequence; step++)
            {
                bank.Step(step);
                bank.AssertInvariants(step);
            }
        }
    }

    private sealed class RandomBank
    {
        private readonly int _seed;
        private readonly Random _random;
        private readonly List<Account> _accounts = [];
        private DateTimeOffset _now = TestClock.Start;
        private long _deposited;
        private long _withdrawn;

        public RandomBank(int seed, int accountCount)
        {
            _seed = seed;
            _random = new Random(seed);

            for (var i = 0; i < accountCount; i++)
            {
                // Saldo inicial entre R$ 0 e R$ 2.999, lançado como depósitos reais.
                var initialCents = _random.Next(0, 3_000) * 100L;
                _accounts.Add(AnAccount().WithBalance(initialCents / 100m).Build());
                _deposited += initialCents;
            }
        }

        public void Step(int step)
        {
            // Avança o relógio para atravessar a virada do limite diário com frequência.
            _now = _now.AddMinutes(_random.Next(0, 30 * 60));

            var roll = _random.Next(100);
            if (roll < 25)
            {
                Deposit(step);
            }
            else if (roll < 40)
            {
                Withdraw(step);
            }
            else if (roll < 95)
            {
                Transfer(step);
            }
            else
            {
                ToggleBlock();
            }
        }

        public void AssertInvariants(int step)
        {
            var totalBalances = _accounts.Sum(a => a.Balance.Cents);
            totalBalances.ShouldBe(_deposited - _withdrawn, Describe(step, "conservação: soma dos saldos = depósitos − saques"));

            foreach (var account in _accounts)
            {
                account.Balance.Cents.ShouldBeGreaterThanOrEqualTo(0, Describe(step, "sem saldo negativo"));
                account.RecomputeBalanceFromLedger().Cents.ShouldBe(
                    account.Balance.Cents,
                    Describe(step, "ledger reconcilia com o saldo"));
            }

            // Toda transferência gera um débito e um crédito de mesmo valor.
            var debited = _accounts.SelectMany(a => a.Entries)
                .Where(e => e.Type == EntryType.TransferOut).Sum(e => e.Amount.Cents);
            var credited = _accounts.SelectMany(a => a.Entries)
                .Where(e => e.Type == EntryType.TransferIn).Sum(e => e.Amount.Cents);
            debited.ShouldBe(credited, Describe(step, "partidas dobradas: débitos = créditos entre contas"));
        }

        private void Deposit(int step)
        {
            var account = PickAccount();
            var cents = _random.NextInt64(1, 60_000_00); // acima de R$ 50.000 falha de propósito
            var before = Snapshot();

            var result = account.Deposit(Money.FromCents(cents), _now);

            if (result.IsSuccess)
            {
                _deposited += cents;
            }
            else
            {
                Snapshot().ShouldBe(before, Describe(step, "depósito recusado não altera nada"));
            }
        }

        private void Withdraw(int step)
        {
            var account = PickAccount();
            var cents = _random.NextInt64(1, 30_000_00);
            var before = Snapshot();

            var result = account.Withdraw(Money.FromCents(cents), _now);

            if (result.IsSuccess)
            {
                _withdrawn += cents;
            }
            else
            {
                Snapshot().ShouldBe(before, Describe(step, "saque recusado não altera nada"));
            }
        }

        private void Transfer(int step)
        {
            var from = PickAccount();
            var to = PickAccount();
            if (ReferenceEquals(from, to))
            {
                return;
            }

            var cents = _random.NextInt64(1, 8_000_00); // acima do limite diário de R$ 5.000 falha de propósito
            var before = Snapshot();

            var result = TransferService.Execute(
                from, to, Money.FromCents(cents), Guid.CreateVersion7(_now), _now, DailyLimitPolicy.Default);

            // Transferência é "tudo ou nada": se falhar, nenhuma conta muda.
            if (result.IsFailure)
            {
                Snapshot().ShouldBe(before, Describe(step, "transferência recusada é tudo ou nada"));
            }
        }

        private void ToggleBlock()
        {
            var account = PickAccount();
            if (account.IsBlocked)
            {
                account.Unblock();
            }
            else
            {
                account.Block();
            }
        }

        private Account PickAccount() => _accounts[_random.Next(_accounts.Count)];

        private (long Balance, int Entries)[] Snapshot() =>
            _accounts.Select(a => (a.Balance.Cents, a.Entries.Count)).ToArray();

        private string Describe(int step, string rule) => $"[semente {_seed}, passo {step}] {rule}";
    }
}
