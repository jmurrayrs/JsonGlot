using System;
using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using JsonGlot.Api.Resources;

var builder = WebApplication.CreateBuilder(args);

var cultures = builder.Configuration
    .GetRequiredSection("Localization:SupportedCultures")
    .Get<string[]>();

if (cultures is not { Length: > 0 })
{
    throw new InvalidOperationException("Configure at least one supported culture.");
}

builder.Services.AddJsonGlot<UserMessages>();
builder.Services.AddJsonGlot<OrderMessages>();
builder.Services.AddJsonGlot<PaymentMessages>();
builder.Services.AddJsonGlot<VehicleErrors>(options =>
{
    options.ResourcesPath = "Localization/Vehicles";
});

var app = builder.Build();

// The first supported culture is the default when the request has no match.
app.UseRequestLocalization(cultures);

app.MapGet("/", (UserMessages users, VehicleErrors vehicles) => Results.Ok(new
{
    Culture = CultureInfo.CurrentUICulture.Name,
    users.UserNotFound,
    users.UserAlreadyExists,
    users.InvalidPassword,
    users.InvalidEmail,
    vehicles.VehicleNotFound
}));

app.MapGet("/examples/segmented-messages", (
    UserMessages users, OrderMessages orders, PaymentMessages payments) => Results.Ok(new
{
    Culture = CultureInfo.CurrentUICulture.Name,
    users.UserNotFound,
    orders.OrderNotFound,
    payments.PaymentRejected
}));

// These demo endpoints intentionally return errors. The code remains stable across languages.
app.MapGet("/examples/user-not-found", (UserMessages messages) => Results.NotFound(new
{
    Code = nameof(UserMessages.UserNotFound),
    Message = messages.UserNotFound
}));

app.MapGet("/examples/invalid-email", (string email, UserMessages messages) => Results.BadRequest(new
{
    Code = nameof(UserMessages.InvalidEmail),
    Message = messages.FormatInvalidEmail(email)
}));

app.MapGet("/examples/vehicle-not-found", (VehicleErrors messages) => Results.NotFound(new
{
    Code = nameof(VehicleErrors.VehicleNotFound),
    Message = messages.VehicleNotFound
}));

app.Run();
