namespace TotemPlaceholders;

/// <summary>Expected failure with a user-facing message (no stack trace is printed).</summary>
internal sealed class BuildException : Exception
{
    public BuildException()
    {
    }

    public BuildException(string message)
        : base(message)
    {
    }

    public BuildException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Message followed by one bulleted line per detail.</summary>
    public static BuildException WithDetails(string message, IEnumerable<string> details) =>
        new(message + string.Concat(details.Select(d => $"{Environment.NewLine}   - {d}")));
}
