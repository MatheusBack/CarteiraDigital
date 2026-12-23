using System.Reflection;

using Wallet.Application.Transfers;
using Wallet.Domain.Accounts;

namespace Wallet.Architecture.Tests;

/// <summary>
/// Regras de dependência entre camadas (PROJETO.md, seção 8.6). Elas são verificadas em build
/// a partir das referências de cada assembly, não só por convenção no diagrama.
/// </summary>
public class LayerDependencyTests
{
    private static readonly Assembly DomainAssembly = typeof(Account).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(TransferHandler).Assembly;

    /// <summary>Garante que a leitura das referências funciona. Sem isto, os outros testes podiam passar sem verificar nada.</summary>
    [Fact]
    public void Application_references_Domain_so_the_check_is_meaningful()
    {
        ReferencedNames(ApplicationAssembly).ShouldContain("Wallet.Domain");
    }

    [Fact]
    public void Domain_does_not_depend_on_any_outer_layer_or_framework()
    {
        var offending = ReferencedNames(DomainAssembly)
            .Where(name => IsForbiddenForDomain(name))
            .ToList();

        offending.ShouldBeEmpty("o domínio não pode depender de outras camadas nem de frameworks de infraestrutura");
    }

    [Fact]
    public void Application_does_not_depend_on_infrastructure_or_presentation()
    {
        var offending = ReferencedNames(ApplicationAssembly)
            .Where(name => IsForbiddenForApplication(name))
            .ToList();

        offending.ShouldBeEmpty("a aplicação depende só do domínio e de abstrações; a implementação fica na infraestrutura");
    }

    private static IEnumerable<string> ReferencedNames(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty);

    private static bool IsForbiddenForDomain(string name) =>
        name.StartsWith("Wallet.Application", StringComparison.Ordinal)
        || name.StartsWith("Wallet.Infrastructure", StringComparison.Ordinal)
        || name.StartsWith("Wallet.Api", StringComparison.Ordinal)
        || name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
        || name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)
        || name.StartsWith("Npgsql", StringComparison.Ordinal);

    private static bool IsForbiddenForApplication(string name) =>
        name.StartsWith("Wallet.Infrastructure", StringComparison.Ordinal)
        || name.StartsWith("Wallet.Api", StringComparison.Ordinal)
        || name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
        || name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)
        || name.StartsWith("Npgsql", StringComparison.Ordinal);
}
