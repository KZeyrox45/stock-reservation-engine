using Microsoft.EntityFrameworkCore;
using StockReservation.Api.Data;
using StockReservation.Api.Domain;

namespace StockReservation.Api.Background;

/// <summary>Expires reservations whose time to live has passed and releases their stock (ADR 0004).</summary>
public sealed class ReservationExpirer(StockDbContext db)
{
    /// <summary>Expires up to <paramref name="batchSize"/> due reservations in one transaction.</summary>
    /// <returns>The number of reservations that were expired.</returns>
    public async Task<int> ExpireDueAsync(int batchSize, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Claim a batch of due reservations. SKIP LOCKED never waits for a row that another transaction
        // holds (for example a confirm in progress), so the job cannot block or deadlock with it.
        var due = await db.Reservations
            .FromSql(
                $"""
                SELECT * FROM reservations
                WHERE status = 'ACTIVE' AND expires_at <= now()
                ORDER BY expires_at
                LIMIT {batchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(ct);

        if (due.Count == 0)
        {
            return 0;
        }

        var now = await db.Database
            .SqlQuery<DateTimeOffset>(
                $"""
                SELECT now() AS "Value"
                """)
            .SingleAsync(ct);

        foreach (var reservation in due)
        {
            reservation.Status = ReservationStatus.Expired;
            reservation.ResolvedAt = now;
        }

        // Lock order (ADR 0004): the reservation rows are already locked, now the stock levels,
        // one SKU at a time in ascending sku_id order.
        foreach (var group in due.GroupBy(r => r.SkuId).OrderBy(g => g.Key))
        {
            var quantity = group.Sum(r => r.Quantity);

            var updated = await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE stock_levels
                SET reserved = reserved - {quantity}, updated_at = now()
                WHERE sku_id = {group.Key}
                """,
                ct);

            if (updated != 1)
            {
                throw new InvalidOperationException($"The stock level of SKU {group.Key} is missing.");
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return due.Count;
    }
}
