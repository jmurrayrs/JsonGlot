using JsonGlot;

namespace JsonGlot.Api.Resources;

/// <summary>Demonstrates a second resource type with private setters.</summary>
public sealed class VehicleErrors : ITranslateResource
{
    /// <summary>Describes a missing vehicle.</summary>
    public string VehicleNotFound { get; private set; } = string.Empty;
}
