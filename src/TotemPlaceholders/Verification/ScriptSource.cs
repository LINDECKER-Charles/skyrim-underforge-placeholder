using System.Text.RegularExpressions;

namespace TotemPlaceholders.Verification;

/// <summary>What a Papyrus source declares: its name, and the properties a record may fill.</summary>
internal sealed partial record ScriptSource(string Name, IReadOnlySet<string> Properties)
{
    public static ScriptSource Read(string path) => Parse(File.ReadAllText(path));

    public static ScriptSource Parse(string source) => new(
        ScriptName().Match(source) is { Success: true } name ? name.Groups[1].Value : throw new BuildException("Source Papyrus sans ligne ScriptName."),
        AutoProperty().Matches(source).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.OrdinalIgnoreCase));

    [GeneratedRegex(@"^\s*ScriptName\s+(\w+)", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex ScriptName();

    [GeneratedRegex(@"^\s*[\w\[\]]+\s+Property\s+(\w+)(?:\s*=\s*\S+)?\s+Auto\b", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex AutoProperty();
}
