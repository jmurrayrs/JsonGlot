using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace JsonGlot.Internal;

internal static class ResourceDiscovery
{
    public static IEnumerable<Type> FindContracts()
    {
        return CandidateAssemblies().SelectMany(GetLoadableTypes)
            .Where(type => type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters &&
                           typeof(ITranslateResource).IsAssignableFrom(type));
    }

    private static IEnumerable<Assembly> CandidateAssemblies()
    {
        var loaded = AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => !assembly.IsDynamic)
            .ToLookup(assembly => assembly.GetName().Name!, StringComparer.OrdinalIgnoreCase);

        // A contract can inherit the marker from a base class in another library.
        // Follow references back from JsonGlot so we only reflect over potential consumers.
        var dependents = References(loaded).ToLookup(edge => edge.Dependency, edge => edge.Name,
            StringComparer.OrdinalIgnoreCase);
        var pending = new Queue<string>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        pending.Enqueue(typeof(ITranslateResource).Assembly.GetName().Name!);

        while (pending.TryDequeue(out var name))
        {
            if (!visited.Add(name))
            {
                continue;
            }

            foreach (var dependent in dependents[name])
            {
                pending.Enqueue(dependent);
            }

            if (!loaded.Contains(name))
            {
                yield return Assembly.Load(new AssemblyName(name));
                continue;
            }

            foreach (var assembly in loaded[name])
            {
                yield return assembly;
            }
        }
    }

    private static IEnumerable<(string Dependency, string Name)> References(ILookup<string, Assembly> loaded)
    {
        foreach (var group in loaded)
        {
            foreach (var reference in group.SelectMany(assembly => assembly.GetReferencedAssemblies()))
            {
                yield return (reference.Name!, group.Key);
            }
        }

        // The runtime loads project references lazily. Read only metadata for application
        // dependencies known to the host, without probing the directory for arbitrary DLLs.
        if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is not string paths)
        {
            yield break;
        }

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        foreach (var path in paths.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            if (loaded.Contains(name) || !path.StartsWith(AppContext.BaseDirectory, comparison))
            {
                continue;
            }

            foreach (var dependency in ReadReferences(path))
            {
                yield return (dependency, name);
            }
        }
    }

    private static string[] ReadReferences(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var reader = new PEReader(stream);
            var metadata = reader.GetMetadataReader();
            return metadata.AssemblyReferences
                .Select(handle => metadata.GetString(metadata.GetAssemblyReference(handle).Name))
                .ToArray();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or BadImageFormatException)
        {
            // A missing or unreadable optional dependency must not block other contracts.
            return [];
        }
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            // Keep the valid contracts if an unrelated type lacks an optional dependency.
            return exception.Types.OfType<Type>();
        }
    }
}
