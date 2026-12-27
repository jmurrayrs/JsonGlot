namespace JsonGlot;

/// <summary>
/// Validates a composite format string and the minimum number of arguments it
/// requires. Use this attribute on messages passed to <see cref="string.Format(string, object?)"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public sealed class FormatArgumentsAttribute : Attribute
{
    /// <summary>Initializes the expected argument count for a formatted message.</summary>
    /// <param name="count">The expected highest argument index plus one.</param>
    public FormatArgumentsAttribute(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        Count = count;
    }

    /// <summary>Gets the expected minimum number of arguments.</summary>
    public int Count { get; }
}
