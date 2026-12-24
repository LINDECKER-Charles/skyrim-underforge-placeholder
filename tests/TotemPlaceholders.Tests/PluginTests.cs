using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using TotemPlaceholders.Game;
using TotemPlaceholders.Papyrus;
using TotemPlaceholders.Plugins;
using TotemPlaceholders.Totems;
using TotemPlaceholders.Verification;

namespace TotemPlaceholders.Tests;

public class PluginTests
{
    private static readonly Workspace Repo = Workspace.Locate();
    private static readonly IReadOnlyDictionary<string, ScriptSource> Sources =
        ScriptCompiler.Sources(Repo).Select(ScriptSource.Read).ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);

    private static SkyrimMod Build() => PluginBuilder.Build([.. TotemCatalog.All.Select(StandOf)], At(100));

    private static VanillaStand StandOf(Totem totem, int index) => new(
        totem,
        At(index),
        $@"Clutter\{totem.Mesh}.nif",
        new ObjectBounds(),
        new ClickBox(At(index + 10), new PlacedPrimitive { Type = PlacedPrimitive.TypeEnum.Box, Bounds = new P3Float(34, 36, 30) }, StandReader.NonCollidable, new ObjectBounds()));

    private static Placement At(float x) => new() { Position = new P3Float(x, 0, 0) };

    private static PlacedObject Placed(SkyrimMod plugin, uint id) => plugin.EnumerateMajorRecords<PlacedObject>().Single(r => r.FormKey.ID == id);

    [Fact]
    public void A_built_plugin_keeps_its_contract() => Assert.Empty(PluginVerifier.Verify(Build(), Sources));

    /// <summary>The one of the repository, which the release ships.</summary>
    [Fact]
    public void The_committed_plugin_keeps_its_contract()
    {
        using var plugin = SkyrimMod.CreateFromBinaryOverlay(new ModPath(Repo.PluginPath), SkyrimRelease.SkyrimSE);

        Assert.Empty(PluginVerifier.Verify(plugin, Sources));
    }

    [Fact]
    public void The_committed_scripts_come_from_the_current_sources() => Assert.All(ScriptCompiler.Sources(Repo), source =>
    {
        Assert.True(File.Exists(ScriptCompiler.PexPath(Repo, source)));
        Assert.Equal(File.ReadLines(source), File.ReadLines(Path.Combine(Repo.ScriptSourcesDirectory, Path.GetFileName(source))));
    });

    [Fact]
    public void The_glass_stands_for_the_totem_and_the_click_box_for_the_receptacle()
    {
        var plugin = Build();

        for (var i = 0; i < TotemCatalog.All.Count; i++)
        {
            Assert.Equal(i, Placed(plugin, FormIds.GlassReference(i)).Placement!.Position.X);
            var stand = Placed(plugin, FormIds.StandReference(i));
            Assert.Equal(i + 10, stand.Placement!.Position.X);
            Assert.Equal(new P3Float(34, 36, 30), stand.Primitive!.Bounds);
        }
    }

    [Fact]
    public void Hints_are_shown_by_default() => Assert.True(Assert.Single(Build().Globals) is IGlobalShortGetter { Data: 1 });

    [Fact]
    public void Both_quests_start_in_a_save_already_in_progress() =>
        Assert.Equal([0x00, 0x08, 0x00, 0x01, 0x05, 0x08, 0x00, 0x01], PluginBuilder.Sequence(Build()));

    /// <summary>It would send the click to a stand the player is not in front of.</summary>
    [Fact]
    public void A_stand_that_serves_the_receptacle_of_another_is_reported()
    {
        var plugin = Build();
        var links = Placed(plugin, FormIds.StandReference(0)).VirtualMachineAdapter!.Scripts[0].Properties.OfType<ScriptObjectProperty>();
        links.Single(p => p.Name == "Receptacle").Object.SetTo(Vanilla.Form(TotemCatalog.All[1].Receptacle));

        AssertReported(plugin, "ne rend pas le clic");
    }

    [Fact]
    public void A_stand_that_something_could_bump_into_is_reported()
    {
        var plugin = Build();
        Placed(plugin, FormIds.StandReference(0)).CollisionLayer = 1;

        AssertReported(plugin, "comme l'emplacement du jeu");
    }

    [Fact]
    public void A_glass_that_can_be_activated_is_reported()
    {
        var plugin = Build();
        Placed(plugin, FormIds.GlassReference(0)).Base.SetTo(new FormKey(PluginBuilder.Key, FormIds.StandBase(0)));

        AssertReported(plugin, "objet activable en plus des socles");
    }

    [Fact]
    public void An_object_seen_before_its_time_is_reported()
    {
        var plugin = Build();
        Placed(plugin, FormIds.StandReference(2)).MajorRecordFlagsRaw = 0x400;

        AssertReported(plugin, "désactivé au départ");
    }

    [Fact]
    public void An_edit_of_the_game_is_reported()
    {
        var plugin = Build();
        plugin.Activators.Add(new Mutagen.Bethesda.Skyrim.Activator(Vanilla.ReceptacleBase, SkyrimRelease.SkyrimSE) { EditorID = "UFTP_Edit" });

        AssertReported(plugin, "modifie un record du jeu");
    }

    [Fact]
    public void A_link_to_nothing_is_reported()
    {
        var plugin = Build();
        plugin.Messages.Remove(new FormKey(PluginBuilder.Key, FormIds.HintsOffMessage));

        AssertReported(plugin, "absent du plugin");
    }

    [Fact]
    public void A_property_that_a_script_lost_or_gained_is_reported()
    {
        var sources = Sources.ToDictionary(StringComparer.OrdinalIgnoreCase);
        sources["UFTP_Watcher"] = new("UFTP_Watcher", new HashSet<string> { "Other" });

        var problems = PluginVerifier.Verify(Build(), sources);

        Assert.Contains(problems, p => p.Contains("ne déclare pas Keeper", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("UFTP_Watcher.Other n'est pas rempli", StringComparison.Ordinal));
    }

    [Fact]
    public void Only_auto_properties_count()
    {
        var source = ScriptSource.Parse("ScriptName A Extends Quest\nInt[] Property One Auto\nFloat Property Two = 1.0 Auto\nFloat Property Three = 5.0 AutoReadOnly\nInt Four\n");

        Assert.Equal("A", source.Name);
        Assert.Equal(["One", "Two"], source.Properties.Order());
    }

    private static void AssertReported(SkyrimMod plugin, string problem) =>
        Assert.Contains(PluginVerifier.Verify(plugin, Sources), p => p.Contains(problem, StringComparison.Ordinal));
}
