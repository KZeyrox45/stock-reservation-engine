using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockReservation.Api.Contracts;
using StockReservation.Api.Data;
using StockReservation.Api.Domain;

namespace StockReservation.Api.Endpoints;

public static class ReservationEndpoints
{
    public static IEndpointRouteBuilder MapReservationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/reservations");

        group.MapPost("", CreateReservation);
        group.MapGet("/{id}", GetReservation);
        group.MapPost("/{id}/confirm", ConfirmReservation);
        group.MapPost("/{id}/cancel", CancelReservation);

        return app;
    }

    private static async Task<Results<Created<ReservationResponse>, ProblemHttpResult>> CreateReservation(
        CreateReservationRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        StockDbContext db,
        CancellationToken ct)
    {
        // The key is validated here. Storing it and replaying earlier responses is added in the idempotency slice.
        var error = ReservationRules.ValidateIdempotencyKey(idempotencyKey)
            ?? ReservationRules.ValidateRequest(request.ChannelCode, request.SkuCode, request.Quantity, request.TtlSeconds);
        if (error is not null)
        {
            return Problems.Validation(error);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var skuId = await db.Skus
            .AsNoTracking()
            .Where(s => s.Code == request.SkuCode)
            .Select(s => (long?)s.Id)
            .SingleOrDefaultAsync(ct);

        if (skuId is null)
        {
            return Problems.SkuNotFound(request.SkuCode!);
        }

        var channelId = await db.Channels
            .AsNoTracking()
            .Where(c => c.Code == request.ChannelCode)
            .Select(c => (long?)c.Id)
            .SingleOrDefaultAsync(ct);

        if (channelId is null)
        {
            return Problems.ChannelNotFound(request.ChannelCode!);
        }

        var quantity = request.Quantity;

        // Atomic conditional update (ADR 0003): take the stock only if enough is still available.
        var affected = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE stock_levels
            SET reserved = reserved + {quantity}, updated_at = now()
            WHERE sku_id = {skuId.Value} AND on_hand - reserved >= {quantity}
            """,
            ct);

        if (affected == 0)
        {
            return Problems.InsufficientStock("Not enough available stock for this reservation.");
        }

        // Use the database clock, the same one that confirm compares against.
        // now() is fixed for the whole transaction, so it equals the created_at default.
        var now = await db.Database
            .SqlQuery<DateTimeOffset>(
                $"""
                SELECT now() AS "Value"
                """)
            .SingleAsync(ct);

        var reservation = new Reservation
        {
            SkuId = skuId.Value,
            ChannelId = channelId.Value,
            Quantity = quantity,
            Status = ReservationStatus.Active,
            ExpiresAt = now.AddSeconds(ReservationRules.ResolveTtlSeconds(request.TtlSeconds)),
        };
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);

        return TypedResults.Created(
            $"/api/v1/reservations/{reservation.Id}",
            ReservationResponse.From(request.SkuCode!, request.ChannelCode!, reservation));
    }

    private static async Task<Results<Ok<ReservationResponse>, ProblemHttpResult>> GetReservation(
        string id,
        StockDbContext db,
        CancellationToken ct)
    {
        if (!Guid.TryParse(id, out var reservationId))
        {
            return Problems.Validation("The reservation id must be a UUID.");
        }

        var response = await LoadResponseAsync(db, reservationId, ct);
        if (response is null)
        {
            return Problems.ReservationNotFound(reservationId);
        }

        return TypedResults.Ok(response);
    }

    private static async Task<Results<Ok<ReservationResponse>, ProblemHttpResult>> ConfirmReservation(
        string id,
        StockDbContext db,
        CancellationToken ct)
    {
        if (!Guid.TryParse(id, out var reservationId))
        {
            return Problems.Validation("The reservation id must be a UUID.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Lock order (ADR 0004): the reservation row first, then the stock level row.
        // The status check, the expiry check and the change happen in one statement, so a concurrent
        // confirm, cancel or expiry can win only once.
        var transitioned = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE reservations
            SET status = 'CONFIRMED', resolved_at = now()
            WHERE id = {reservationId} AND status = 'ACTIVE' AND expires_at > now()
            """,
            ct);

        var reservation = await db.Reservations
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == reservationId, ct);

        if (reservation is null)
        {
            return Problems.ReservationNotFound(reservationId);
        }

        if (transitioned == 0)
        {
            return await RejectTransitionAsync(db, reservation, ReservationStatus.Confirmed, ct);
        }

        // The goods leave the warehouse: on-hand and reserved both drop by the reserved quantity.
        var stockUpdated = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE stock_levels
            SET on_hand = on_hand - {reservation.Quantity},
                reserved = reserved - {reservation.Quantity},
                updated_at = now()
            WHERE sku_id = {reservation.SkuId}
            """,
            ct);

        if (stockUpdated != 1)
        {
            throw new InvalidOperationException($"The stock level of SKU {reservation.SkuId} is missing.");
        }

        db.StockMovements.Add(new StockMovement
        {
            SkuId = reservation.SkuId,
            Type = MovementType.Issue,
            QuantityDelta = -reservation.Quantity,
            ReservationId = reservation.Id,
        });
        await db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);

        return TypedResults.Ok((await LoadResponseAsync(db, reservationId, ct))!);
    }

    private static async Task<Results<Ok<ReservationResponse>, ProblemHttpResult>> CancelReservation(
        string id,
        StockDbContext db,
        CancellationToken ct)
    {
        if (!Guid.TryParse(id, out var reservationId))
        {
            return Problems.Validation("The reservation id must be a UUID.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Lock order (ADR 0004): the reservation row first, then the stock level row.
        // An active reservation can always be cancelled, even if its expiry time has passed
        // but the background job has not marked it as expired yet.
        var transitioned = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE reservations
            SET status = 'CANCELLED', resolved_at = now()
            WHERE id = {reservationId} AND status = 'ACTIVE'
            """,
            ct);

        var reservation = await db.Reservations
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == reservationId, ct);

        if (reservation is null)
        {
            return Problems.ReservationNotFound(reservationId);
        }

        if (transitioned == 0)
        {
            return await RejectTransitionAsync(db, reservation, ReservationStatus.Cancelled, ct);
        }

        // The stock goes back to the available pool: only the reserved quantity drops.
        var stockUpdated = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE stock_levels
            SET reserved = reserved - {reservation.Quantity}, updated_at = now()
            WHERE sku_id = {reservation.SkuId}
            """,
            ct);

        if (stockUpdated != 1)
        {
            throw new InvalidOperationException($"The stock level of SKU {reservation.SkuId} is missing.");
        }

        await transaction.CommitAsync(ct);

        return TypedResults.Ok((await LoadResponseAsync(db, reservationId, ct))!);
    }

    /// <summary>
    /// Explains why a transition did not happen. Repeating a transition that already happened is safe
    /// and answers with the current state; anything else is a conflict.
    /// </summary>
    private static async Task<Results<Ok<ReservationResponse>, ProblemHttpResult>> RejectTransitionAsync(
        StockDbContext db,
        Reservation reservation,
        ReservationStatus target,
        CancellationToken ct)
    {
        if (reservation.Status == target)
        {
            return TypedResults.Ok((await LoadResponseAsync(db, reservation.Id, ct))!);
        }

        var detail = reservation.Status == ReservationStatus.Active
            ? "The reservation has expired."
            : $"The reservation is {reservation.Status.ToString().ToUpperInvariant()} and cannot be " +
              $"{target.ToString().ToUpperInvariant()}.";

        return Problems.ReservationNotActive(detail);
    }

    private static async Task<ReservationResponse?> LoadResponseAsync(
        StockDbContext db,
        Guid reservationId,
        CancellationToken ct)
    {
        var row = await (
            from r in db.Reservations.AsNoTracking()
            join s in db.Skus on r.SkuId equals s.Id
            join c in db.Channels on r.ChannelId equals c.Id
            where r.Id == reservationId
            select new { Reservation = r, SkuCode = s.Code, ChannelCode = c.Code })
            .SingleOrDefaultAsync(ct);

        return row is null
            ? null
            : ReservationResponse.From(row.SkuCode, row.ChannelCode, row.Reservation);
    }
}
