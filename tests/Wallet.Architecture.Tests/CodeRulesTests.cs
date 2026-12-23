using System.Text.RegularExpressions;

namespace Wallet.Architecture.Tests;

/// <summary>
/// Regras de código verificadas no texto-fonte. Não precisam de ferramenta extra e pegam o que a reflexão
/// não enxerga (chamadas dentro de métodos).
/// </summary>
public sealed class CodeRulesTests
{
    /// <summary>Relógio real e espera fixa: ambos tornam os testes intermitentes ou dependentes da hora.</summary>
    private static readonly Regex RealClockOrSleep = new(
        @"DateTime(Offset)?\.(Now|UtcNow|Today)\b|Thread\.Sleep\(", RegexOptions.Compiled);

    /// <summary>Dinheiro nunca em ponto flutuante (decisão 007 do PROJETO.md).</summary>
    private static readonly Regex FloatingPoint = new(@"\b(double|float)\b", RegexOptions.Compiled);

    [Fact]
    public void Code_never_reads_the_real_clock_or_sleeps()
    {
        var offending = Scan(["src", "tests"], RealClockOrSleep, _ => true);
        offending.ShouldBeEmpty("use TimeProvider (produção) ou FakeTimeProvider (testes), nunca o relógio real nem Thread.Sleep");
    }

    [Fact]
    public void Domain_and_application_never_use_floating_point_for_money()
    {
        var offending = Scan(["src/Wallet.Domain", "src/Wallet.Application"], FloatingPoint, _ => true);
        offending.ShouldBeEmpty("dinheiro é long em centavos ou decimal, nunca double/float");
    }

    /// <summary>Procura o padrão em todos os .cs, ignorando comentários e as pastas bin/obj.</summary>
    private static List<string> Scan(string[] folders, Regex pattern, Func<string, bool> include)
    {
        var root = FindRepoRoot();
        var separator = Path.DirectorySeparatorChar;
        var offending = new List<string>();

        foreach (var folder in folders)
        {
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains($"{separator}bin{separator}") || file.Contains($"{separator}obj{separator}")
                    || !include(file))
                {
                    continue;
                }

                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    var trimmed = lines[i].TrimStart();
                    if (trimmed.StartsWith("//", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (pattern.IsMatch(lines[i]))
                    {
                        offending.Add($"{Path.GetRelativePath(root, file)}:{i + 1}: {lines[i].Trim()}");
                    }
                }
            }
        }

        return offending;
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
