namespace JsonGlot;

/// <summary>Configures the source of translations for one resource type.</summary>
public sealed class JsonGlotOptions
{
    /// <summary>
    /// Gets or sets the directory containing files such as pt-BR.json and en-US.json.
    /// Relative paths are resolved from the host's content root. Defaults to Localization.
    /// </summary>
    public string ResourcesPath { get; set; } = "Localization";
}
