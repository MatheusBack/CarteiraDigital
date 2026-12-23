namespace Wallet.Api.Http;

/// <summary>
/// Relógio com a mesma precisão do PostgreSQL (microssegundos). Sem isto, a resposta do POST traz a hora com
/// 100 ns e o GET devolve a mesma hora truncada pelo banco: o mesmo recurso aparece com dois horários.
/// </summary>
internal sealed class PostgresPrecisionTimeProvider : TimeProvider
{
    private const long TicksPerMicrosecond = TimeSpan.TicksPerMillisecond / 1000;

    public override DateTimeOffset GetUtcNow()
    {
        var now = System.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TicksPerMicrosecond));
    }
}
