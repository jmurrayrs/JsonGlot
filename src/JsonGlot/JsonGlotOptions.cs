namespace JsonGlot;

/// <summary>Configures the source of translations for one resource type.</summary>
public sealed class JsonGlotOptions
{
    /// <summary>
    /// Gets or sets the directory containing translations for this type.
    /// If any files match TypeName.culture.json, only those files are used for the type.
    /// Otherwise the catalog reads culture.json files, such as pt-BR.json.
    /// Relative paths are resolved from the host's content root. Defaults to Localization.
    /// </summary>
    public string ResourcesPath { get; set; } = "Localization";
}
