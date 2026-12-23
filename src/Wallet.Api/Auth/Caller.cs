using System.Security.Claims;

using Wallet.Application.Transfers;

namespace Wallet.Api.Auth;

/// <summary>Regras de quem pode fazer o quê. Centralizadas aqui para os endpoints não repetirem a lógica.</summary>
internal static class Caller
{
    public static Guid? AccountId(ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirst(AuthClaims.Subject)?.Value, out var id) ? id : null;

    public static bool IsAdmin(ClaimsPrincipal user) =>
        user.HasClaim(AuthClaims.Role, AuthClaims.AdminRole);

    /// <summary>Só o dono da conta movimenta o dinheiro dela (inclusive o administrador não movimenta).</summary>
    public static bool Owns(ClaimsPrincipal user, Guid accountId) =>
        AccountId(user) == accountId;

    /// <summary>Dono ou administrador podem consultar a conta e o extrato.</summary>
    public static bool CanRead(ClaimsPrincipal user, Guid accountId) =>
        IsAdmin(user) || Owns(user, accountId);

    /// <summary>Origem ou destino da transferência.</summary>
    public static bool IsParty(ClaimsPrincipal user, TransferView transfer) =>
        Owns(user, transfer.FromAccountId) || Owns(user, transfer.ToAccountId);
}
