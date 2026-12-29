using Microsoft.AspNetCore.Http.HttpResults;

namespace StockReservation.Api.Endpoints;

/// <summary>Builds Problem Details (RFC 9457) responses with the stable error types of the API contract.</summary>
public static class Problems
{
    public static ProblemHttpResult Validation(string detail) =>
        TypedResults.Problem(
            detail: detail,
            statusCode: StatusCodes.Status400BadRequest,
            title: "Validation error",
            type: "/problems/validation-error");

    public static ProblemHttpResult SkuNotFound(string code) =>
        TypedResults.Problem(
            detail: $"SKU '{code}' was not found.",
            statusCode: StatusCodes.Status404NotFound,
            title: "Not found",
            type: "/problems/not-found");

    public static ProblemHttpResult ChannelNotFound(string code) =>
        TypedResults.Problem(
            detail: $"Channel '{code}' was not found.",
            statusCode: StatusCodes.Status404NotFound,
            title: "Not found",
            type: "/problems/not-found");

    public static ProblemHttpResult ReservationNotFound(Guid id) =>
        TypedResults.Problem(
            detail: $"Reservation '{id}' was not found.",
            statusCode: StatusCodes.Status404NotFound,
            title: "Not found",
            type: "/problems/not-found");

    public static ProblemHttpResult DuplicateSku(string code) =>
        TypedResults.Problem(
            detail: $"A SKU with code '{code}' already exists.",
            statusCode: StatusCodes.Status409Conflict,
            title: "Duplicate SKU",
            type: "/problems/duplicate-sku");

    public static ProblemHttpResult DuplicateChannel(string code) =>
        TypedResults.Problem(
            detail: $"A channel with code '{code}' already exists.",
            statusCode: StatusCodes.Status409Conflict,
            title: "Duplicate channel",
            type: "/problems/duplicate-channel");

    public static ProblemHttpResult ReservationNotActive(string detail) =>
        TypedResults.Problem(
            detail: detail,
            statusCode: StatusCodes.Status409Conflict,
            title: "Reservation not active",
            type: "/problems/reservation-not-active");

    public static ProblemHttpResult InsufficientStock(string detail) =>
        TypedResults.Problem(
            detail: detail,
            statusCode: StatusCodes.Status409Conflict,
            title: "Insufficient stock",
            type: "/problems/insufficient-stock");
}
