using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Respawn;
using Respawn.Graph;

using Wallet.Application.Abstractions;
using Wallet.Infrastructure;

using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Wallet.Integration.Tests.Infrastructure;

/// <summary>
/// Sobe a API de verdade em memória, com Postgres real e o antifraude simulado pelo WireMock.
/// É compartilhada por todos os testes (o banco é limpo entre eles com Respawn).
/// </summary>
public sealed class WalletApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly TestDatabase _database = TestDatabase.Create();
    private Respawner? _respawner;

    /// <summary>Serviço antifraude falso. Por padrão aprova tudo.</summary>
    public WireMockServer FraudApi { get; } = WireMockServer.Start();

    /// <summary>Chave de administrador usada só nos testes.</summary>
    public const string AdminApiKey = "chave-admin-de-teste";

    private const string TestSigningKey = "chave-jwt-de-teste-com-mais-de-32-caracteres";

    public string ConnectionString => _database.ConnectionString;

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync();
        await Services.MigrateWalletDatabaseAsync();

        await using var connection = await OpenConnectionAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
            TablesToIgnore = [new Table("__EFMigrationsHistory")],
        });

        ApproveAllTransfers();
        await WarmUpFraudClientAsync();
    }

    /// <summary>Apaga os dados e volta o antifraude ao padrão. Chamado antes de cada teste.</summary>
    public async Task ResetAsync()
    {
        await using var connection = await OpenConnectionAsync();
        await _respawner!.ResetAsync(connection);

        FraudApi.Reset();
        ApproveAllTransfers();
    }

    public async Task<NpgsqlConnection> OpenConnectionAsync()
    {
        var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        FraudApi.Stop();
        FraudApi.Dispose();
        await _database.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Postgres", ConnectionString + ";Maximum Pool Size=40");
        builder.UseSetting("FraudApi:BaseUrl", FraudApi.Url);
        builder.UseSetting("Database:MigrateOnStartup", "false");
        builder.UseSetting("Jwt:SigningKey", TestSigningKey);
        builder.UseSetting("Admin:ApiKey", AdminApiKey);
    }

    /// <summary>
    /// Aquece o cliente do antifraude (JIT, conexão HTTP, pipeline do Polly). Sem isto, a primeira chamada do
    /// processo pode passar do timeout de 1 s por tentativa e gerar um retry que o teste não esperava.
    /// O registro desta chamada some no <see cref="ResetAsync"/> que roda antes de cada teste.
    /// </summary>
    private async Task WarmUpFraudClientAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IFraudCheck>().CheckAsync(
            new FraudCheckRequest(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), AmountCents: 1),
            CancellationToken.None);
    }

    private void ApproveAllTransfers() =>
        FraudApi
            .Given(Request.Create().WithPath("/check").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new { decision = "approved" }));
}

[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<WalletApiFactory>
{
    public const string Name = "api";
}
