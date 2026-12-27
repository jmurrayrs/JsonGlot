using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace JsonGlot.Internal;

/// <summary>Builds the JSON contract once, including private setters and required keys.</summary>
internal sealed class ResourceContract<TResource> where TResource : class, ITranslateResource
{
    private readonly JsonTypeInfo<TResource> _typeInfo;
    private readonly (JsonPropertyInfo Property, int? ArgumentCount)[] _messages;

    public ResourceContract()
    {
        if (typeof(TResource).IsAbstract)
        {
            throw ContractError("A concrete class or record is required.");
        }

        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(ConfigureContract);

        var options = new JsonSerializerOptions(JsonSerializerDefaults.Strict)
        {
            TypeInfoResolver = resolver
        };
        options.MakeReadOnly();

        _typeInfo = (JsonTypeInfo<TResource>)options.GetTypeInfo(typeof(TResource));
        _messages = _typeInfo.Properties.Select(property => (
            property,
            (property.AttributeProvider as PropertyInfo)?.GetCustomAttribute<FormatArgumentsAttribute>()?.Count
        )).ToArray();

        // Use the same binding for empty objects, including records with positional constructors.
        var empty = _messages.ToDictionary(item => item.Property.Name, _ => string.Empty);
        Empty = JsonSerializer.Deserialize(JsonSerializer.SerializeToUtf8Bytes(empty), _typeInfo)
            ?? throw ContractError("The contract must accept empty strings.");
    }

    public TResource Empty { get; }

    public TResource Read(Stream stream)
    {
        var resource = JsonSerializer.Deserialize(stream, _typeInfo)
            ?? throw new JsonException("A JSON object was expected.");

        foreach (var (property, argumentCount) in _messages)
        {
            var text = (string?)property.Get!(resource);
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new JsonException($"'{property.Name}' must contain a nonblank message.");
            }

            if (argumentCount.HasValue)
            {
                ValidateFormat(property.Name, text, argumentCount.Value);
            }
        }

        return resource;
    }

    private static void ConfigureContract(JsonTypeInfo type)
    {
        if (type.Type != typeof(TResource))
        {
            return;
        }

        if (type.Kind != JsonTypeInfoKind.Object || type.Properties.Count == 0)
        {
            throw ContractError("At least one public string property is required.");
        }

        foreach (var property in type.Properties)
        {
            if (property.AttributeProvider is not PropertyInfo member ||
                property.PropertyType != typeof(string) ||
                member.GetMethod?.IsPublic != true ||
                property.Get is null ||
                property.Name != member.Name ||
                !HasSupportedSetter(member))
            {
                throw ContractError(
                    $"'{property.Name}' must be a public string property with init or a private setter, " +
                    "mapped by its original name.");
            }

            // The default resolver skips private setters unless [JsonInclude] is present.
            property.Set ??= member.SetValue;
            property.IsRequired = true;
        }
    }

    private static bool HasSupportedSetter(PropertyInfo member)
    {
        var setter = member.SetMethod;
        return setter is not null && (setter.IsPrivate ||
            setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit)));
    }

    private static void ValidateFormat(string name, string text, int expected)
    {
        try
        {
            if (CompositeFormat.Parse(text).MinimumArgumentCount != expected)
            {
                throw new JsonException($"'{name}' must require {expected} format argument(s).");
            }
        }
        catch (FormatException exception)
        {
            throw new JsonException($"'{name}' is not a valid composite format string.", exception);
        }
    }

    private static InvalidOperationException ContractError(string message)
    {
        return new InvalidOperationException($"Invalid translation contract '{typeof(TResource).FullName}'. {message}");
    }
}
