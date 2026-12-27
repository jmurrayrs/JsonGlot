using static JsonGlot.Tests.ResourceFiles;

namespace JsonGlot.Tests;

public sealed class ResourceFileConventionTests
{
    [Fact]
    public void UsesTheExactTypeNameAndIgnoresOtherContractsBeforeReadingJson()
    {
        using var files = new ResourceFiles();
        files.Write("AccountTexts.pt-BR.json", Portuguese);
        files.Write("AccountTextsExtra.pt-BR.json", "{");
        files.Write("FleetErrors.pt-BR.json", """{"Missing":"Veículo ausente."}""");
        files.Write("Archive/AccountTexts.pt-BR.json", "{");
        using var log = new WarningLog();
        using var services = files.CreateProvider<AccountTexts>(log);

        var account = Resolve<AccountTexts>(services, "pt-BR");

        Assert.Equal("Não encontrado.", account.Missing);
        Assert.Equal("Inválido: {0}.", account.Invalid);
        Assert.Empty(log.Messages);
    }

    [Fact]
    public void MatchesTypeCultureAndExtensionWithoutCaseSensitivity()
    {
        using var files = new ResourceFiles();
        files.Write("orderlabels.PT-br.JSON", """{"Title":"Pedidos"}""");
        using var services = files.CreateProvider<OrderLabels>();

        Assert.Equal("Pedidos", Resolve<OrderLabels>(services, "pt-BR").Title);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NamedFilesTakePrecedenceRegardlessOfCreationOrder(bool namedFirst)
    {
        using var files = new ResourceFiles();
        var names = new[] { "OrderLabels.en-US.json", "en-US.json" };
        foreach (var name in namedFirst ? names : names.Reverse())
        {
            files.Write(name, name == "en-US.json" ? """{"Title":"Generic"}""" : """{"Title":"Orders"}""");
        }

        using var services = files.CreateProvider<OrderLabels>();
        Assert.Equal("Orders", Resolve<OrderLabels>(services, "en-US").Title);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{")]
    [InlineData("""{"Missing":"Incomplete"}""")]
    public void MissingOrRejectedNamedFileNeverBorrowsMessagesFromAPlainFile(string? english)
    {
        using var files = new ResourceFiles();
        files.Write("AccountTexts.pt-BR.json", Portuguese);
        files.Write("en-US.json", English);
        if (english is not null)
        {
            files.Write("AccountTexts.en-US.json", english);
        }

        using var log = new WarningLog();
        using var services = files.CreateProvider<AccountTexts>(log);

        var account = Resolve<AccountTexts>(services, "en-US");

        Assert.Empty(account.Missing);
        Assert.Empty(account.Invalid);
        Assert.Equal("Não encontrado.", Resolve<AccountTexts>(services, "pt-BR").Missing);
        Assert.Contains("en-US", Assert.Single(log.Messages));
    }

    [Fact]
    public void PlainFilesStillWorkAlongsideNamedFilesForOtherTypes()
    {
        using var files = new ResourceFiles();
        files.Write("en-US.json", English);
        files.Write("FleetErrors.en-US.json", """{"Missing":"Vehicle missing."}""");
        using var log = new WarningLog();
        using var accounts = files.CreateProvider<AccountTexts>(log);
        using var fleet = files.CreateProvider<FleetErrors>(log);

        Assert.Equal("Not found.", Resolve<AccountTexts>(accounts, "en-US").Missing);
        Assert.Equal("Vehicle missing.", Resolve<FleetErrors>(fleet, "en-US").Missing);
        Assert.Empty(log.Messages);
    }

    [Fact]
    public void InvalidFilenamesCannotSwitchAContractToNamedFiles()
    {
        using var files = new ResourceFiles();
        files.Write("en-US.json", English);
        files.Write("AccountTexts..json", "{");
        files.Write("AccountTexts.en-US.backup.json", "{");
        files.Write("AccountTexts.en-US.txt", "{");
        using var log = new WarningLog();
        using var services = files.CreateProvider<AccountTexts>(log);

        Assert.Equal("Not found.", Resolve<AccountTexts>(services, "en-US").Missing);
        Assert.Empty(log.Messages);
    }
}
