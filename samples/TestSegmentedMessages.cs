#:property PublishAot=false

using System.Net.Http.Json;

// Start JsonGlot.Api first. Pass its base URL as the first argument to use a different port.
using var client = new HttpClient { BaseAddress = new Uri(args.FirstOrDefault() ?? "http://localhost:5180") };
var cases = new[]
{
    new Messages("pt-BR", "Usuário não encontrado.", "Pedido não encontrado.", "Pagamento recusado."),
    new Messages("en-US", "User not found.", "Order not found.", "Payment declined."),
    new Messages("es-ES", "Usuario no encontrado.", "Pedido no encontrado.", "Pago rechazado."),
    new Messages("de-DE", "Benutzer nicht gefunden.", "Bestellung nicht gefunden.", "Zahlung abgelehnt.")
};

foreach (var expected in cases)
{
    using var request = new HttpRequestMessage(HttpMethod.Get, "/examples/segmented-messages");
    request.Headers.AcceptLanguage.ParseAdd(expected.Culture);
    using var response = await client.SendAsync(request);
    response.EnsureSuccessStatusCode();

    var actual = await response.Content.ReadFromJsonAsync<Messages>();
    if (actual != expected)
    {
        throw new InvalidOperationException($"Expected {expected}, received {actual}.");
    }

    Console.WriteLine($"PASS {expected.Culture} - UserMessages, OrderMessages, PaymentMessages");
}

internal sealed record Messages(string Culture, string UserNotFound, string OrderNotFound, string PaymentRejected);
