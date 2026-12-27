namespace JsonGlot;

/// <summary>
/// Marks a class or record as a typed collection of localized messages.
/// Each public instance property identifies a case-sensitive key in the JSON file.
/// </summary>
/// <remarks>
/// Use string properties with an init accessor or private setter. Keep the
/// resource immutable after creation, since requests can share an instance.
/// </remarks>
public interface ITranslateResource
{
}
