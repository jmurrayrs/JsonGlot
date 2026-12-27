using System.Globalization;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static JsonGlot.Tests.ResourceFiles;

namespace JsonGlot.Tests;

public sealed class RequestLocalizationTests
{
    [Fact]
    public async Task SameDirectoryKeepsIdenticalKeysAndInvalidFilesIsolatedByTypeAndCulture()
    {
        using var files = new ResourceFiles();
        files.Write("AccountTexts.pt-BR.json", Portuguese);
        files.Write("AccountTexts.en-US.json", """{"Missing":"Incomplete"}""");
        files.Write("FleetErrors.pt-BR.json", """{"Missing":"Veículo ausente."}""");
        files.Write("FleetErrors.en-US.json", """{"Missing":"Vehicle missing."}""");
        using var log = new WarningLog();
        await using var app = await StartAppAsync(files, log, sharedDirectory: true);
        using var client = app.GetTestClient();

        Assert.Contains("AccountTexts.en-US.json", Assert.Single(log.Messages));
        var portuguese = await GetMessagesAsync(client, "pt-BR");
        var english = await GetMessagesAsync(client, "en-US");

        Assert.Equal(new Response("pt-BR", "Não encontrado.", "Veículo ausente."), portuguese);
        Assert.Equal(new Response("en-US", string.Empty, "Vehicle missing."), english);
        Assert.Single(log.Messages);
    }

    [Theory]
    [InlineData("pt-BR", "pt-BR", "Não encontrado.", "Veículo ausente.")]
    [InlineData("en-US", "en-US", "Not found.", "Vehicle missing.")]
    [InlineData("de-DE", "pt-BR", "Não encontrado.", "Veículo ausente.")]
    [InlineData(null, "pt-BR", "Não encontrado.", "Veículo ausente.")]
    [InlineData("pt-BR;q=0.3, en-US;q=0.9", "en-US", "Not found.", "Vehicle missing.")]
    public async Task UsesTheCultureChosenByAspNetCore(
        string? header, string culture, string account, string fleet)
    {
        using var files = CreateFiles();
        await using var app = await StartAppAsync(files);
        using var client = app.GetTestClient();

        var result = await GetMessagesAsync(client, header);

        Assert.Equal(new Response(culture, account, fleet), result);
    }

    [Fact]
    public async Task UsesUICultureWhenFormattingCultureIsDifferent()
    {
        using var files = CreateFiles();
        await using var app = await StartAppAsync(files);
        using var client = app.GetTestClient();

        var result = await GetMessagesAsync(client, "pt-BR", "/?culture=pt-BR&ui-culture=en-US");

        Assert.Equal("en-US", result.Culture);
        Assert.Equal("Not found.", result.Account);
    }

    [Fact]
    public async Task ParallelRequestsDoNotLeakMessagesToAnotherCulture()
    {
        using var files = CreateFiles();
        await using var app = await StartAppAsync(files);
        using var client = app.GetTestClient();

        await Task.WhenAll(Enumerable.Range(0, 100).Select(async index =>
        {
            var expected = index % 2 == 0
                ? new Response("pt-BR", "Não encontrado.", "Veículo ausente.")
                : new Response("en-US", "Not found.", "Vehicle missing.");

            var result = await GetMessagesAsync(client, expected.Culture);

            Assert.Equal(expected, result);
        }));
    }

    [Fact]
    public async Task InvalidResourceLogsAtStartupAndDoesNotAffectOtherContractsOrCultures()
    {
        using var files = CreateFiles();
        files.Write("en-US.json", """{"Missing":"Partial data"}""");
        using var log = new WarningLog();
        await using var app = await StartAppAsync(files, log);
        using var client = app.GetTestClient();

        Assert.Contains(log.Messages, message => message.Contains("en-US.json", StringComparison.Ordinal));
        var english = await GetMessagesAsync(client, "en-US");
        var portuguese = await GetMessagesAsync(client, "pt-BR");

        Assert.Equal(new Response("en-US", string.Empty, "Vehicle missing."), english);
        Assert.Equal(new Response("pt-BR", "Não encontrado.", "Veículo ausente."), portuguese);
    }

    [Fact]
    public async Task LoadsBothContractsBeforeTheFirstRequest()
    {
        using var files = CreateFiles();
        await using var app = await StartAppAsync(files);
        Directory.Delete(Path.Combine(files.Root, "Localization"), recursive: true);
        using var client = app.GetTestClient();

        var result = await GetMessagesAsync(client, "en-US");

        Assert.Equal(new Response("en-US", "Not found.", "Vehicle missing."), result);
    }

    [Fact]
    public async Task ConfiguredCultureWithMissingFileGetsEmptyMessages()
    {
        using var files = CreateFiles();
        File.Delete(Path.Combine(files.Root, "Localization", "Fleet", "en-US.json"));
        await using var app = await StartAppAsync(files);
        using var client = app.GetTestClient();

        var result = await GetMessagesAsync(client, "en-US");

        Assert.Equal(new Response("en-US", "Not found.", string.Empty), result);
    }

    private static ResourceFiles CreateFiles()
    {
        var files = new ResourceFiles();
        files.Write("pt-BR.json", Portuguese);
        files.Write("en-US.json", English);
        files.Write("Fleet/pt-BR.json", """{"Missing":"Veículo ausente."}""");
        files.Write("Fleet/en-US.json", """{"Missing":"Vehicle missing."}""");
        return files;
    }

    private static async Task<WebApplication> StartAppAsync(
        ResourceFiles files, WarningLog? log = null, bool sharedDirectory = false)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = files.Root });
        builder.Logging.ClearProviders();
        if (log is not null)
        {
            builder.Logging.AddProvider(log);
        }

        builder.WebHost.UseTestServer();
        builder.Services.AddJsonGlot<AccountTexts>();
        if (sharedDirectory)
        {
            builder.Services.AddJsonGlot<FleetErrors>();
        }
        else
        {
            builder.Services.AddJsonGlot<FleetErrors>(options => options.ResourcesPath = "Localization/Fleet");
        }

        var app = builder.Build();
        app.UseRequestLocalization("pt-BR", "en-US");
        app.MapGet("/", async (AccountTexts account, FleetErrors fleet) =>
        {
            await Task.Yield();
            return new Response(CultureInfo.CurrentUICulture.Name, account.Missing, fleet.Missing);
        });
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static async Task<Response> GetMessagesAsync(HttpClient client, string? header, string path = "/")
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (header is not null)
        {
            request.Headers.AcceptLanguage.ParseAdd(header);
        }

        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Response>(cancellationToken)
            ?? throw new InvalidDataException("The endpoint returned no messages.");
    }

    private sealed record Response(string Culture, string Account, string Fleet);
}
