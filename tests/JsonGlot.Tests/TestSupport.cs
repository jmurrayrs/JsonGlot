using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JsonGlot.Tests;

internal sealed record AccountTexts : ITranslateResource
{
    // Even without the C# required keyword, every JSON key is mandatory.
    public string Missing { get; init; } = "Default must never leak";

    [FormatArguments(1)]
    public required string Invalid { get; init; }
}

internal sealed class FleetErrors : ITranslateResource
{
    public string Missing { get; private set; } = "Default must never leak";
}

internal sealed record OrderLabels(string Title) : ITranslateResource;

internal sealed class ResourceFiles : IDisposable
{
    public const string Portuguese = """{"Missing":"Não encontrado.","Invalid":"Inválido: {0}."}""";
    public const string English = """{"Missing":"Not found.","Invalid":"Invalid: {0}."}""";

    public string Root { get; } = Directory.CreateTempSubdirectory("jsonglot-").FullName;

    public string Write(string name, string json)
    {
        var file = Path.Combine(Root, "Localization", name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, json);
        return file;
    }

    public ServiceProvider CreateProvider<TResource>(WarningLog? log = null)
        where TResource : class, ITranslateResource
    {
        var services = new ServiceCollection();
        if (log is not null)
        {
            services.AddLogging(builder => builder.AddProvider(log));
        }

        services.AddJsonGlot<TResource>(settings =>
            settings.ResourcesPath = Path.Combine(Root, "Localization"));

        return services.BuildServiceProvider(validateScopes: true);
    }

    public static TResource Resolve<TResource>(IServiceProvider services, string culture)
        where TResource : class, ITranslateResource
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            using var scope = services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<TResource>();
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}

internal sealed class WarningLog : ILoggerProvider, ILogger
{
    public ConcurrentQueue<string> Messages { get; } = new();

    public ILogger CreateLogger(string categoryName) => this;
    public bool IsEnabled(LogLevel level) => level == LogLevel.Warning;
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public void Log<TState>(LogLevel level, EventId id, TState state,
        Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (IsEnabled(level))
        {
            Messages.Enqueue(formatter(state, exception));
        }
    }

    public void Dispose() { }
}
