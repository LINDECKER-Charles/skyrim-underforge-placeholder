using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using TotemPlaceholders.Game;
using TotemPlaceholders.Totems;

namespace TotemPlaceholders.Tests;

/// <summary>A small stand-in for Skyrim.esm, made from scratch: the build must refuse a game that is not the one the scripts expect.</summary>
public class StandReaderTests
{
    private const int Hidden = 0x400 | 0x800;
    private const uint TotemBase = 0x0EC190;

    private static SkyrimMod Game()
    {
        var game = new SkyrimMod(Vanilla.Skyrim, SkyrimRelease.SkyrimSE);
        var cell = new Cell(Vanilla.Underforge, SkyrimRelease.SkyrimSE) { Flags = Cell.Flag.IsInteriorCell };
        var subBlock = new CellSubBlock { BlockNumber = 0, GroupType = GroupTypeEnum.InteriorCellSubBlock };
        subBlock.Cells.Add(cell);
        var block = new CellBlock { BlockNumber = 0, GroupType = GroupTypeEnum.InteriorCellBlock };
        block.SubBlocks.Add(subBlock);
        game.Cells.Add(block);

        game.Activators.Add(new Mutagen.Bethesda.Skyrim.Activator(Vanilla.ReceptacleBase, SkyrimRelease.SkyrimSE) { Name = "Totem Receptacle" });
        cell.Persistent.Add(new PlacedObject(Vanilla.Anchor, SkyrimRelease.SkyrimSE) { Placement = new Placement(), MajorRecordFlagsRaw = 0x400 });

        var hunt = new Quest(Vanilla.HuntQuest, SkyrimRelease.SkyrimSE) { Name = "Totems of Hircine" };
        hunt.Stages.AddRange(new ushort[] { 10, 20, 100 }.Select(s => new QuestStage { Index = s }));
        var objective = new QuestObjective { Index = 20 };
        hunt.Objectives.Add(objective);
        for (var i = 0; i < TotemCatalog.All.Count; i++)
        {
            var totem = TotemCatalog.All[i];
            var item = Vanilla.Form(TotemBase + (uint)i);
            game.Activators.Add(new Mutagen.Bethesda.Skyrim.Activator(item, SkyrimRelease.SkyrimSE) { Name = totem.Name, Model = new Model { File = $@"Clutter\{totem.Mesh}.nif" } });
            cell.Persistent.Add(new PlacedObject(Vanilla.Form(totem.Reference), SkyrimRelease.SkyrimSE)
            {
                Base = new FormLinkNullable<IPlaceableObjectGetter>(item),
                Placement = new Placement { Position = new P3Float(i, 0, 0) },
                MajorRecordFlagsRaw = Hidden,
            });
            cell.Persistent.Add(new PlacedObject(Vanilla.Form(totem.Receptacle), SkyrimRelease.SkyrimSE)
            {
                Base = new FormLinkNullable<IPlaceableObjectGetter>(Vanilla.ReceptacleBase),
                Placement = new Placement { Position = new P3Float(i, 5, 0) },
                MajorRecordFlagsRaw = Hidden,
                Primitive = new PlacedPrimitive { Type = PlacedPrimitive.TypeEnum.Box, Bounds = new P3Float(34, 36, 30) },
                CollisionLayer = 15,
                VirtualMachineAdapter = new VirtualMachineAdapter { Scripts = [Script("CR12TotemSlotScript", ("CR12", Vanilla.HuntQuest), ("TotemTarget", Vanilla.Form(totem.Reference)))] },
            });
            hunt.Aliases.Add(new QuestAlias { ID = (uint)(10 + i), ForcedReference = new FormLinkNullable<IPlacedGetter>(Vanilla.Form(totem.Receptacle)) });
            var target = new QuestObjectiveTarget { AliasID = 10 + i };
            target.Conditions.Add(new ConditionFloat { ComparisonValue = i, Data = new GetVMQuestVariableConditionData { VariableName = "::TotemsFound_var" } });
            objective.Targets.Add(target);
        }

        game.Quests.Add(hunt);
        var last = new Quest(Vanilla.LastStoryQuest, SkyrimRelease.SkyrimSE) { EditorID = "C06" };
        last.Stages.Add(new QuestStage { Index = 200, LogEntries = [new QuestLogEntry { Flags = QuestLogEntry.Flag.CompleteQuest }] });
        game.Quests.Add(last);
        game.Quests.Add(new Quest(Vanilla.CompanionsQuest, SkyrimRelease.SkyrimSE) { VirtualMachineAdapter = new QuestAdapter { Scripts = [Script("CompanionsHousekeepingScript")] } });
        game.Npcs.Add(new Npc(Vanilla.Aela, SkyrimRelease.SkyrimSE) { Name = "Aela the Huntress" });
        return game;
    }

    private static ScriptEntry Script(string name, params (string Name, FormKey Target)[] links) => new()
    {
        Name = name,
        Properties = [.. links.Select(l => new ScriptObjectProperty { Name = l.Name, Object = new FormLink<ISkyrimMajorRecordGetter>(l.Target) })],
    };

    private static PlacedObject Placed(SkyrimMod game, uint id) => game.EnumerateMajorRecords<PlacedObject>().Single(r => r.FormKey.ID == id);

    private static IReadOnlyList<VanillaStand> Read(SkyrimMod game) => StandReader.ReadStands(game.ToImmutableLinkCache());

    [Fact]
    public void Each_stand_is_read_with_its_receptacle()
    {
        var stands = Read(Game());

        Assert.Equal(TotemCatalog.All, stands.Select(s => s.Totem));
        Assert.Equal([0f, 1f, 2f], stands.Select(s => s.Placement.Position.X));
        Assert.All(stands, s => Assert.Equal((5f, 34f), (s.Receptacle.Placement.Position.Y, s.Receptacle.Primitive.Bounds.X)));
    }

    [Fact]
    public void The_anchor_must_always_be_there()
    {
        var game = Game();
        Assert.NotNull(StandReader.ReadAnchor(game.ToImmutableLinkCache()));

        Placed(game, Vanilla.Anchor.ID).MajorRecordFlagsRaw = Hidden;

        Assert.Contains("toujours activé", Assert.Throws<BuildException>(() => StandReader.ReadAnchor(game.ToImmutableLinkCache())).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_receptacle_that_enables_another_totem_is_refused() => AssertRefused("active un autre totem", game =>
        Placed(game, TotemCatalog.All[0].Receptacle).VirtualMachineAdapter!.Scripts[0].Properties.OfType<ScriptObjectProperty>()
            .Single(p => p.Name == "TotemTarget").Object.SetTo(Vanilla.Form(TotemCatalog.All[1].Reference)));

    [Fact]
    public void Another_order_of_the_quest_is_refused() => AssertRefused("dans l'ordre du catalogue", game =>
    {
        foreach (var target in game.Quests[Vanilla.HuntQuest].Objectives[0].Targets)
        {
            var condition = (ConditionFloat)target.Conditions[0];
            condition.ComparisonValue = 2 - condition.ComparisonValue;
        }
    });

    [Fact]
    public void A_receptacle_that_is_not_a_box_is_refused() =>
        AssertRefused("une boîte sans modèle", game => Placed(game, TotemCatalog.All[1].Receptacle).CollisionLayer = 1);

    [Fact]
    public void A_totem_out_of_memory_is_refused() =>
        AssertRefused("persistant", game => Placed(game, TotemCatalog.All[2].Reference).MajorRecordFlagsRaw = 0x800);

    [Fact]
    public void Another_name_is_refused() => AssertRefused("le jeu l'appelle", game => game.Activators[Vanilla.Form(TotemBase)].Name = "Totem");

    private static void AssertRefused(string reason, Action<SkyrimMod> change)
    {
        var game = Game();
        change(game);

        Assert.Contains(reason, Assert.Throws<BuildException>(() => Read(game)).Message, StringComparison.Ordinal);
    }
}
