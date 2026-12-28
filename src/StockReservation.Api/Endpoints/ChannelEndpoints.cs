using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StockReservation.Api.Contracts;
using StockReservation.Api.Data;
using StockReservation.Api.Domain;

namespace StockReservation.Api.Endpoints;

public static class ChannelEndpoints
{
    public static IEndpointRouteBuilder MapChannelEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/channels");

        group.MapPost("", CreateChannel);
        group.MapGet("/{code}", GetChannel);

        return app;
    }

    private static async Task<Results<Created<ChannelResponse>, ProblemHttpResult>> CreateChannel(
        CreateChannelRequest request,
        StockDbContext db,
        CancellationToken ct)
    {
        var error = ChannelRules.ValidateCode(request.Code) ?? ChannelRules.ValidateName(request.Name);
        if (error is not null)
        {
            return Problems.Validation(error);
        }

        var channel = new Channel
        {
            Code = request.Code!,
            Name = request.Name!.Trim(),
        };
        db.Channels.Add(channel);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Problems.DuplicateChannel(request.Code!);
        }

        return TypedResults.Created($"/api/v1/channels/{channel.Code}", ChannelResponse.From(channel));
    }

    private static async Task<Results<Ok<ChannelResponse>, ProblemHttpResult>> GetChannel(
        string code,
        StockDbContext db,
        CancellationToken ct)
    {
        var channel = await db.Channels
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Code == code, ct);

        if (channel is null)
        {
            return Problems.ChannelNotFound(code);
        }

        return TypedResults.Ok(ChannelResponse.From(channel));
    }
}
