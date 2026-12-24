using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace TotemPlaceholders.Plugins;

/// <summary>Scripts and their properties, as records hold them.</summary>
internal static class ScriptProperties
{
    public static ScriptEntry Script(string name, params ScriptProperty[] properties) => new()
    {
        Name = name,
        Flags = ScriptEntry.Flag.Local,
        Properties = [.. properties],
    };

    public static ScriptObjectProperty Object(string name, FormKey target) => new()
    {
        Name = name,
        Flags = ScriptProperty.Flag.Edited,
        Object = new FormLink<ISkyrimMajorRecordGetter>(target),
    };

    public static ScriptObjectListProperty Objects(string name, IEnumerable<FormKey> targets) => new()
    {
        Name = name,
        Flags = ScriptProperty.Flag.Edited,
        Objects = [.. targets.Select(t => new ScriptObjectProperty { Object = new FormLink<ISkyrimMajorRecordGetter>(t) })],
    };
}
