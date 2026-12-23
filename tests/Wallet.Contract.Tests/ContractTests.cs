using System.Text.Json;
using System.Text.RegularExpressions;

using Wallet.Application.Abstractions;

namespace Wallet.Contract.Tests;

/// <summary>
/// Contrato consumidor ↔ provedor com o antifraude (PROJETO.md, seção 8.7), sem depender de Pact.
/// O contrato fica em <c>tests/contracts/wallet-fraudapi.contract.json</c>. Os testes garantem que:
/// (1) o corpo que a carteira envia bate com o contrato; (2) os mapeamentos do WireMock, que simulam o
/// antifraude, só usam campos do contrato e só devolvem decisões do contrato.
/// </summary>
public sealed class ContractTests
{
    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web);
    private static readonly Regex JsonPathField = new(@"@\.(\w+)", RegexOptions.Compiled);

    private static readonly string RepoRoot = FindRepoRoot();

    [Fact]
    public void The_request_sent_to_the_fraud_service_matches_the_contract()
    {
        var contract = Contract();
        var expectedFields = contract.GetProperty("interaction").GetProperty("request").GetProperty("body");

        var sent = new FraudCheckRequest(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 123_456);
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(sent, WireOptions));

        var actualFields = document.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();
        var contractFields = expectedFields.EnumerateObject().Select(p => p.Name).ToHashSet();

        actualFields.ShouldBe(contractFields, "os campos enviados ao antifraude mudaram sem atualizar o contrato");

        foreach (var field in expectedFields.EnumerateObject())
        {
            AssertKind(document.RootElement.GetProperty(field.Name), field.Value.GetString()!, field.Name);
        }
    }

    [Fact]
    public void Every_wiremock_mapping_only_reads_fields_the_contract_defines()
    {
        var contractFields = Contract().GetProperty("interaction").GetProperty("request").GetProperty("body")
            .EnumerateObject().Select(p => p.Name).ToHashSet();

        var offending = new List<string>();
        foreach (var (name, mapping) in WireMockMappings())
        {
            if (!mapping.TryGetProperty("request", out var request)
                || !request.TryGetProperty("bodyPatterns", out var patterns))
            {
                continue;
            }

            foreach (var pattern in patterns.EnumerateArray())
            {
                if (!pattern.TryGetProperty("matchesJsonPath", out var path) || path.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                foreach (Match match in JsonPathField.Matches(path.GetString()!))
                {
                    if (!contractFields.Contains(match.Groups[1].Value))
                    {
                        offending.Add($"{name}: campo '{match.Groups[1].Value}' não existe no contrato");
                    }
                }
            }
        }

        offending.ShouldBeEmpty();
    }

    [Fact]
    public void Every_wiremock_response_uses_a_decision_from_the_contract()
    {
        var allowed = Contract().GetProperty("interaction").GetProperty("response").GetProperty("body")
            .GetProperty("decision").EnumerateArray().Select(d => d.GetString()!).ToHashSet();

        var offending = new List<string>();
        foreach (var (name, mapping) in WireMockMappings())
        {
            if (!mapping.TryGetProperty("response", out var response)
                || !response.TryGetProperty("jsonBody", out var body)
                || !body.TryGetProperty("decision", out var decision))
            {
                continue;
            }

            if (!allowed.Contains(decision.GetString()!))
            {
                offending.Add($"{name}: decisão '{decision.GetString()}' não está no contrato");
            }
        }

        offending.ShouldBeEmpty();
    }

    private static void AssertKind(JsonElement value, string kind, string field) => (kind switch
    {
        "uuid" => value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out _),
        "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
        _ => false,
    }).ShouldBeTrue($"campo '{field}' deveria ser {kind}");

    private static JsonElement Contract()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot, "tests", "contracts", "wallet-fraudapi.contract.json"));
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    private static IEnumerable<(string Name, JsonElement Mapping)> WireMockMappings()
    {
        var directory = Path.Combine(RepoRoot, "tests", "wiremock", "mappings");
        foreach (var file in Directory.EnumerateFiles(directory, "*.json"))
        {
            using var document = JsonDocument.Parse(File.ReadAllText(file));
            foreach (var mapping in document.RootElement.GetProperty("mappings").EnumerateArray())
            {
                yield return (Path.GetFileName(file), mapping.Clone());
            }
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CarteiraDigital.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Raiz do repositório (CarteiraDigital.slnx) não encontrada.");
    }
}
