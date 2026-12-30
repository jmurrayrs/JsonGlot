# ⭐ Enjoying JsonGlot? Show your support by giving us a star on GitHub!

# JsonGlot

JsonGlot is a library that allows developers to define message contracts using C# classes or records while storing their respective translations in JSON files.

The library leverages built-in .NET features such as Reflection, System.Text.Json, Dependency Injection, and Globalization.

# Release Versions

- **1.2.0** — Introduced automatic discovery and registration of translation resources.
- **1.1.0** — Extended framework compatibility to .NET 8, .NET 9, .NET 10, and .NET 11.
- **1.0.0** — Initial release of JsonGlot.

## Release Notes

### Version 1.2.0

- **Automatic resource discovery** — Introduced the parameterless `AddJsonGlot()` extension method, which automatically discovers and registers classes and records implementing `ITranslateResource`.
- **Assembly scanning** — Added support for discovering translation resources across multiple application assemblies, including referenced class libraries.
- **Simplified dependency injection** — Eliminated the need to register each translation resource individually, reducing boilerplate code in large applications.
- **Hybrid registration** — Enabled automatic and explicit registration to coexist, allowing developers to customize individual resources while automatically registering the remaining ones.
- **Duplicate registration prevention** — Automatic discovery skips previously registered resources, preserving existing configurations.
- **Backward compatibility** — Preserved the existing `AddJsonGlot<TResource>()` extension method and all previously supported configurations.

### Version 1.1.0

- **Multi-targeting support** — Expanded compatibility with earlier versions of .NET, allowing developers to integrate JsonGlot into existing applications without upgrading their target framework.
- **Backward compatibility** — Preserved the existing public API, resource contracts, and dependency injection configuration.

### Version 1.0.0

- Initial release of JsonGlot for .NET 11, providing strongly typed JSON localization for ASP.NET Core, console, and desktop applications.

### Documentation Guide

| Application                                  | Who selects the language?                                           | How do I get the messages?                            |
| -------------------------------------------- | ------------------------------------------------------------------- | ----------------------------------------------------- |
| [ASP.NET Core Web API](#aspnet-core-web-api) | Request localization middleware, for example from `Accept-Language` | Inject the resource into an endpoint or controller.   |
| [Console](#console)                          | The UI culture of the running process                               | Resolve the resource in a scope for the command.      |
| [Desktop](#desktop)                          | The UI culture of the application                                   | Resolve the resource when opening a window or dialog. |

The examples target .NET 11 and assume your project references JsonGlot. JsonGlot uses the `Microsoft.AspNetCore.App` shared framework. Framework-dependent deployments require the ASP.NET Core 11 runtime, including console and desktop apps.

## Shared files

All three examples use the same C# type and two translation files. Add them to your project once.

### UserMessages.cs

Choose a class or record name that fits your application and implement `ITranslateResource`. Each public string property corresponds to a JSON key.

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

### Translation files

Create a `Localization` directory beside your project file. Use one file per type and culture.

**Localization/UserMessages.pt-BR.json**

```json
{
    "UserNotFound": "Usuário não encontrado.",
    "InvalidEmail": "O e-mail {0} é inválido."
}
```

**Localization/UserMessages.en-US.json**

```json
{
    "UserNotFound": "User not found.",
    "InvalidEmail": "The email address {0} is invalid."
}
```

Use `messages.FormatInvalidEmail("abc")` to substitute the value for `{0}`. The attribute checks the format when JsonGlot loads the file.

## ASP.NET Core Web API

**Project type** — ASP.NET Core Minimal API using `Microsoft.NET.Sdk.Web`. The host loads translations from its content root. ASP.NET Core creates a dependency injection scope for each request.

### Web API project file

The Web SDK treats JSON files as content. Add this item group to the `.csproj` to copy translations during build and publish.

```xml
<ItemGroup>
  <Content Update="Localization/**/*.json"
           CopyToOutputDirectory="PreserveNewest"
           CopyToPublishDirectory="PreserveNewest" />
</ItemGroup>
```

### Web API Program.cs

Register the contract on `builder.Services`. For multiple contracts, you can [register all message types automatically](#automatic-registration) with `builder.Services.AddJsonGlot()`. Place `UseRequestLocalization` before endpoints or middleware that resolve messages.

```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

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

### Web API request and response

Replace the base URL with your API's address if it uses a different port.

```sh
curl -i -H "Accept-Language: en-US" http://localhost:5180/examples/user-not-found
```

The endpoint returns HTTP 404.

```json
{
    "code": "UserNotFound",
    "message": "User not found."
}
```

With `Accept-Language: pt-BR`, the code stays the same and the message becomes `Usuário não encontrado.`

### What happens without Accept-Language?

Try the same request without a language header.

```sh
curl -i http://localhost:5180/examples/user-not-found
```

By default, ASP.NET Core checks the query string, the localization cookie and then the `Accept-Language` header. If none of them selects a supported culture, the middleware uses its default. JsonGlot reads the resulting `CultureInfo.CurrentUICulture`.

In the example above, `app.UseRequestLocalization("pt-BR", "en-US")` sets the **first culture** (`pt-BR`) as the default. Even when the server uses `en-US`, this request returns HTTP 404 with the following body.

```json
{
    "code": "UserNotFound",
    "message": "Usuário não encontrado."
}
```

### Use the server's UI culture as the default

To follow the server's language when the request provides no match, **replace** the `app.UseRequestLocalization("pt-BR", "en-US");` line in the Web API example with the following block.

```csharp
app.UseRequestLocalization(options =>
{
    var supportedCultures = new[] { "pt-BR", "en-US" };
    options.AddSupportedCultures(supportedCultures);
    options.AddSupportedUICultures(supportedCultures);
});
```

This leaves `DefaultRequestCulture` at its initial value. For messages, that is the server process's UI culture at startup, normally inherited from the operating system or container. The API cannot determine the language of the client's device unless the client sends that information.

| Server UI culture | Request with no language preference | Request with `Accept-Language: en-US` |
| ----------------- | ----------------------------------- | ------------------------------------- |
| `pt-BR`           | Usuário não encontrado.             | User not found.                       |
| `en-US`           | User not found.                     | User not found.                       |
| `pt-PT`           | Empty message                       | User not found.                       |

The example has no file for `pt-PT`. If the server's UI culture has no matching translation file, JsonGlot returns empty strings for that contract.

## Console

**Project type** — .NET console application using `Microsoft.NET.Sdk`, without a host. On Windows and Unix, .NET normally derives `CultureInfo.CurrentUICulture` from the user's preferences or the process locale. This example reads that value automatically.

### Console project file

JsonGlot looks under `AppContext.BaseDirectory` when there is no host. Copy the [shared files](#translation-files) to the output directory using a `None` item in the `.csproj`.

```xml
<ItemGroup>
  <None Update="Localization/**/*.json"
        CopyToOutputDirectory="PreserveNewest"
        CopyToPublishDirectory="PreserveNewest" />
</ItemGroup>
```

### Console Program.cs

Create a service collection and a scope for the command. The first lookup loads the translations.

```csharp
using System;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddJsonGlot<UserMessages>();

using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();
var messages = scope.ServiceProvider.GetRequiredService<UserMessages>();

Console.WriteLine(CultureInfo.CurrentUICulture.Name);
Console.WriteLine(messages.UserNotFound);
```

### Console output

| Current UI culture   | First line | Second line             |
| -------------------- | ---------- | ----------------------- |
| Brazilian Portuguese | `pt-BR`    | Usuário não encontrado. |
| American English     | `en-US`    | User not found.         |
| European Portuguese  | `pt-PT`    | Empty line              |

The example has no `pt-PT` file. JsonGlot looks up the exact UI culture and leaves the messages empty when it cannot find a match.

## Desktop

**Project type** — Windows Forms on Windows, targeting `net11.0-windows`. This example opens a dialog in the user's current UI language. The application creates a scope for the dialog.

### Windows Forms project file

In a Windows Forms project with `UseWindowsForms` enabled, add this item group to the `.csproj`. It places the JSON files in the `Localization` directory next to the application.

```xml
<ItemGroup>
  <None Update="Localization/**/*.json"
        CopyToOutputDirectory="PreserveNewest"
        CopyToPublishDirectory="PreserveNewest" />
</ItemGroup>
```

### Windows Forms Program.cs

Use the [shared contract and translations](#shared-files) with the Windows Forms entry point.

```csharp
using System;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();

        var services = new ServiceCollection();
        services.AddJsonGlot<UserMessages>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var messages = scope.ServiceProvider.GetRequiredService<UserMessages>();

        MessageBox.Show(messages.UserNotFound);
    }
}
```

The dialog displays `Usuário não encontrado.` for `pt-BR` or `User not found.` for `en-US`.

In a long-running desktop app, build the service provider once at startup. If the user changes the UI culture, create a new scope, resolve the resource again and refresh the affected controls. Existing labels keep their previous text until the app updates them.

## Multiple message classes

Use a separate contract for each area of the application. The following types work in all three project types alongside `UserMessages`.

```csharp
using JsonGlot;

public sealed record OrderMessages(string OrderNotFound, string OrderCancelled) : ITranslateResource;

public sealed class PaymentMessages : ITranslateResource
{
    public string PaymentRejected { get; private set; } = string.Empty;
    public string InsufficientFunds { get; private set; } = string.Empty;
}
```

### Files for all application types

Each file in `Localization` contains only the properties of its corresponding type. Use the simple type name without its namespace.

| Contract          | Portuguese                   | English                      |
| ----------------- | ---------------------------- | ---------------------------- |
| `UserMessages`    | `UserMessages.pt-BR.json`    | `UserMessages.en-US.json`    |
| `OrderMessages`   | `OrderMessages.pt-BR.json`   | `OrderMessages.en-US.json`   |
| `PaymentMessages` | `PaymentMessages.pt-BR.json` | `PaymentMessages.en-US.json` |

For example, `Localization/OrderMessages.en-US.json` contains both order messages.

```json
{
    "OrderNotFound": "Order not found.",
    "OrderCancelled": "Order cancelled."
}
```

### Automatic registration

Replace the individual `AddJsonGlot<TResource>()` calls with one call before building the service provider.

**ASP.NET Core Web API**

```csharp
builder.Services.AddJsonGlot();
```

**Console and desktop**

```csharp
services.AddJsonGlot();
```

JsonGlot discovers concrete classes and records that implement `ITranslateResource`, including internal types. It checks loaded assemblies and referenced libraries that the .NET host lists in the application directory. It skips abstract types, open generics, and value types. Each discovered contract uses the same validation, scoped lifetime, and `Localization` directory as an explicit registration.

Discovery runs at registration time. If you load a plugin later, call `AddJsonGlot()` again before building the provider. Existing unkeyed registrations are preserved. To register only selected contracts, keep the generic calls.

### ASP.NET Core Web API usage

An endpoint can receive all three contracts in the same request. Add this route before `app.Run()`.

```csharp
app.MapGet("/examples/segmented-messages", (
    UserMessages users, OrderMessages orders, PaymentMessages payments) => Results.Ok(new
{
    Culture = System.Globalization.CultureInfo.CurrentUICulture.Name,
    users.UserNotFound,
    orders.OrderNotFound,
    payments.PaymentRejected
}));
```

### Console and desktop usage

Resolve the additional types in the same scope as `UserMessages`.

```csharp
var orders = scope.ServiceProvider.GetRequiredService<OrderMessages>();
var payments = scope.ServiceProvider.GetRequiredService<PaymentMessages>();
```

### Separate directories

Register contracts that need a custom directory **before** calling `AddJsonGlot()`. For example, set `ResourcesPath` so `VehicleErrors` uses `Localization/Vehicles/en-US.json` while all other contracts use `Localization`. Separate directories also allow types with the same name in different namespaces.

```csharp
using JsonGlot;

public sealed class VehicleErrors : ITranslateResource
{
    public string VehicleNotFound { get; private set; } = string.Empty;
}
```

**ASP.NET Core Web API** — register the type before `builder.Build()`.

```csharp
builder.Services.AddJsonGlot<VehicleErrors>(options =>
    options.ResourcesPath = "Localization/Vehicles");
builder.Services.AddJsonGlot();
```

**Console and desktop** — register the type before `services.BuildServiceProvider()`.

```csharp
services.AddJsonGlot<VehicleErrors>(options =>
    options.ResourcesPath = "Localization/Vehicles");
services.AddJsonGlot();
```

## File selection and validation

JsonGlot checks the top level of each configured directory. It chooses a naming convention for each type independently.

- If any file matches `OrderMessages.<culture>.json`, JsonGlot uses only that pattern for `OrderMessages` in every culture.
- If the type has no named files, JsonGlot reads plain files such as `pt-BR.json`. Named files for other types do not affect that choice.
- File names are case-insensitive. JSON keys must match the property names exactly.

| Situation                                                   | Result                                                    |
| ----------------------------------------------------------- | --------------------------------------------------------- |
| All keys and values are valid                               | The resource contains the translated strings.             |
| Missing file, unreadable file, malformed JSON or wrong root | All messages for that type and culture are empty strings. |
| Missing, extra, duplicate or incorrectly cased key          | JsonGlot rejects the entire file.                         |
| Null, blank or non-string value                             | JsonGlot rejects the entire file.                         |
| Invalid composite format on an annotated property           | JsonGlot rejects the entire file.                         |
| Invalid C# contract or duplicate explicit registration      | Registration fails with a configuration error.            |

JsonGlot logs a warning through `ILogger` for a rejected file. Other types and cultures continue working. A missing translation stays empty, even if another language is available.

### Contract rules and lifetime

- Use a concrete class or record with at least one public string property. Use `init`, a private setter or a positional record. Every key is required. Constructors must accept empty strings.
- `[FormatArguments(1)]` checks composite format syntax and the minimum number of arguments. The highest placeholder index plus one determines that number. Repeated and reordered placeholders are valid.
- A running host loads files at startup. Without a host, the first lookup loads them. Restart the application after editing a file.
- JsonGlot reads `CultureInfo.CurrentUICulture` the first time it resolves each type in a scope. Instances are cached per culture and may be shared across scopes. Keep them immutable and avoid capturing scoped resources in singletons.
- JsonGlot uses reflection and `System.Text.Json` metadata. Native AOT and trimming have not been validated.

## Run the tests and the ASP.NET Core sample

The repository includes a Web API in `samples/JsonGlot.Api`. Run these commands from the solution root with the .NET 11 SDK.

```sh
dotnet restore
dotnet build -c Release --no-restore
dotnet run --project tests/JsonGlot.Tests -c Release --no-build
dotnet run --project samples/JsonGlot.Api -c Release --no-build
```

The test project uses xUnit v3 and Microsoft.Testing.Platform. It also supports `dotnet test -c Release`.

### Check the sample Web API

Leave the API running. From a second terminal at the solution root, run the HTTP checks.

```sh
dotnet run --file samples/TestSegmentedMessages.cs
```

The test checks the culture and all three messages for `pt-BR`, `en-US`, `es-ES` and `de-DE`. The default URL is `http://localhost:5180`. For a different port, append `-- http://localhost:5200`.

For a manual check, use `samples/JsonGlot.Api/JsonGlot.Api.http` or send this request.

```sh
curl -H "Accept-Language: en-US" http://localhost:5180/examples/segmented-messages
```

The Web API returns HTTP 200 with this body.

```json
{
    "culture": "en-US",
    "userNotFound": "User not found.",
    "orderNotFound": "Order not found.",
    "paymentRejected": "Payment declined."
}
```

To test isolation, remove `OrderCancelled` from the sample's `Localization/OrderMessages.en-US.json` and restart the API. Repeat the request. Only `orderNotFound` becomes empty. Restore the key and restart the API before rerunning the automated check.
