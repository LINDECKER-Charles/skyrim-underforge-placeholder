using Mutagen.Bethesda.Plugins;

namespace TotemPlaceholders.Game;

/// <summary>Records of Skyrim.esm that the mod reads or links to. It overrides none of them.</summary>
internal static class Vanilla
{
    public static readonly ModKey Skyrim = new("Skyrim", ModType.Master);

    public static readonly FormKey PlayerRef = Form(0x000014);
    public static readonly FormKey XMarker = Form(0x00003B);

    /// <summary>The Underforge, in Whiterun.</summary>
    public static readonly FormKey Underforge = Form(0x0165A6);

    /// <summary>C03AelaMARKER: persistent, always enabled, a few steps from the stands.</summary>
    public static readonly FormKey Anchor = Form(0x067680);

    /// <summary>"Totem Receptacle": what the player activates to put a totem down.</summary>
    public static readonly FormKey ReceptacleBase = Form(0x0EC19D);

    /// <summary>CR12, "Totems of Hircine": one totem at a time, started again for each.</summary>
    public static readonly FormKey HuntQuest = Form(0x0E3145);

    /// <summary>C06, "Glory of the Dead", which ends the story of the Companions.</summary>
    public static readonly FormKey LastStoryQuest = Form(0x01CEF6);

    /// <summary>C00, which runs all along and remembers what the Companions know of the player.</summary>
    public static readonly FormKey CompanionsQuest = Form(0x04B2D9);

    public static readonly FormKey Aela = Form(0x01A696);

    public static FormKey Form(uint id) => new(Skyrim, id);
}
