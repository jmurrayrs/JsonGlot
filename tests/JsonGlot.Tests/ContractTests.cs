using Microsoft.Extensions.DependencyInjection;
using static JsonGlot.Tests.ResourceFiles;

namespace JsonGlot.Tests;

public sealed class ContractTests
{
    [Fact]
    public void MatchesKeysByNameRegardlessOfOrderAndPreservesUnicode()
    {
        using var files = new ResourceFiles();
        files.Write("pt-BR.json", """{"Invalid":"Valor {0} inválido.","Missing":"Usuário não encontrado."}""");
        using var services = files.CreateProvider<AccountTexts>();

        var messages = Resolve<AccountTexts>(services, "pt-BR");

        Assert.Equal("Usuário não encontrado.", messages.Missing);
        Assert.Equal("Valor 42 inválido.", string.Format(messages.Invalid, 42));
    }

    [Fact]
    public void SupportsPrivateSetterWithoutJsonAttributes()
    {
        using var files = new ResourceFiles();
        files.Write("pt-BR.json", """{"Missing":"Veículo não encontrado."}""");
        using var services = files.CreateProvider<FleetErrors>();

        Assert.Equal("Veículo não encontrado.", Resolve<FleetErrors>(services, "pt-BR").Missing);
        Assert.Equal(string.Empty, Resolve<FleetErrors>(services, "en-US").Missing);
    }

    [Fact]
    public void SupportsPositionalRecordsIncludingEmptyFallback()
    {
        using var files = new ResourceFiles();
        files.Write("en-US.json", """{"Title":"Orders"}""");
        files.Write("pt-BR.json", "{}");
        using var services = files.CreateProvider<OrderLabels>();

        Assert.Equal("Orders", Resolve<OrderLabels>(services, "en-US").Title);
        Assert.Equal(string.Empty, Resolve<OrderLabels>(services, "pt-BR").Title);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("""{"Invalid":"Bad {0}"}""")]
    [InlineData("""{"Missing":"Missing"}""")]
    [InlineData("""{"Missing":"A","Invalid":"Bad {0}","Extra":"Extra"}""")]
    [InlineData("""{"missing":"A","Invalid":"Bad {0}"}""")]
    [InlineData("""{"Missing":"A","Missing":"B","Invalid":"Bad {0}"}""")]
    [InlineData("""{"Missing":null,"Invalid":"Bad {0}"}""")]
    [InlineData("""{"Missing":"","Invalid":"Bad {0}"}""")]
    [InlineData("""{"Missing":"   ","Invalid":"Bad {0}"}""")]
    [InlineData("""{"Missing":false,"Invalid":"Bad {0}"}""")]
    [InlineData("""{"Missing":42,"Invalid":"Bad {0}"}""")]
    [InlineData("""{"Missing":{"Key":"A"},"Invalid":"Bad {0}"}""")]
    [InlineData("""{"Missing":"A","Invalid":"No placeholder"}""")]
    [InlineData("""{"Missing":"A","Invalid":"Bad {1}"}""")]
    [InlineData("""{"Missing":"A","Invalid":"Bad {0"}""")]
    [InlineData("""{"Missing":"A","Invalid":"Literal {{0}}"}""")]
    public void InvalidFileEmptiesTheEntireResourceForThatCultureOnly(string json)
    {
        using var files = new ResourceFiles();
        files.Write("en-US.json", json);
        files.Write("pt-BR.json", Portuguese);
        using var log = new WarningLog();
        using var services = files.CreateProvider<AccountTexts>(log);

        var broken = Resolve<AccountTexts>(services, "en-US");
        var good = Resolve<AccountTexts>(services, "pt-BR");

        Assert.Equal(string.Empty, broken.Missing);
        Assert.Equal(string.Empty, broken.Invalid);
        Assert.Equal("Não encontrado.", good.Missing);
        Assert.Equal("Inválido: {0}.", good.Invalid);
        Assert.Contains("en-US.json", Assert.Single(log.Messages));
    }

    [Fact]
    public void AllowsRepeatedPlaceholdersAndEscapedBraces()
    {
        using var files = new ResourceFiles();
        files.Write("en-US.json", """{"Missing":"Missing","Invalid":"{{{0}}} = {0}"}""");
        using var services = files.CreateProvider<AccountTexts>();

        var text = Resolve<AccountTexts>(services, "en-US").Invalid;
        Assert.Equal("{42} = 42", string.Format(text, 42));
    }

    [Fact]
    public void MissingDirectoryDoesNotThrow()
    {
        using var files = new ResourceFiles();
        using var services = files.CreateProvider<AccountTexts>();
        var result = Resolve<AccountTexts>(services, "pt-BR");
        Assert.Equal(string.Empty, result.Missing);
        Assert.Equal(string.Empty, result.Invalid);
    }

    [Fact]
    public void MissingCultureReturnsEmptyAndWarnsOnlyOnce()
    {
        using var files = new ResourceFiles();
        files.Write("pt-BR.json", Portuguese);
        using var log = new WarningLog();
        using var services = files.CreateProvider<AccountTexts>(log);

        for (var i = 0; i < 5; i++)
        {
            Assert.Empty(Resolve<AccountTexts>(services, "en-US").Missing);
        }

        Assert.Contains("en-US", Assert.Single(log.Messages));
    }

    [Fact]
    public void CultureFilenamesAreCaseInsensitive()
    {
        using var files = new ResourceFiles();
        files.Write("pt-br.JSON", Portuguese);
        using var services = files.CreateProvider<AccountTexts>();
        Assert.Equal("Não encontrado.", Resolve<AccountTexts>(services, "pt-BR").Missing);
    }

    [Fact]
    public void CachesTheSnapshotAfterFirstResolutionEvenWithoutAHost()
    {
        using var files = new ResourceFiles();
        var file = files.Write("pt-BR.json", Portuguese);
        using var services = files.CreateProvider<AccountTexts>();

        var first = Resolve<AccountTexts>(services, "pt-BR");
        File.Delete(file);
        var second = Resolve<AccountTexts>(services, "pt-BR");

        Assert.Same(first, second);
        Assert.Equal("Não encontrado.", second.Missing);
    }

    [Fact]
    public void RegisteringTheSameResourceTwiceIsAConfigurationError()
    {
        var services = new ServiceCollection();
        services.AddJsonGlot<AccountTexts>();
        Assert.Throws<InvalidOperationException>(() => services.AddJsonGlot<AccountTexts>());
    }

    [Fact]
    public void RejectsTypesWithoutSupportedPropertiesDuringRegistration()
    {
        var services = new ServiceCollection();
        Assert.Throws<InvalidOperationException>(() => services.AddJsonGlot<NoProperties<int>>());
        Assert.Throws<InvalidOperationException>(() => services.AddJsonGlot<NonString<int>>());
        Assert.Throws<InvalidOperationException>(() => services.AddJsonGlot<Mutable<string>>());
    }

    [Fact]
    public void ResourceRegistrationRequiresTheMarkerInterface()
    {
        var registration = Assert.Single(typeof(JsonGlotServiceCollectionExtensions).GetMethods(),
            method => method.Name == nameof(JsonGlotServiceCollectionExtensions.AddJsonGlot) &&
                      method.IsGenericMethodDefinition);
        var typeParameter = Assert.Single(registration.GetGenericArguments());
        Assert.Contains(typeof(ITranslateResource), typeParameter.GetGenericParameterConstraints());
    }

    [Fact]
    public void UsesAScopedConcreteRegistrationForEachResource()
    {
        var services = new ServiceCollection();
        services.AddJsonGlot<AccountTexts>();
        services.AddJsonGlot<FleetErrors>();
        Assert.Contains(services, d => d.ServiceType == typeof(AccountTexts) && d.Lifetime == ServiceLifetime.Scoped);
        Assert.Contains(services, d => d.ServiceType == typeof(FleetErrors) && d.Lifetime == ServiceLifetime.Scoped);
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(ITranslateResource));
    }

    // Keep intentionally invalid contracts open until the test explicitly closes them.
    private sealed class NoProperties<T> : ITranslateResource { }
    private sealed record NonString<T>(T Value) : ITranslateResource;

    private sealed class Mutable<T> : ITranslateResource
    {
        public required T Message { get; set; }
    }
}
