namespace TotemPlaceholders.Totems;

/// <summary>What an empty stand tells. <c>%.0f</c> is the number of totems already in place.</summary>
internal static class Hints
{
    /// <summary>Its name in the game, which the build checks.</summary>
    public const string Quest = "Totems of Hircine";

    /// <summary>Who gives it, by her name in the game.</summary>
    public const string QuestGiver = "Aela the Huntress";

    /// <summary>A short line, not a box.</summary>
    public const string Off = "This stand is still empty.";

    private const string Progress = "Totems brought back so far: %.0f of 3";

    public static string Usual(Totem totem) =>
        Text(totem, $"{totem.Rank} {QuestGiver} knows where to look for it: ask her for work. She may have a few other jobs for you first.");

    /// <summary>The player is after this very totem.</summary>
    public static string Hunt(Totem totem) =>
        Text(totem, "You are after this one. Once you have it, show it to Aela: its stand will then be ready.");

    /// <summary>Said to a player who may know nothing yet of the Circle: neither the quest nor its god is named.</summary>
    public static string Early(Totem totem) =>
        $"{totem.Name}\n\nThe Companions have other matters to settle for now. Follow their quests to the end, then talk to {QuestGiver}.";

    /// <summary>Mods open the hunt to everyone, hence "usually".</summary>
    public static string Cured(Totem totem) =>
        Text(totem, $"{QuestGiver} usually hunts for the totems with someone who carries the beast blood, and you do not.");

    private static string Text(Totem totem, string hint) => $"{totem.Name}\n\nQuest: {Quest}\n\n{hint}\n\n{Progress}";
}
