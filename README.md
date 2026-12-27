# JsonGlot

JsonGlot brings strongly typed JSON localization to ASP.NET Core 11. Define a C# class or record, translate its properties in JSON, and inject it to read messages such as `messages.UserNotFound` in the request's UI culture.

The library uses the ASP.NET Core shared framework. It has no third-party runtime dependencies. The source distribution includes a Portuguese guide in `LEIAME.md`.

## Quick start

To install a published release in a .NET 11 web project, run the following command.

```sh
dotnet add package JsonGlot
```

To try a local build, copy `JsonGlot.1.0.0.nupkg` into a `packages` directory in your web project and use that directory as the source.

```sh
dotnet add package JsonGlot --version 1.0.0 --source ./packages
```

### 1. Define the resource type

Choose your own name and implement the empty marker interface `ITranslateResource`. Put this type in `UserMessages.cs`.

```csharp
using JsonGlot;

public sealed record UserMessages : ITranslateResource
{
    public required string UserNotFound { get; init; }

    [FormatArguments(1)]
    public required string InvalidEmail { get; init; }

    public string FormatInvalidEmail(string email) => string.Format(InvalidEmail, email);
}
```

### 2. Add a JSON file per culture

Create `Localization/pt-BR.json` under the web project's content root.

```json
{
  "UserNotFound": "Usuário não encontrado.",
  "InvalidEmail": "O e-mail {0} é inválido."
}
```

Create `Localization/en-US.json` in the same directory.

```json
{
  "UserNotFound": "User not found.",
  "InvalidEmail": "The email address {0} is invalid."
}
```

To explicitly copy these files during build and publish, include this item group in a web SDK project.

```xml
<ItemGroup>
  <Content Update="Localization/**/*.json"
           CopyToOutputDirectory="PreserveNewest"
           CopyToPublishDirectory="PreserveNewest" />
</ItemGroup>
```

### 3. Register and inject the concrete type

Use the standard localization middleware before code that resolves the resource. Here is a complete minimal `Program.cs`.

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddJsonGlot<UserMessages>();

var app = builder.Build();
app.UseRequestLocalization("pt-BR", "en-US");

app.MapGet("/examples/user-not-found", (UserMessages messages) =>
    Results.NotFound(new
    {
        Code = nameof(UserMessages.UserNotFound),
        Message = messages.UserNotFound
    }));

app.Run();
```

With `Accept-Language: en-US`, this example returns HTTP 404 with the following body.

```json
{
  "code": "UserNotFound",
  "message": "User not found."
}
```

The first culture in this middleware overload is the default. Applications with existing request localization settings can keep their own providers and culture selection. The library reads `CultureInfo.CurrentUICulture` when the concrete resource is first resolved in each scope.

## Multiple message classes in one directory

Keep users, orders and payments in separate contracts. Each class or record implements `ITranslateResource`. For example, add these two types alongside `UserMessages` from the quick start.

```csharp
using JsonGlot;

public sealed record OrderMessages(string OrderNotFound, string OrderCancelled) : ITranslateResource;

public sealed class PaymentMessages : ITranslateResource
{
    public string PaymentRejected { get; private set; } = string.Empty;
    public string InsufficientFunds { get; private set; } = string.Empty;
}
```

Register each type once before `builder.Build()`. All three registrations use the default `Localization` directory.

```csharp
builder.Services.AddJsonGlot<UserMessages>();
builder.Services.AddJsonGlot<OrderMessages>();
builder.Services.AddJsonGlot<PaymentMessages>();
```

Name each file `<TypeName>.<culture>.json`. Use the simple C# type name without its namespace. Each file contains exactly the properties of its own type. If you started with the quick start, rename the two user files and keep their contents.

| Contract | Portuguese | English |
| --- | --- | --- |
| `UserMessages` | `UserMessages.pt-BR.json` | `UserMessages.en-US.json` |
| `OrderMessages` | `OrderMessages.pt-BR.json` | `OrderMessages.en-US.json` |
| `PaymentMessages` | `PaymentMessages.pt-BR.json` | `PaymentMessages.en-US.json` |

For example, `Localization/OrderMessages.en-US.json` contains these two keys.

```json
{
  "OrderNotFound": "Order not found.",
  "OrderCancelled": "Order cancelled."
}
```

Inject the concrete types together after `UseRequestLocalization`. The sample API exposes this endpoint.

```csharp
app.MapGet("/examples/segmented-messages", (
    UserMessages users, OrderMessages orders, PaymentMessages payments) => Results.Ok(new
{
    Culture = CultureInfo.CurrentUICulture.Name,
    users.UserNotFound,
    orders.OrderNotFound,
    payments.PaymentRejected
}));
```

Import `System.Globalization` in `Program.cs` for `CultureInfo`.

### How JsonGlot selects files

- At startup, JsonGlot checks each type independently. If it finds at least one `OrderMessages.<culture>.json`, it uses only that pattern for `OrderMessages` in every culture. Filename matching is case-insensitive. JSON keys remain case-sensitive.
- If the type has no named files, it can still use plain files such as `pt-BR.json`. A different type's named files do not change this choice.
- A missing or invalid named file leaves every message for that type and culture empty. JsonGlot never fills gaps from a plain file or another language. Other types can use the same property names without sharing values.

### Separate directories

Set `ResourcesPath` to keep a contract in its own directory. This also separates types that have the same simple name in different namespaces. The same filename rules apply, and the loader scans only the top level of the selected directory.

```csharp
using JsonGlot;

public sealed class VehicleErrors : ITranslateResource
{
    public string VehicleNotFound { get; private set; } = string.Empty;
}
```

Register the additional type before `builder.Build()`.

```csharp
builder.Services.AddJsonGlot<VehicleErrors>(options =>
{
    options.ResourcesPath = "Localization/Vehicles";
});
```

A file such as `Localization/Vehicles/en-US.json` should contain only the keys for `VehicleErrors`. Inject each concrete type into a controller, endpoint or scoped service. The marker interface is only a generic constraint.

## Validation and lifetime

| Situation | Result |
| --- | --- |
| All keys and values are valid | The typed object for that culture is returned. |
| Missing file, unreadable file, malformed JSON or wrong root | All messages for that type and culture are empty strings. |
| Missing, extra, duplicate or incorrectly cased JSON key | The entire file is rejected. |
| Null, blank or non-string value | The entire file is rejected. |
| Invalid composite format on an annotated property | The entire file is rejected. |
| Client asks for an unsupported culture | The host's request localization middleware chooses the culture. |
| Invalid C# contract or duplicate registration | Registration fails with a configuration error. |

Rejected files produce a warning through `ILogger`. Other types and cultures continue working. A missing culture returns an empty object even when another language is available. A valid HTTP error code or stable application error identifier helps clients handle this case.

- Use a concrete type with at least one public string property. Use `init`, a private setter or a positional record. All keys are required, including properties without the C# `required` modifier. Avoid renamed properties, custom converters and mutable state.
- Resource constructors must accept empty strings. Use simple data-only contracts. Helper methods are fine.
- `[FormatArguments(1)]` checks composite formatting syntax and the minimum number of arguments. The count equals the highest index plus one. Repeating or reordering placeholders is valid. The check does not enforce how many times each placeholder appears, or validate argument types.
- Files are loaded at host startup. The first lookup also initializes the catalog when used without a running host. Restart the application to pick up changes. Lookups use a case-insensitive culture name and never derive a filesystem path from a request.
- Each type is registered as scoped. Read-only instances are cached per culture and may be shared across requests. Never mutate them or capture a scoped resource in a singleton.
- The library uses reflection and System.Text.Json metadata. This distribution targets the regular ASP.NET Core runtime. Native AOT and trimming have not been validated.

## Build from source

Run the following commands at the solution root with the .NET 11 SDK installed.

```sh
dotnet restore
dotnet build -c Release --no-restore
dotnet run --project tests/JsonGlot.Tests -c Release --no-build
dotnet pack src/JsonGlot -c Release --no-build --output artifacts
dotnet run --project samples/JsonGlot.Api -c Release --no-build
```

The test project uses xUnit v3 and Microsoft.Testing.Platform. It also supports `dotnet test -c Release`.

### Test the sample API

Leave the sample running and run this command from the solution root in a second terminal.

```sh
dotnet run --file samples/TestSegmentedMessages.cs
```

The test calls `GET /examples/segmented-messages` with `pt-BR`, `en-US`, `es-ES` and `de-DE`. It checks the response culture and all three messages, and exits with an error on any mismatch. The default URL is `http://localhost:5180`. To use another port, append `-- http://localhost:5200` to the command.

For a manual check, open `samples/JsonGlot.Api/JsonGlot.Api.http` or run the following request.

```sh
curl -H "Accept-Language: en-US" http://localhost:5180/examples/segmented-messages
```

The API returns HTTP 200 with this body.

```json
{
  "culture": "en-US",
  "userNotFound": "User not found.",
  "orderNotFound": "Order not found.",
  "paymentRejected": "Payment declined."
}
```

To test isolation, remove `OrderCancelled` from `Localization/OrderMessages.en-US.json` in the sample and restart the API. Repeat the request. Only `orderNotFound` becomes empty. Restore the key and restart the API before rerunning the automated test.
