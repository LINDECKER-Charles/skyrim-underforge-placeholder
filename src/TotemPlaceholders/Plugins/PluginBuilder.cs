using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using TotemPlaceholders.Game;
using TotemPlaceholders.Totems;
using static TotemPlaceholders.Plugins.ScriptProperties;

namespace TotemPlaceholders.Plugins;

/// <summary>
/// Makes the plugin: new records only. Our objects stand in a room of our own, at the coordinates they have in the
/// Underforge, and UFTP_Keeper moves them there in game. Placing them in the Underforge itself would take an override of
/// its cell record, and undo the light and the music another mod gives it.
/// </summary>
internal static class PluginBuilder
{
    /// <summary>Every version of the game reads it. Our FormIDs do not need the longer range of 1.71.</summary>
    public const float HeaderVersion = 1.70f;

    public const string Description = "Glass placeholders for the Totems of Hircine missing from the Underforge, with hints.";

    private const string Examine = "Examine";
    private const int Persistent = 0x400, InitiallyDisabled = 0x800;

    /// <summary>Same as the stands of the game.</summary>
    private const float StaticMaxAngle = 90;

    /// <summary>Mutagen gives no name to the second flag. The Creation Kit sets it on the quests of the game that start by themselves.</summary>
    private const Quest.Flag StartsWithTheGame = Quest.Flag.StartGameEnabled | (Quest.Flag)0x10;

    public static readonly ModKey Key = new(Workspace.PluginName, ModType.Plugin);

    public static SkyrimMod Build(IReadOnlyList<VanillaStand> stands, Placement anchor)
    {
        var plugin = new SkyrimMod(Key, SkyrimRelease.SkyrimSE, HeaderVersion);
        plugin.ModHeader.Flags |= SkyrimModHeader.HeaderFlag.Small;
        plugin.ModHeader.Description = Description;
        plugin.ModHeader.MasterReferences.Add(new MasterReference { Master = Vanilla.Skyrim });

        plugin.Globals.Add(new GlobalShort(Form(FormIds.ShowHints), SkyrimRelease.SkyrimSE) { EditorID = "UFTP_ShowHints", Data = 1 });
        AddMessage(plugin, FormIds.HintsOffMessage, "UFTP_HintsOffMessage", Hints.Off, isBox: false);

        var room = AddRoom(plugin);
        var watcher = Reference(FormIds.Watcher, "UFTP_WatcherRef", Vanilla.XMarker, anchor, 0);
        watcher.VirtualMachineAdapter = Scripted("UFTP_Watcher", Object("Keeper", Form(FormIds.Keeper)));
        room.Persistent.Add(watcher);
        for (var i = 0; i < stands.Count; i++)
        {
            room.Persistent.Add(MakeGlass(plugin, stands[i], i));
            room.Persistent.Add(MakeStand(plugin, stands[i], i));
        }

        AddKeeper(plugin, stands.Count);
        AddMenu(plugin);
        return plugin;
    }

    /// <summary>A static: the game gives it no way to be activated.</summary>
    private static PlacedObject MakeGlass(SkyrimMod plugin, VanillaStand stand, int index)
    {
        plugin.Statics.Add(new Static(Form(FormIds.GlassBase(index)), SkyrimRelease.SkyrimSE)
        {
            EditorID = $"UFTP_{stand.Totem.Mesh}Glass",
            Model = new Model { File = Workspace.GlassModel(stand.Totem) },
            ObjectBounds = stand.Bounds.DeepCopy(),
            MaxAngle = StaticMaxAngle,
        });
        return Reference(FormIds.GlassReference(index), $"UFTP_{stand.Totem.Mesh}GlassRef", Form(FormIds.GlassBase(index)), stand.Placement, InitiallyDisabled);
    }

    /// <summary>What the crosshair meets on an empty stand: the twin of the receptacle of the game, which it gives way to.</summary>
    private static PlacedObject MakeStand(SkyrimMod plugin, VanillaStand stand, int index)
    {
        var totem = stand.Totem;
        plugin.Activators.Add(new Mutagen.Bethesda.Skyrim.Activator(Form(FormIds.StandBase(index)), SkyrimRelease.SkyrimSE)
        {
            EditorID = $"UFTP_{totem.Mesh}Stand",
            Name = $"{totem.Name} (missing)",
            ActivateTextOverride = Examine,
            ObjectBounds = stand.Receptacle.Bounds.DeepCopy(),
        });

        ScriptObjectProperty Hint(string property, uint id, string text)
        {
            AddMessage(plugin, id, $"UFTP_{totem.Mesh}{property}", text, isBox: true);
            return Object(property, Form(id));
        }

        var reference = Reference(FormIds.StandReference(index), $"UFTP_{totem.Mesh}StandRef", Form(FormIds.StandBase(index)), stand.Receptacle.Placement, InitiallyDisabled);
        reference.Primitive = stand.Receptacle.Primitive.DeepCopy();
        reference.CollisionLayer = stand.Receptacle.CollisionLayer;
        reference.VirtualMachineAdapter = Scripted(
            "UFTP_Stand",
            Object("Keeper", Form(FormIds.Keeper)),
            Object("Receptacle", Vanilla.Form(totem.Receptacle)),
            Object("Totem", Vanilla.Form(totem.Reference)),
            Object("Glass", Form(FormIds.GlassReference(index))),
            Hint("Hint", FormIds.UsualHint(index), Hints.Usual(totem)),
            Hint("HuntHint", FormIds.HuntHint(index), Hints.Hunt(totem)),
            Hint("EarlyHint", FormIds.EarlyHint(index), Hints.Early(totem)),
            Hint("CuredHint", FormIds.CuredHint(index), Hints.Cured(totem)));
        return reference;
    }

    private static void AddKeeper(SkyrimMod plugin, int stands) => AddQuest(
        plugin,
        FormIds.Keeper,
        "UFTP_Keeper",
        Script(
            "UFTP_Keeper",
            Objects("Stands", Enumerable.Range(0, stands).Select(i => Form(FormIds.StandReference(i)))),
            Object("Watcher", Form(FormIds.Watcher)),
            Object("Anchor", Vanilla.Anchor),
            Object("Menu", Form(FormIds.Menu)),
            Object("ShowHints", Form(FormIds.ShowHints)),
            Object("HintsOff", Form(FormIds.HintsOffMessage)),
            Object("Hunt", Vanilla.HuntQuest),
            Object("LastStoryQuest", Vanilla.LastStoryQuest),
            Object("Companions", Vanilla.CompanionsQuest)),
        "UFTP_Player");

    /// <summary>On its own quest: without SkyUI its script does not load, and nothing else must depend on it.</summary>
    private static void AddMenu(SkyrimMod plugin) =>
        AddQuest(plugin, FormIds.Menu, "UFTP_Menu", Script("UFTP_Menu", Object("ShowHints", Form(FormIds.ShowHints))), SkyUi.PlayerAliasScript);

    /// <summary>A quest that starts with the game, and an alias of the player that hears when a save is loaded.</summary>
    private static void AddQuest(SkyrimMod plugin, uint id, string editorId, ScriptEntry script, string playerScript)
    {
        var quest = new Quest(Form(id), SkyrimRelease.SkyrimSE)
        {
            EditorID = editorId,
            Flags = StartsWithTheGame,
            Type = Quest.TypeEnum.Misc,
            NextAliasID = 1,
        };
        quest.Aliases.Add(new QuestAlias
        {
            ID = 0,
            Name = "Player",
            Type = QuestAlias.TypeEnum.Reference,
            ForcedReference = new FormLinkNullable<IPlacedGetter>(Vanilla.PlayerRef),
        });
        quest.VirtualMachineAdapter = new QuestAdapter
        {
            Scripts = [script],
            Aliases =
            [
                new QuestFragmentAlias
                {
                    Property = new ScriptObjectProperty { Object = quest.ToLink(), Alias = 0, Name = string.Empty },
                    Scripts = [Script(playerScript)],
                },
            ],
        };
        plugin.Quests.Add(quest);
    }

    /// <summary>Interior cells are filed under the last two decimal digits of their ID.</summary>
    private static Cell AddRoom(SkyrimMod plugin)
    {
        var room = new Cell(Form(FormIds.Room), SkyrimRelease.SkyrimSE)
        {
            EditorID = "UFTP_Room",
            Flags = Cell.Flag.IsInteriorCell,
            Lighting = new CellLighting(),
        };
        var subBlock = new CellSubBlock { BlockNumber = (int)(FormIds.Room / 10 % 10), GroupType = GroupTypeEnum.InteriorCellSubBlock };
        subBlock.Cells.Add(room);
        var block = new CellBlock { BlockNumber = (int)(FormIds.Room % 10), GroupType = GroupTypeEnum.InteriorCellBlock };
        block.SubBlocks.Add(subBlock);
        plugin.Cells.Add(block);
        return room;
    }

    private static PlacedObject Reference(uint id, string editorId, FormKey what, Placement placement, int flags) => new(Form(id), SkyrimRelease.SkyrimSE)
    {
        EditorID = editorId,
        Base = new FormLinkNullable<IPlaceableObjectGetter>(what),
        Placement = placement.DeepCopy(),
        MajorRecordFlagsRaw = Persistent | flags,
    };

    private static VirtualMachineAdapter Scripted(string script, params ScriptProperty[] properties) => new() { Scripts = [Script(script, properties)] };

    private static void AddMessage(SkyrimMod plugin, uint id, string editorId, string text, bool isBox) =>
        plugin.Messages.Add(new Message(Form(id), SkyrimRelease.SkyrimSE)
        {
            EditorID = editorId,
            // The messages of the game use no other line break.
            Description = text.ReplaceLineEndings("\r\n"),
            Flags = isBox ? Message.Flag.MessageBox : 0,
            DisplayTime = isBox ? null : 2,
            INAM = new byte[sizeof(uint)],
        });

    private static FormKey Form(uint id) => new(Key, id);

    /// <summary>FormIDs of the quests that start by themselves, as the plugin writes them: our own index comes after the one of our only master.</summary>
    public static byte[] Sequence(ISkyrimModGetter plugin) =>
    [
        .. plugin.Quests.Where(q => q.Flags.HasFlag(Quest.Flag.StartGameEnabled)).Select(q => q.FormKey.ID).Order()
            .SelectMany(id => BitConverter.GetBytes(0x0100_0000 | id)),
    ];

    /// <summary>Written aside under its real name, which Mutagen checks, then moved into place.</summary>
    public static void Write(SkyrimMod plugin, Workspace workspace)
    {
        workspace.Fs.CreateDirectory(workspace.BuildDirectory);
        var staging = Path.Combine(workspace.BuildDirectory, Workspace.PluginFileName);
        plugin.WriteToBinary(staging, new BinaryWriteParameters
        {
            MastersListContent = MastersListContentOption.NoCheck,
            MastersListOrdering = MastersListOrderingOption.NoCheck,
            NextFormID = NextFormIDOption.Iterate,
        });
        workspace.Fs.WriteAllBytes(workspace.PluginPath, File.ReadAllBytes(staging));
        workspace.Fs.DeleteFile(staging);
        workspace.Fs.WriteAllBytes(workspace.SequencePath, Sequence(plugin));
    }
}
