namespace TotemPlaceholders.Totems;

/// <summary>One stand of the Underforge. Object IDs are those of Skyrim.esm.</summary>
/// <param name="Name">Name of the totem in the game.</param>
/// <param name="Mesh">Name of the glass mesh that the build makes.</param>
/// <param name="Reference">Totem that the game enables on the stand once the player has put it down.</param>
/// <param name="Receptacle">"Totem Receptacle" that the player activates to put it down.</param>
/// <param name="Rank">When Aela looks for it, as the hint tells it.</param>
internal sealed record Totem(string Name, string Mesh, uint Reference, uint Receptacle, string Rank);
