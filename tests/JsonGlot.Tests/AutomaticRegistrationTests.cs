using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static JsonGlot.Tests.ResourceFiles;

namespace JsonGlot.Tests;

public sealed class AutomaticRegistrationTests
{
    [Fact]
    public void DiscoversAReferencedLibraryWithoutAnExplicitTypeReference()
    {
        var services = new ServiceCollection().AddJsonGlot();

        // A typeof expression would load the assembly before discovery.
        var descriptor = Assert.Single(services,
            item => item.ServiceType.FullName == "JsonGlot.TestContracts.InvoiceMessages");
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var messages = scope.ServiceProvider.GetRequiredService(descriptor.ServiceType);
        Assert.IsAssignableFrom<ITranslateResource>(messages);
    }

    [Fact]
    public void DiscoversConcreteContractsOnceAndReturnsTheServiceCollection()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddJsonGlot());
        var count = services.Count;
        services.AddJsonGlot();

        Assert.Equal(count, services.Count);
        foreach (var type in new[] { typeof(AccountTexts), typeof(FleetErrors), typeof(OrderLabels) })
        {
            var descriptor = Assert.Single(services, item => item.ServiceType == type);
            Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
        }

        Assert.DoesNotContain(services, item => item.ServiceType == typeof(ITranslateResource) ||
            item.ServiceType == typeof(AbstractMessages) || item.ServiceType == typeof(OpenMessages<>) ||
            item.ServiceType == typeof(ValueMessages) || item.ServiceType == typeof(Unrelated));
    }

    [Fact]
    public async Task LoadsClassesAndRecordsAtStartupAndPreservesAnExplicitDirectory()
    {
        using var files = new ResourceFiles();
        files.Write("AccountTexts.en-US.json", English);
        files.Write("AccountTexts.pt-BR.json", Portuguese);
        files.Write("FleetErrors.en-US.json", """{"Missing":"Wrong directory"}""");
        files.Write("Fleet/en-US.json", """{"Missing":"Vehicle missing."}""");
        files.Write("OrderLabels.en-US.json", """{"Title":"Orders"}""");

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ContentRootPath = files.Root,
            DisableDefaults = true
        });
        builder.Services.AddJsonGlot<FleetErrors>(options => options.ResourcesPath = "Localization/Fleet");
        builder.Services.AddJsonGlot();
        using var host = builder.Build();
        await host.StartAsync(TestContext.Current.CancellationToken);
        Directory.Delete(Path.Combine(files.Root, "Localization"), recursive: true);

        Assert.Equal("Not found.", Resolve<AccountTexts>(host.Services, "en-US").Missing);
        Assert.Equal("Não encontrado.", Resolve<AccountTexts>(host.Services, "pt-BR").Missing);
        Assert.Equal("Vehicle missing.", Resolve<FleetErrors>(host.Services, "en-US").Missing);
        Assert.Equal("Orders", Resolve<OrderLabels>(host.Services, "en-US").Title);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public void RespectsExistingRegistrationsAndKeepsKeyedServicesIndependent()
    {
        var services = new ServiceCollection();
        var existing = new OrderLabels("Custom");
        services.AddSingleton(existing);
        services.AddKeyedSingleton("custom", new FleetErrors());

        services.AddJsonGlot();

        Assert.Same(existing, Assert.Single(services, d => d.ServiceType == typeof(OrderLabels)).ImplementationInstance);
        Assert.Single(services, d => d.ServiceType == typeof(FleetErrors) && d.IsKeyedService);
        Assert.Single(services, d => d.ServiceType == typeof(FleetErrors) && !d.IsKeyedService);
    }

    [Fact]
    public void RejectsNullServiceCollection()
    {
        Assert.Throws<ArgumentNullException>(() => JsonGlotServiceCollectionExtensions.AddJsonGlot(null!));
    }

    private abstract class AbstractMessages : ITranslateResource { }
    private sealed record OpenMessages<T>(string Message) : ITranslateResource;
    private readonly record struct ValueMessages(string Message) : ITranslateResource;
    private sealed record Unrelated(string Message);
}
