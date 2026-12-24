using System.Text;

namespace TotemPlaceholders.Deployment;

/// <summary>
/// Minimal reader for the Qt <c>QSettings</c> INI dialect written by Mod Organizer 2
/// (<c>@ByteArray(...)</c> wrappers, backslash escapes, quoted values).
/// </summary>
internal sealed class QtIni
{
    private const string ByteArrayPrefix = "@ByteArray(";

    private readonly Dictionary<string, Dictionary<string, string>> _sections;

    private QtIni(Dictionary<string, Dictionary<string, string>> sections) => _sections = sections;

    public static QtIni Load(string path) => Parse(File.ReadAllLines(path));

    public static QtIni Parse(IEnumerable<string> lines)
    {
        var sections = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string>? current = null;

        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] is ';' or '#')
            {
                continue;
            }

            if (line[0] == '[' && line[^1] == ']')
            {
                var name = line[1..^1];
                if (!sections.TryGetValue(name, out current))
                {
                    current = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    sections[name] = current;
                }

                continue;
            }

            var separator = line.IndexOf('=', StringComparison.Ordinal);
            if (separator <= 0 || current is null)
            {
                continue;
            }

            current[line[..separator].Trim()] = DecodeValue(line[(separator + 1)..].Trim());
        }

        return new QtIni(sections);
    }

    public string? Get(string section, string key) =>
        _sections.TryGetValue(section, out var values) && values.TryGetValue(key, out var value) ? value : null;

    internal static string DecodeValue(string value)
    {
        if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
        {
            value = value[1..^1];
        }

        var text = Unescape(value);
        if (!text.StartsWith(ByteArrayPrefix, StringComparison.Ordinal) || !text.EndsWith(')'))
        {
            return text;
        }

        // Each character stands for one byte of UTF-8 text, unless something else than Qt wrote the letters as they are.
        text = text[ByteArrayPrefix.Length..^1];
        return text.All(char.IsAscii) || text.Any(c => c > byte.MaxValue) || !value.Contains(@"\x", StringComparison.Ordinal)
            ? text
            : Encoding.UTF8.GetString(Encoding.Latin1.GetBytes(text));
    }

    private static string Unescape(string value)
    {
        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] != '\\' || i + 1 == value.Length)
            {
                builder.Append(value[i]);
                continue;
            }

            var escaped = value[++i];
            if (escaped == 'x' && i + 1 < value.Length && char.IsAsciiHexDigit(value[i + 1]))
            {
                var code = 0;
                while (i + 1 < value.Length && char.IsAsciiHexDigit(value[i + 1]))
                {
                    code = (code << 4) | Convert.ToInt32(value[++i].ToString(), 16);
                }

                builder.Append((char)code);
                continue;
            }

            builder.Append(escaped switch
            {
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                _ => escaped,
            });
        }

        return builder.ToString();
    }
}
