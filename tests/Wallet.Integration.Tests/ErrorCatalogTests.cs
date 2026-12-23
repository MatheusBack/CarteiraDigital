using System.Reflection;
using System.Text.RegularExpressions;

using Wallet.Api.Http;
using Wallet.Application;
using Wallet.Domain;
using Wallet.Domain.Common;

namespace Wallet.Integration.Tests;

/// <summary>
/// O catálogo de erros (docs/erros.md) e o código precisam dizer a mesma coisa. Sem isto, um código novo
/// fica sem documentação, ou a documentação continua falando de um código que não existe mais.
/// </summary>
public sealed class ErrorCatalogTests
{
    private static readonly Regex Heading = new(@"^### ([a-z-]+)\s*$", RegexOptions.Multiline | RegexOptions.Compiled);

    [Fact]
    public void Every_error_code_the_api_can_return_is_documented()
    {
        CodesInCode().Except(DocumentedCodes()).ShouldBeEmpty("códigos sem documentação em docs/erros.md");
    }

    [Fact]
    public void Every_documented_code_exists_in_the_code()
    {
        DocumentedCodes().Except(CodesInCode()).ShouldBeEmpty("códigos documentados que não existem mais no código");
    }

    private static HashSet<string> CodesInCode() =>
        new[] { typeof(Errors), typeof(AppErrors), typeof(ApiErrors) }
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(field => field.FieldType == typeof(Error))
            .Select(field => ((Error)field.GetValue(null)!).Code)
            .ToHashSet();

    private static HashSet<string> DocumentedCodes()
    {
        var root = FindRepoRoot();
        var text = File.ReadAllText(Path.Combine(root, "docs", "erros.md"));
        return Heading.Matches(text).Select(m => m.Groups[1].Value).ToHashSet();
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
