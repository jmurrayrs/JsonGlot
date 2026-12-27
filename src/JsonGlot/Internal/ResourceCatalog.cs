using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace JsonGlot.Internal;

/// <summary>Holds one immutable snapshot per contract, keyed by UI culture name.</summary>
internal sealed class ResourceCatalog<TResource> : IHostedService where TResource : class, ITranslateResource
{
    private readonly string _directory;
    private readonly ResourceContract<TResource> _contract;
    private readonly ILogger _logger;
    private readonly Lazy<FrozenDictionary<string, TResource>> _resources;
    private readonly ConcurrentDictionary<string, byte> _missing = new(StringComparer.OrdinalIgnoreCase);

    public ResourceCatalog(string directory, ResourceContract<TResource> contract, ILogger logger)
    {
        _directory = directory;
        _contract = contract;
        _logger = logger;
        _resources = new Lazy<FrozenDictionary<string, TResource>>(Load);
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = _resources.Value;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public TResource Resolve(CultureInfo culture)
    {
        if (_resources.Value.TryGetValue(culture.Name, out var resource))
        {
            return resource;
        }

        if (_missing.TryAdd(culture.Name, 0))
        {
            _logger.LogWarning(
                "No translations for {Resource} and UI culture '{Culture}' in {Directory}. Using empty messages.",
                typeof(TResource).FullName, culture.Name, _directory);
        }

        return _contract.Empty;
    }

    private FrozenDictionary<string, TResource> Load()
    {
        var result = new Dictionary<string, TResource>(StringComparer.OrdinalIgnoreCase);

        try
        {
            foreach (var (file, culture) in SelectFiles())
            {
                if (result.ContainsKey(culture))
                {
                    result[culture] = _contract.Empty;
                    _logger.LogWarning(
                        "Multiple files for {Resource} and culture {Culture} in {Directory}. Using empty messages.",
                        typeof(TResource).FullName, culture, _directory);
                    continue;
                }

                result.Add(culture, ReadFile(file, culture));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "Cannot enumerate translations for {Resource} in {Directory}.",
                typeof(TResource).FullName, _directory);
        }

        return result.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    private List<(string File, string Culture)> SelectFiles()
    {
        var prefix = typeof(TResource).Name + ".";
        var named = new List<(string File, string Culture)>();
        var plain = new List<(string File, string Culture)>();

        // Only local filenames are used. No request value is interpolated into a path.
        foreach (var file in Directory.EnumerateFiles(_directory, "*", SearchOption.TopDirectoryOnly))
        {
            if (!Path.GetExtension(file).Equals(".json", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var name = Path.GetFileNameWithoutExtension(file);
            var matchesType = name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
            var culture = matchesType ? name[prefix.Length..] : name;

            // A remaining dot identifies another contract or a malformed filename.
            if (string.IsNullOrWhiteSpace(culture) || culture.Contains('.'))
            {
                continue;
            }

            (matchesType ? named : plain).Add((file, culture));
        }

        // Select one convention per type, so a missing translation cannot borrow a plain file.
        return named.Count > 0 ? named : plain;
    }

    private TResource ReadFile(string file, string culture)
    {
        try
        {
            using var stream = File.OpenRead(file);
            return _contract.Read(stream);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            _logger.LogWarning(exception,
                "Cannot load {Resource} for {Culture} from {File}. Using empty messages.",
                typeof(TResource).FullName, culture, file);
            return _contract.Empty;
        }
    }
}
