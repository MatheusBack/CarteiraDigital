using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;

namespace Wallet.Integration.Tests.Infrastructure;

public sealed record AccountDto(Guid Id, string HolderName, string Document, decimal Balance, string Status, DateTimeOffset OpenedAt);

public sealed record MovementDto(Guid AccountId, string Type, decimal Amount, decimal Balance, DateTimeOffset OccurredAt);

public sealed record TransferDto(Guid Id, Guid FromAccountId, Guid ToAccountId, decimal Amount, string Status, DateTimeOffset CreatedAt);

public sealed record StatementItemDto(string Type, decimal Amount, DateTimeOffset OccurredAt, Guid? TransferId);

public sealed record StatementDto(Guid AccountId, decimal Balance, IReadOnlyList<StatementItemDto> Items, string? NextCursor);

public sealed record ProblemDto(string Type, string Title, int Status, string Code, Guid? TransferId);

public sealed record TokenDto(string AccessToken, string TokenType, int ExpiresIn);

/// <summary>
/// Base dos testes de API: limpa o banco antes de cada teste e oferece atalhos legíveis.
/// Cada conta aberta por aqui ganha um token próprio (login de verdade), e cada requisição usa o token
/// do dono da conta. Para testar outro cenário, passe <c>actingAs</c> ou <c>asAdmin</c>.
/// </summary>
[Collection(ApiTestGroup.Name)]
public abstract class ApiTestBase(WalletApiFactory factory) : IAsyncLifetime
{
    /// <summary>Senha usada pelos testes ao abrir contas (cumpre a política: 8 a 128 caracteres).</summary>
    public const string TestPassword = "senha-forte-123";

    private static readonly Regex AccountIdInUrl = new(@"/accounts/([0-9a-fA-F-]{36})", RegexOptions.Compiled);
    private static int _cpfSeed = 100_000_000;

    private readonly Dictionary<Guid, string> _tokens = [];
    private readonly Dictionary<Guid, string> _documents = [];
    private string? _adminToken;

    protected WalletApiFactory Factory { get; } = factory;

    protected HttpClient Client { get; } = factory.CreateClient();

    public async ValueTask InitializeAsync() => await Factory.ResetAsync();

    public ValueTask DisposeAsync()
    {
        Client.Dispose();
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    /// <summary>Gera um CPF válido diferente a cada chamada.</summary>
    protected static string NewCpf()
    {
        var digits = Interlocked.Increment(ref _cpfSeed).ToString("D9", System.Globalization.CultureInfo.InvariantCulture)
            .Select(c => c - '0')
            .ToList();

        for (var length = 9; length <= 10; length++)
        {
            var sum = 0;
            for (var i = 0; i < length; i++)
            {
                sum += digits[i] * (length + 1 - i);
            }

            var remainder = sum % 11;
            digits.Add(remainder < 2 ? 0 : 11 - remainder);
        }

        return string.Concat(digits);
    }

    /// <summary>CPF usado para abrir a conta (para fazer login de novo nos testes).</summary>
    protected string DocumentOf(Guid accountId) => _documents[accountId];

    protected async Task<AccountDto> OpenAccountAsync(string holderName = "Maria da Silva", decimal initialDeposit = 0)
    {
        var cpf = NewCpf();
        var response = await Client.PostAsJsonAsync(
            "/accounts",
            new { holderName, document = cpf, password = TestPassword },
            TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var account = (await response.Content.ReadFromJsonAsync<AccountDto>(TestContext.Current.CancellationToken))!;

        _documents[account.Id] = cpf;
        _tokens[account.Id] = (await LoginAsync(cpf)).AccessToken;

        if (initialDeposit > 0)
        {
            await DepositAsync(account.Id, initialDeposit);
        }

        return account;
    }

    protected async Task<TokenDto> LoginAsync(string document, string password = TestPassword)
    {
        var response = await Client.PostAsJsonAsync(
            "/auth/login",
            new { document, password },
            TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<TokenDto>(TestContext.Current.CancellationToken))!;
    }

    protected Task<HttpResponseMessage> PostAsync(string url, object? body, string? idempotencyKey = null, Guid? actingAs = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey ?? Guid.NewGuid().ToString());
        return SendAsync(request, actingAs);
    }

    protected Task<HttpResponseMessage> GetAsync(string url, Guid? actingAs = null, bool asAdmin = false) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Get, url), actingAs, asAdmin);

    protected async Task<T?> GetJsonAsync<T>(string url, Guid? actingAs = null, bool asAdmin = false)
    {
        var response = await GetAsync(url, actingAs, asAdmin);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<T>(TestContext.Current.CancellationToken);
    }

    /// <summary>Envia a requisição com o token adequado (ver <see cref="TokenForAsync"/>).</summary>
    protected async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, Guid? actingAs = null, bool asAdmin = false)
    {
        var token = await TokenForAsync(request.RequestUri!.OriginalString, actingAs, asAdmin);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await Client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Deposita em partes de até R$ 50.000 (limite por operação).</summary>
    protected async Task DepositAsync(Guid accountId, decimal amount)
    {
        while (amount > 0)
        {
            var part = Math.Min(amount, 50_000m);
            var response = await PostAsync($"/accounts/{accountId}/deposits", new { amount = part });
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            amount -= part;
        }
    }

    protected Task<HttpResponseMessage> TransferAsync(Guid from, Guid to, decimal amount, string? idempotencyKey = null) =>
        PostAsync("/transfers", new { fromAccountId = from, toAccountId = to, amount }, idempotencyKey, actingAs: from);

    protected async Task<decimal> BalanceAsync(Guid accountId) =>
        (await GetJsonAsync<AccountDto>($"/accounts/{accountId}", actingAs: accountId))!.Balance;

    protected async Task<StatementDto> StatementAsync(Guid accountId, string query = "") =>
        (await GetJsonAsync<StatementDto>($"/accounts/{accountId}/statement{query}", actingAs: accountId))!;

    /// <summary>Confere status, content-type <c>application/problem+json</c> e o código estável do erro.</summary>
    protected static async Task<ProblemDto> ShouldBeProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        ArgumentNullException.ThrowIfNull(response);

        response.StatusCode.ShouldBe(status);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");

        var problem = (await response.Content.ReadFromJsonAsync<ProblemDto>(TestContext.Current.CancellationToken))!;
        problem.Code.ShouldBe(code);
        problem.Status.ShouldBe((int)status);
        problem.Type.ShouldEndWith("#" + code);
        return problem;
    }

    /// <summary>
    /// Escolhe o token: primeiro o de <c>actingAs</c>; depois o de administrador (rotas <c>/admin</c> ou <c>asAdmin</c>);
    /// por último, o do dono da conta citada na URL. Sem nada disso, a requisição vai anônima.
    /// </summary>
    private async Task<string?> TokenForAsync(string url, Guid? actingAs, bool asAdmin)
    {
        if (actingAs is { } actor)
        {
            return _tokens.GetValueOrDefault(actor);
        }

        if (asAdmin || url.StartsWith("/admin/", StringComparison.Ordinal))
        {
            return await AdminTokenAsync();
        }

        var match = AccountIdInUrl.Match(url);
        return match.Success && Guid.TryParse(match.Groups[1].Value, out var accountId)
            ? _tokens.GetValueOrDefault(accountId)
            : null;
    }

    private async Task<string> AdminTokenAsync()
    {
        if (_adminToken is not null)
        {
            return _adminToken;
        }

        var request = new HttpRequestMessage(HttpMethod.Post, "/auth/admin/token");
        request.Headers.Add("X-Admin-Key", WalletApiFactory.AdminApiKey);
        var response = await Client.SendAsync(request, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        _adminToken = (await response.Content.ReadFromJsonAsync<TokenDto>(TestContext.Current.CancellationToken))!.AccessToken;
        return _adminToken;
    }
}
