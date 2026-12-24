namespace TotemPlaceholders.Plugins;

/// <summary>Object IDs of our records. Saves refer to them: once released, an ID never changes meaning.</summary>
internal static class FormIds
{
    /// <summary>Range of a light plugin that every version of the game reads.</summary>
    public const uint Min = 0x800, Max = 0xFFF;

    public const uint Keeper = 0x800;
    public const uint ShowHints = 0x801;
    public const uint Room = 0x802;
    public const uint Watcher = 0x803;
    public const uint HintsOffMessage = 0x804;
    public const uint Menu = 0x805;

    /// <summary>Totems the ranges below have room for.</summary>
    public const int MostTotems = 0x10;

    public static uint GlassBase(int totem) => At(0x810, totem);

    public static uint GlassReference(int totem) => At(0x820, totem);

    public static uint StandBase(int totem) => At(0x830, totem);

    public static uint StandReference(int totem) => At(0x840, totem);

    public static uint UsualHint(int totem) => At(0x850, totem);

    public static uint HuntHint(int totem) => At(0x860, totem);

    public static uint EarlyHint(int totem) => At(0x870, totem);

    public static uint CuredHint(int totem) => At(0x880, totem);

    private static uint At(uint start, int totem)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(totem);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(totem, MostTotems);
        return start + (uint)totem;
    }
}
