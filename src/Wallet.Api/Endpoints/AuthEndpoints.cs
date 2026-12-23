using Wallet.Api.Auth;
using Wallet.Api.Http;
using Wallet.Application.Accounts;

namespace Wallet.Api.Endpoints;

internal sealed record LoginRequest(string? Document, string? Password);

internal static class AuthEndpoints
{
    private const string AdminKeyHeader = "X-Admin-Key";

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/auth").WithTags("Autenticação");

        auth.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .WithSummary("Entrar com CPF e senha (devolve um token Bearer)")
            .Produces<TokenDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        auth.MapPost("/admin/token", AdminTokenAsync)
            .AllowAnonymous()
            .WithSummary("Token de administrador (exige o header X-Admin-Key)")
            .Produces<TokenDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        LoginHandler handler,
        TokenService tokens,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new LoginCommand(request.Document, request.Password), ct);
        return result.IsSuccess
            ? TypedResults.Ok(tokens.ForAccount(result.Value.Id))
            : Problems.For(result.Error!);
    }

    private static IResult AdminTokenAsync(HttpRequest request, AdminSettings admin, TokenService tokens)
    {
        var provided = request.Headers[AdminKeyHeader].ToString();
        return AdminKey.Matches(provided, admin.ApiKey)
            ? TypedResults.Ok(tokens.ForAdmin())
            : Problems.For(ApiErrors.InvalidAdminKey);
    }
}
