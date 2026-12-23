using System.Net;
using System.Net.Http.Json;

using Wallet.Integration.Tests.Infrastructure;

namespace Wallet.Integration.Tests;

/// <summary>
/// Autenticação (JWT) e autorização. Quem entra só movimenta a própria conta; as rotas de administração
/// exigem token de administrador; quem não participa de uma transferência não consegue vê-la.
/// </summary>
public sealed class AuthApiTests(WalletApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Login_with_the_right_password_returns_a_bearer_token()
    {
        var account = await OpenAccountAsync();

        var token = await LoginAsync(DocumentOf(account.Id));

        token.TokenType.ShouldBe("Bearer");
        token.AccessToken.ShouldNotBeNullOrWhiteSpace();
        token.ExpiresIn.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Wrong_password_returns_401_with_a_stable_code()
    {
        var account = await OpenAccountAsync();

        var response = await Client.PostAsJsonAsync(
            "/auth/login",
            new { document = DocumentOf(account.Id), password = "senha-errada-123" },
            TestContext.Current.CancellationToken);

        await ShouldBeProblemAsync(response, HttpStatusCode.Unauthorized, "invalid-credentials");
    }

    [Fact]
    public async Task Unknown_document_gets_the_same_error_so_accounts_cannot_be_enumerated()
    {
        var response = await Client.PostAsJsonAsync(
            "/auth/login",
            new { document = NewCpf(), password = TestPassword },
            TestContext.Current.CancellationToken);

        await ShouldBeProblemAsync(response, HttpStatusCode.Unauthorized, "invalid-credentials");
    }

    [Fact]
    public async Task Weak_password_is_rejected_when_opening_an_account()
    {
        var response = await Client.PostAsJsonAsync(
            "/accounts",
            new { holderName = "Maria", document = NewCpf(), password = "123" },
            TestContext.Current.CancellationToken);

        await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, "invalid-password");
    }

    [Fact]
    public async Task Request_without_token_is_rejected_and_changes_nothing()
    {
        var account = await OpenAccountAsync(initialDeposit: 100m);
        var request = new HttpRequestMessage(HttpMethod.Post, $"/accounts/{account.Id}/withdrawals")
        {
            Content = JsonContent.Create(new { amount = 10m }),
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        var response = await Client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await BalanceAsync(account.Id)).ShouldBe(100m);
    }

    [Fact]
    public async Task Customer_cannot_withdraw_from_another_account()
    {
        var maria = await OpenAccountAsync("Maria");
        var joao = await OpenAccountAsync("João", initialDeposit: 100m);

        var response = await PostAsync($"/accounts/{joao.Id}/withdrawals", new { amount = 10m }, actingAs: maria.Id);

        await ShouldBeProblemAsync(response, HttpStatusCode.Forbidden, "forbidden");
        (await BalanceAsync(joao.Id)).ShouldBe(100m);
    }

    [Fact]
    public async Task Customer_cannot_transfer_from_another_account()
    {
        var maria = await OpenAccountAsync("Maria");
        var joao = await OpenAccountAsync("João", initialDeposit: 100m);

        var response = await PostAsync(
            "/transfers",
            new { fromAccountId = joao.Id, toAccountId = maria.Id, amount = 10m },
            actingAs: maria.Id);

        await ShouldBeProblemAsync(response, HttpStatusCode.Forbidden, "forbidden");
        (await BalanceAsync(joao.Id)).ShouldBe(100m);
    }

    [Fact]
    public async Task Customer_cannot_read_another_accounts_statement()
    {
        var maria = await OpenAccountAsync("Maria");
        var joao = await OpenAccountAsync("João", initialDeposit: 100m);

        var response = await GetAsync($"/accounts/{joao.Id}/statement", actingAs: maria.Id);

        await ShouldBeProblemAsync(response, HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Only_the_parties_and_administrators_can_read_a_transfer()
    {
        var maria = await OpenAccountAsync("Maria", initialDeposit: 100m);
        var joao = await OpenAccountAsync("João");
        var stranger = await OpenAccountAsync("Estranho");
        var created = await (await TransferAsync(maria.Id, joao.Id, 10m)).Content
            .ReadFromJsonAsync<TransferDto>(TestContext.Current.CancellationToken);

        var asStranger = await GetAsync($"/transfers/{created!.Id}", actingAs: stranger.Id);
        await ShouldBeProblemAsync(asStranger, HttpStatusCode.NotFound, "transfer-not-found");

        var asReceiver = await GetJsonAsync<TransferDto>($"/transfers/{created.Id}", actingAs: joao.Id);
        asReceiver!.Id.ShouldBe(created.Id);

        var asAdmin = await GetJsonAsync<TransferDto>($"/transfers/{created.Id}", asAdmin: true);
        asAdmin!.Id.ShouldBe(created.Id);
    }

    [Fact]
    public async Task Customer_token_cannot_use_admin_routes()
    {
        var account = await OpenAccountAsync();

        var response = await PostAsync($"/admin/accounts/{account.Id}/block", null, actingAs: account.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Admin_route_without_token_is_rejected_with_401()
    {
        var response = await Client.PostAsync(
            $"/admin/accounts/{Guid.NewGuid()}/block", null, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Wrong_admin_key_is_rejected()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/auth/admin/token");
        request.Headers.Add("X-Admin-Key", "chave-errada");

        var response = await Client.SendAsync(request, TestContext.Current.CancellationToken);

        await ShouldBeProblemAsync(response, HttpStatusCode.Unauthorized, "invalid-admin-key");
    }
}
