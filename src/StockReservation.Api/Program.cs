using Microsoft.EntityFrameworkCore;
using StockReservation.Api.Data;
using StockReservation.Api.Endpoints;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException(
        "Connection string 'Default' is not configured. Set it with 'dotnet user-secrets'.");

builder.Services.AddDbContext<StockDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddProblemDetails();

var app = builder.Build();

app.MapSkuEndpoints();
app.MapChannelEndpoints();
app.MapReservationEndpoints();

app.Run();

// Make the entry point visible to the integration tests
public partial class Program;
