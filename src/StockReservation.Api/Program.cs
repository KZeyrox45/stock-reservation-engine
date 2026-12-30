using Microsoft.EntityFrameworkCore;
using StockReservation.Api.Background;
using StockReservation.Api.Data;
using StockReservation.Api.Endpoints;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException(
        "Connection string 'Default' is not configured. Set it with 'dotnet user-secrets'.");

builder.Services.AddDbContext<StockDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddProblemDetails();

builder.Services.AddOptions<ReservationExpiryOptions>()
    .BindConfiguration(ReservationExpiryOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddScoped<ReservationExpirer>();

// The job can be switched off with ReservationExpiry:Enabled=false (the integration tests do this
// and call the expirer directly, so that they control when expiry happens).
if (builder.Configuration.GetValue("ReservationExpiry:Enabled", true))
{
    builder.Services.AddHostedService<ReservationExpiryService>();
}

var app = builder.Build();

app.MapSkuEndpoints();
app.MapChannelEndpoints();
app.MapReservationEndpoints();

app.Run();

// Make the entry point visible to the integration tests
public partial class Program;
