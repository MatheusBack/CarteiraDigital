using System.Net;

using Wallet.Integration.Tests.Infrastructure;

namespace Wallet.Integration.Tests;

/// <summary>
/// Requisições simultâneas na mesma conta. Sem a trava (SELECT ... FOR UPDATE), duas requisições leriam o
/// mesmo saldo e as duas sacariam: o saldo ficaria errado.
/// </summary>
public sealed class ConcurrencyTests(WalletApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Concurrent_withdrawals_never_spend_more_than_the_balance()
    {
        var account = await OpenAccountAsync(initialDeposit: 100m);

        var responses = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => PostAsync($"/accounts/{account.Id}/withdrawals", new { amount = 10m })));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(10);
        responses.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity).ShouldBe(10);
        (await BalanceAsync(account.Id)).ShouldBe(0m);
    }

    [Fact]
    public async Task Opposite_transfers_at_the_same_time_do_not_deadlock_and_conserve_money()
    {
        var maria = await OpenAccountAsync("Maria", initialDeposit: 1_000m);
        var joao = await OpenAccountAsync("João", initialDeposit: 1_000m);

        var requests = Enumerable.Range(0, 10).SelectMany(_ => new[]
        {
            TransferAsync(maria.Id, joao.Id, 10m),
            TransferAsync(joao.Id, maria.Id, 5m),
        });
        var responses = await Task.WhenAll(requests);

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Created);
        (await BalanceAsync(maria.Id)).ShouldBe(950m);
        (await BalanceAsync(joao.Id)).ShouldBe(1_050m);
    }

    [Fact]
    public async Task Fifty_simultaneous_transfers_are_accepted_only_as_far_as_the_balance_covers()
    {
        var from = await OpenAccountAsync("Origem", initialDeposit: 100m);
        var to = await OpenAccountAsync("Destino");

        // 50 transferências de R$ 10 ao mesmo tempo, com saldo para só 10.
        var responses = await Task.WhenAll(Enumerable.Range(0, 50)
            .Select(_ => TransferAsync(from.Id, to.Id, 10m)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(10);
        responses.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity).ShouldBe(40);
        (await BalanceAsync(from.Id)).ShouldBe(0m);
        (await BalanceAsync(to.Id)).ShouldBe(100m);
    }

    /// <summary>
    /// Carga mista: 200 transferências aleatórias entre 5 contas, todas ao mesmo tempo.
    /// Não dá para prever quais passam (depende da ordem de chegada), então o teste verifica a
    /// invariante que tem de valer em qualquer ordem: o dinheiro não surge nem some, e ninguém fica negativo.
    /// </summary>
    [Fact]
    public async Task Random_concurrent_transfers_conserve_money_and_never_go_negative()
    {
        const int accountCount = 5;
        var accounts = new List<AccountDto>();
        for (var i = 0; i < accountCount; i++)
        {
            accounts.Add(await OpenAccountAsync($"Cliente {i}", initialDeposit: 500m));
        }

        // Plano gerado de forma determinística (semente fixa); a ordem de execução continua concorrente.
        var plan = new Random(42);
        var transfers = Enumerable.Range(0, 200).Select(_ =>
        {
            var fromIndex = plan.Next(accountCount);
            var toIndex = (fromIndex + plan.Next(1, accountCount)) % accountCount;
            return (From: accounts[fromIndex].Id, To: accounts[toIndex].Id, Amount: (decimal)plan.Next(1, 300));
        }).ToList();

        var responses = await Task.WhenAll(transfers.Select(t => TransferAsync(t.From, t.To, t.Amount)));

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Created || r.StatusCode == HttpStatusCode.UnprocessableEntity);

        var balances = new List<decimal>();
        foreach (var account in accounts)
        {
            var balance = await BalanceAsync(account.Id);
            balance.ShouldBeGreaterThanOrEqualTo(0m);
            balances.Add(balance);
        }

        balances.Sum().ShouldBe(accountCount * 500m);
    }
}
