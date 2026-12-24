namespace TotemPlaceholders.Totems;

/// <summary>
/// The three stands, in the order in which the quest fills them: <c>UFTP_Keeper</c> relies on it, and the build checks it
/// in Skyrim.esm. The place of a totem in <see cref="All"/> also gives its FormIDs (<see cref="Plugins.FormIds"/>), which
/// saves keep: never reorder.
/// </summary>
internal static class TotemCatalog
{
    public static readonly IReadOnlyList<Totem> All =
    [
        new("Totem of the Hunt", "Hunt", 0x0EC19F, 0x0EC1A0, "It is the first of the three."),
        new("Totem of Brotherhood", "Brotherhood", 0x0EC1A3, 0x0EC1A5, "It comes after the Totem of the Hunt."),
        new("Totem of Fear", "Fear", 0x0EC1A4, 0x0EC1A6, "It is the last one, after the two others."),
    ];
}
