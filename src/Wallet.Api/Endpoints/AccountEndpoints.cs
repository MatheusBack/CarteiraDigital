using System.Security.Claims;

using Microsoft.AspNetCore.Mvc;

using Wallet.Api.Auth;
using Wallet.Api.Http;
using Wallet.Application;
using Wallet.Application.Abstractions;
using Wallet.Application.Accounts;
using Wallet.Application.Idempotency;

namespace Wallet.Api.Endpoints;

internal sealed record OpenAccountRequest(string? HolderName, string? Document, string? Password);

/// <summary>Depósito ou saque. <c>amount</c> em reais, com até 2 casas decimais (ex.: 150.75).</summary>
internal sealed record MovementRequest(decimal Amount);

internal static class AccountEndpoints
{
    private const int DefaultStatementLimit = 50;
    private const int MaxStatementLimit = 100;

    public static void MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var accounts = app.MapGroup("/accounts").WithTags("Contas");

        accounts.MapPost("/", OpenAsync)
            .AllowAnonymous()
            .WithSummary("Abrir conta (com senha)")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        accounts.MapGet("/{id:guid}", GetAsync)
            .RequireAuthorization()
            .WithSummary("Consultar saldo e dados (dono ou administrador)")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        accounts.MapGet("/{id:guid}/statement", StatementAsync)
            .RequireAuthorization()
            .WithSummary("Extrato paginado (dono ou administrador)")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        accounts.MapPost("/{id:guid}/deposits", DepositAsync)
            .RequireAuthorization()
            .WithSummary("Depositar (só o dono; exige Idempotency-Key)")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        accounts.MapPost("/{id:guid}/withdrawals", WithdrawAsync)
            .RequireAuthorization()
            .WithSummary("Sacar (só o dono; exige Idempotency-Key)")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<IResult> OpenAsync(
        OpenAccountRequest request,
        OpenAccountHandler handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(
            new OpenAccountCommand(request.HolderName, request.Document, request.Password), ct);

        return result.IsSuccess
            ? TypedResults.Created($"/accounts/{result.Value.Id}", result.Value)
            : Problems.For(result.Error!);
    }

    private static async Task<IResult> GetAsync(
        Guid id,
        ClaimsPrincipal user,
        IWalletQueries queries,
        CancellationToken ct)
    {
        if (!Caller.CanRead(user, id))
        {
            return Problems.For(ApiErrors.Forbidden);
        }

        var account = await queries.GetAccountAsync(id, ct);
        return account is null ? Problems.For(AppErrors.AccountNotFound) : TypedResults.Ok(account);
    }

    private static async Task<IResult> StatementAsync(
        Guid id,
        string? cursor,
        int? limit,
        ClaimsPrincipal user,
        IWalletQueries queries,
        CancellationToken ct)
    {
        if (!Caller.CanRead(user, id))
        {
            return Problems.For(ApiErrors.Forbidden);
        }

        var pageSize = limit ?? DefaultStatementLimit;
        if (pageSize is < 1 or > MaxStatementLimit)
        {
            return Problems.For(ApiErrors.InvalidLimit);
        }

        StatementCursor? parsedCursor = null;
        if (cursor is not null)
        {
            if (!StatementCursor.TryParse(cursor, out var c))
            {
                return Problems.For(ApiErrors.InvalidCursor);
            }

            parsedCursor = c;
        }

        var page = await queries.GetStatementAsync(id, parsedCursor, pageSize, ct);
        return page is null ? Problems.For(AppErrors.AccountNotFound) : TypedResults.Ok(page);
    }

    private static async Task<IResult> DepositAsync(
        Guid id,
        MovementRequest request,
        [FromHeader(Name = Idempotency.KeyHeader)] string? idempotencyKey,
        ClaimsPrincipal user,
        DepositHandler handler,
        HttpContext http,
        CancellationToken ct)
    {
        if (!Caller.Owns(user, id))
        {
            return Problems.For(ApiErrors.Forbidden);
        }

        if (!IdempotencyKey.IsValid(idempotencyKey))
        {
            return Problems.For(ApiErrors.IdempotencyKeyRequired);
        }

        var key = IdempotencyKey.For("deposit", id, idempotencyKey!, new { amount = Idempotency.Canonical(request.Amount) });
        var outcome = await handler.HandleAsync(new MovementCommand(id, request.Amount), key, ct);
        return Idempotency.Respond(http, outcome, TypedResults.Ok);
    }

    private static async Task<IResult> WithdrawAsync(
        Guid id,
        MovementRequest request,
        [FromHeader(Name = Idempotency.KeyHeader)] string? idempotencyKey,
        ClaimsPrincipal user,
        WithdrawHandler handler,
        HttpContext http,
        CancellationToken ct)
    {
        if (!Caller.Owns(user, id))
        {
            return Problems.For(ApiErrors.Forbidden);
        }

        if (!IdempotencyKey.IsValid(idempotencyKey))
        {
            return Problems.For(ApiErrors.IdempotencyKeyRequired);
        }

        var key = IdempotencyKey.For("withdrawal", id, idempotencyKey!, new { amount = Idempotency.Canonical(request.Amount) });
        var outcome = await handler.HandleAsync(new MovementCommand(id, request.Amount), key, ct);
        return Idempotency.Respond(http, outcome, TypedResults.Ok);
    }
}
