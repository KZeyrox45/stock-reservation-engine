using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StockReservation.Api.Contracts;
using StockReservation.Api.Data;
using StockReservation.Api.Domain;

namespace StockReservation.Api.Endpoints;

public static class SkuEndpoints
{
    private const int DefaultPageSize = 50;

    private const int MaxPageSize = 100;

    public static IEndpointRouteBuilder MapSkuEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/skus");

        group.MapPost("", CreateSku);
        group.MapGet("/{code}", GetSku);
        group.MapPost("/{code}/stock-movements", CreateStockMovement);
        group.MapGet("/{code}/stock-movements", ListStockMovements);

        return app;
    }

    private static async Task<Results<Created<SkuResponse>, ProblemHttpResult>> CreateSku(
        CreateSkuRequest request,
        StockDbContext db,
        CancellationToken ct)
    {
        var error = SkuRules.ValidateCode(request.Code) ?? SkuRules.ValidateName(request.Name);
        if (error is not null)
        {
            return Problems.Validation(error);
        }

        // A SKU always has exactly one stock level row, created together with it with zero quantities.
        var sku = new Sku
        {
            Code = request.Code!,
            Name = request.Name!.Trim(),
            StockLevel = new StockLevel(),
        };
        db.Skus.Add(sku);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Problems.DuplicateSku(request.Code!);
        }

        return TypedResults.Created($"/api/v1/skus/{sku.Code}", SkuResponse.From(sku));
    }

    private static async Task<Results<Ok<SkuResponse>, ProblemHttpResult>> GetSku(
        string code,
        StockDbContext db,
        CancellationToken ct)
    {
        var sku = await db.Skus
            .AsNoTracking()
            .Include(s => s.StockLevel)
            .SingleOrDefaultAsync(s => s.Code == code, ct);

        if (sku is null)
        {
            return Problems.SkuNotFound(code);
        }

        return TypedResults.Ok(SkuResponse.From(sku));
    }

    private static async Task<Results<JsonHttpResult<StockMovementCreatedResponse>, ProblemHttpResult>> CreateStockMovement(
        string code,
        CreateStockMovementRequest request,
        StockDbContext db,
        CancellationToken ct)
    {
        if (!MovementRules.TryParseRequestedType(request.Type, out var type))
        {
            return Problems.Validation("type must be RECEIPT or ADJUSTMENT.");
        }

        var error = MovementRules.Validate(type, request.QuantityDelta, request.Note);
        if (error is not null)
        {
            return Problems.Validation(error);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var skuId = await db.Skus
            .AsNoTracking()
            .Where(s => s.Code == code)
            .Select(s => (long?)s.Id)
            .SingleOrDefaultAsync(ct);

        if (skuId is null)
        {
            return Problems.SkuNotFound(code);
        }

        var delta = request.QuantityDelta;

        // Atomic conditional update (ADR 0003): the check and the change happen in one statement,
        // so concurrent requests cannot push available stock below zero.
        var affected = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE stock_levels
            SET on_hand = on_hand + {delta}, updated_at = now()
            WHERE sku_id = {skuId.Value} AND on_hand + {delta} - reserved >= 0
            """,
            ct);

        if (affected == 0)
        {
            return Problems.InsufficientStock(
                "The change would make available stock negative (on-hand would drop below the reserved quantity).");
        }

        var movement = new StockMovement
        {
            SkuId = skuId.Value,
            Type = type,
            QuantityDelta = delta,
            Note = request.Note,
        };
        db.StockMovements.Add(movement);
        await db.SaveChangesAsync(ct);

        var level = await db.StockLevels.AsNoTracking().SingleAsync(l => l.SkuId == skuId.Value, ct);

        await transaction.CommitAsync(ct);

        var body = new StockMovementCreatedResponse(
            StockMovementResponse.From(code, movement),
            StockLevelsResponse.From(level));

        return TypedResults.Json(body, statusCode: StatusCodes.Status201Created);
    }

    private static async Task<Results<Ok<StockMovementPageResponse>, ProblemHttpResult>> ListStockMovements(
        string code,
        StockDbContext db,
        CancellationToken ct,
        int? limit = null,
        long? before = null)
    {
        var pageSize = limit ?? DefaultPageSize;
        if (pageSize is < 1 or > MaxPageSize)
        {
            return Problems.Validation($"limit must be between 1 and {MaxPageSize}.");
        }

        var skuId = await db.Skus
            .AsNoTracking()
            .Where(s => s.Code == code)
            .Select(s => (long?)s.Id)
            .SingleOrDefaultAsync(ct);

        if (skuId is null)
        {
            return Problems.SkuNotFound(code);
        }

        // Read one extra row to know whether another page exists.
        var rows = await db.StockMovements
            .AsNoTracking()
            .Where(m => m.SkuId == skuId.Value && (before == null || m.Id < before))
            .OrderByDescending(m => m.Id)
            .Take(pageSize + 1)
            .ToListAsync(ct);

        var items = rows
            .Take(pageSize)
            .Select(m => StockMovementResponse.From(code, m))
            .ToList();

        long? nextBefore = rows.Count > pageSize ? items[^1].Id : null;

        return TypedResults.Ok(new StockMovementPageResponse(items, nextBefore));
    }
}
