using StockReservation.Api.Domain;

namespace StockReservation.Api.Contracts;

public sealed record CreateChannelRequest(string? Code, string? Name);

public sealed record ChannelResponse(string Code, string Name)
{
    public static ChannelResponse From(Channel channel) => new(channel.Code, channel.Name);
}
