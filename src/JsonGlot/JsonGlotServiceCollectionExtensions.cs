using System.Globalization;
using JsonGlot;
using JsonGlot.Internal;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers strongly typed JSON resources in the dependency injection container.</summary>
public static class JsonGlotServiceCollectionExtensions
{
    /// <summary>
    /// Loads one resource type at host startup and resolves it in the current UI
    /// culture on the first request for that type within each service scope.
    /// </summary>
    /// <remarks>
    /// Register each type once. Use files such as UserMessages.en-US.json and
    /// OrderMessages.en-US.json to keep multiple contracts in the same directory.
    /// </remarks>
    /// <typeparam name="TResource">A concrete class or record implementing <see cref="ITranslateResource"/>.</typeparam>
    /// <param name="services">The application's service collection.</param>
    /// <param name="configure">An optional callback to select the resource directory.</param>
    /// <returns>The supplied service collection.</returns>
    /// <exception cref="InvalidOperationException">The contract is invalid or already registered.</exception>
    public static IServiceCollection AddJsonGlot<TResource>(
        this IServiceCollection services,
        Action<JsonGlotOptions>? configure = null)
        where TResource : class, ITranslateResource
    {
        ArgumentNullException.ThrowIfNull(services);

        if (services.Any(descriptor => !descriptor.IsKeyedService && descriptor.ServiceType == typeof(TResource)))
        {
            throw new InvalidOperationException(
                $"The resource type '{typeof(TResource).FullName}' has already been registered.");
        }

        var options = new JsonGlotOptions();
        configure?.Invoke(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ResourcesPath);

        var path = options.ResourcesPath;
        var contract = new ResourceContract<TResource>();

        services.AddLogging();
        services.AddSingleton(provider =>
        {
            var root = provider.GetService<IHostEnvironment>()?.ContentRootPath ?? AppContext.BaseDirectory;
            var logger = provider.GetRequiredService<ILogger<ResourceCatalog<TResource>>>();
            return new ResourceCatalog<TResource>(Path.GetFullPath(path, root), contract, logger);
        });

        services.AddHostedService(provider => provider.GetRequiredService<ResourceCatalog<TResource>>());
        services.AddScoped(provider =>
            provider.GetRequiredService<ResourceCatalog<TResource>>().Resolve(CultureInfo.CurrentUICulture));

        return services;
    }
}
