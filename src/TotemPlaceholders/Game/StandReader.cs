using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using TotemPlaceholders.Totems;

namespace TotemPlaceholders.Game;

/// <summary>The volume that the crosshair meets, and its size.</summary>
internal sealed record ClickBox(Placement Placement, PlacedPrimitive Primitive, uint CollisionLayer, ObjectBounds Bounds);

/// <summary>What the base game knows of a stand: the place and the model of its totem, and the box of its receptacle.</summary>
internal sealed record VanillaStand(Totem Totem, Placement Placement, string Model, ObjectBounds Bounds, ClickBox Receptacle);

/// <summary>Reads the stands in Skyrim.esm, and checks what the scripts rely on.</summary>
internal static class StandReader
{
    /// <summary>Layer of the flowers and of the receptacles of the game: the crosshair meets it, nothing bumps into it.</summary>
    public const uint NonCollidable = 15;

    private const int Persistent = 0x400, InitiallyDisabled = 0x800;
    private const string ReceptacleScript = "CR12TotemSlotScript", CompanionsScript = "CompanionsHousekeepingScript";

    /// <summary>Accepted; shown to Aela, which enables the receptacle; put down.</summary>
    private static readonly int[] HuntStages = [10, 20, 100];

    public static IReadOnlyList<VanillaStand> ReadStands(ILinkCache<ISkyrimMod, ISkyrimModGetter> cache)
    {
        CheckQuests(cache);
        return [.. TotemCatalog.All.Select(t => ReadStand(cache, t))];
    }

    /// <summary>The marker our objects are moved to: it must be found, and enabled, whatever the state of the quests.</summary>
    public static Placement ReadAnchor(ILinkCache<ISkyrimMod, ISkyrimModGetter> cache)
    {
        var anchor = InUnderforge(cache, Vanilla.Anchor);
        Require((anchor.MajorRecordFlagsRaw & Persistent) != 0, "le repère de l'Underforge devait être persistant");
        Require((anchor.MajorRecordFlagsRaw & InitiallyDisabled) == 0 && anchor.EnableParent is null, "le repère de l'Underforge devait être toujours activé");
        return anchor.Placement!.DeepCopy();
    }

    private static VanillaStand ReadStand(ILinkCache<ISkyrimMod, ISkyrimModGetter> cache, Totem totem)
    {
        var placed = Hidden(cache, Vanilla.Form(totem.Reference), $"{totem.Name} : le totem");
        var item = cache.Resolve<IActivatorGetter>(placed.Base.FormKey);
        Require(item.Name?.String == totem.Name, $"{totem.Name} : le jeu l'appelle « {item.Name?.String} »");
        return new(totem, placed.Placement!.DeepCopy(), item.Model!.File.GivenPath, item.ObjectBounds.DeepCopy(), ReadReceptacle(cache, totem));
    }

    /// <summary>The receptacle of the game enables this very totem, and can be clicked the way ours will be.</summary>
    private static ClickBox ReadReceptacle(ILinkCache<ISkyrimMod, ISkyrimModGetter> cache, Totem totem)
    {
        var receptacle = Hidden(cache, Vanilla.Form(totem.Receptacle), $"{totem.Name} : l'emplacement");
        Require(receptacle.Base.FormKey == Vanilla.ReceptacleBase, $"{totem.Name} : l'emplacement n'est pas un « Totem Receptacle »");

        var links = receptacle.VirtualMachineAdapter?.Scripts.SingleOrDefault(s => s.Name == ReceptacleScript)?.Properties.OfType<IScriptObjectPropertyGetter>()
            .ToDictionary(p => p.Name, p => p.Object.FormKey, StringComparer.OrdinalIgnoreCase) ?? [];
        Require(links.GetValueOrDefault("TotemTarget") == Vanilla.Form(totem.Reference), $"{totem.Name} : l'emplacement active un autre totem");
        Require(links.GetValueOrDefault("CR12") == Vanilla.HuntQuest, $"{totem.Name} : l'emplacement dépend d'une autre quête");

        var form = cache.Resolve<IActivatorGetter>(receptacle.Base.FormKey);
        Require(form.Model is null && receptacle.Primitive is { Type: PlacedPrimitive.TypeEnum.Box } && receptacle.CollisionLayer == NonCollidable,
            $"{totem.Name} : l'emplacement devait être une boîte sans modèle, sur la couche {NonCollidable}");
        return new(receptacle.Placement!.DeepCopy(), receptacle.Primitive!.DeepCopy(), receptacle.CollisionLayer!.Value, form.ObjectBounds.DeepCopy());
    }

    private static void CheckQuests(ILinkCache<ISkyrimMod, ISkyrimModGetter> cache)
    {
        var hunt = cache.Resolve<IQuestGetter>(Vanilla.HuntQuest);
        Require(hunt.Name?.String == Hints.Quest, $"la quête des totems s'appelle « {hunt.Name?.String} »");
        Require(HuntStages.All(s => hunt.Stages.Any(h => h.Index == s)), $"la quête des totems devait avoir les étapes {string.Join(", ", HuntStages)}");
        CheckOrder(hunt);

        var last = cache.Resolve<IQuestGetter>(Vanilla.LastStoryQuest);
        Require(last.EditorID == "C06" && last.Stages.Any(s => s.LogEntries.Any(e => e.Flags?.HasFlag(QuestLogEntry.Flag.CompleteQuest) == true)), "la dernière quête des Compagnons devait être C06, qui se termine");

        var companions = cache.Resolve<IQuestGetter>(Vanilla.CompanionsQuest);
        Require(companions.VirtualMachineAdapter?.Scripts.Any(s => s.Name.Equals(CompanionsScript, StringComparison.OrdinalIgnoreCase)) == true, $"C00 devait porter {CompanionsScript}");

        var aela = cache.Resolve<INpcGetter>(Vanilla.Aela).Name?.String;
        Require(aela == Hints.QuestGiver, $"Aela s'appelle « {aela} »");
    }

    /// <summary>The last objective of the hunt points to one receptacle for each count of totems already found.</summary>
    private static void CheckOrder(IQuestGetter hunt)
    {
        var aliases = hunt.Aliases.ToDictionary(a => (int)a.ID, a => a.ForcedReference.FormKeyNullable);
        var order = hunt.Objectives.SelectMany(o => o.Targets)
            .SelectMany(t => t.Conditions.OfType<IConditionFloatGetter>()
                .Where(c => c.Data is IGetVMQuestVariableConditionDataGetter { VariableName: "::TotemsFound_var" })
                .Select(c => (Found: (int)c.ComparisonValue, Receptacle: aliases.GetValueOrDefault(t.AliasID))))
            .OrderBy(t => t.Found)
            .Select(t => t.Receptacle);
        Require(order.SequenceEqual(TotemCatalog.All.Select(t => (FormKey?)Vanilla.Form(t.Receptacle))), "les totems ne se rapportent pas dans l'ordre du catalogue");
    }

    /// <summary>Kept in memory, so that a script can hold it, and off until the quest says otherwise.</summary>
    private static IPlacedObjectGetter Hidden(ILinkCache<ISkyrimMod, ISkyrimModGetter> cache, FormKey key, string what)
    {
        var reference = InUnderforge(cache, key);
        Require((reference.MajorRecordFlagsRaw & (Persistent | InitiallyDisabled)) == (Persistent | InitiallyDisabled), $"{what} devait être persistant et désactivé au départ");
        Require(reference.EnableParent is null, $"{what} ne devait dépendre d'aucun autre objet");
        return reference;
    }

    private static IPlacedObjectGetter InUnderforge(ILinkCache<ISkyrimMod, ISkyrimModGetter> cache, FormKey key)
    {
        var context = cache.ResolveContext<IPlacedObject, IPlacedObjectGetter>(key);
        Require((context.Parent?.Record as IMajorRecordGetter)?.FormKey == Vanilla.Underforge, $"{key} devait être dans l'Underforge");
        return context.Record;
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new BuildException($"Skyrim.esm inattendu : {problem}.");
        }
    }
}
