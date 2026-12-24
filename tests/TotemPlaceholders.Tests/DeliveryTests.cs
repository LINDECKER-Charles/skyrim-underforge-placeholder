using System.IO.Compression;
using TotemPlaceholders.Deployment;
using TotemPlaceholders.Packaging;
using TotemPlaceholders.Papyrus;
using TotemPlaceholders.Totems;

namespace TotemPlaceholders.Tests;

/// <summary>From the built mod folder to the archive and to Mod Organizer 2.</summary>
public class DeliveryTests
{
    private static Workspace Built(TempDirectory temp)
    {
        var workspace = new Workspace(temp.Dir("repo"));
        var dist = Path.Combine("repo", "dist", Workspace.ModName);
        temp.File("esp", dist, Workspace.PluginFileName);
        temp.File("seq", dist, "Seq", "UnderforgeTotemPlaceholders.seq");
        temp.File("pex", dist, "Scripts", "A.pex");
        temp.File("source", "repo", "src", "Papyrus", "A.psc");
        foreach (var totem in TotemCatalog.All)
        {
            temp.File("nif", dist, "Meshes", "UFTP", totem.Mesh + ".nif");
        }

        return workspace;
    }

    [Fact]
    public void The_archive_holds_the_mod_folder_and_never_changes_for_the_same_files()
    {
        using var temp = new TempDirectory();
        var workspace = Built(temp);

        var first = ReleasePackager.Package(workspace, "1.2.3");
        var second = ReleasePackager.Package(workspace, "1.2.3");

        Assert.Equal(first, second);
        Assert.Equal("UnderforgeTotemPlaceholders-1.2.3.zip", Path.GetFileName(first.Path));
        using var zip = ZipFile.OpenRead(first.Path);
        Assert.Equal(TotemCatalog.All.Count + 3, zip.Entries.Count);
        Assert.Contains(zip.Entries, e => e.FullName == Workspace.PluginFileName);
        Assert.Contains(zip.Entries, e => e.FullName == "Meshes/UFTP/Fear.nif");
        Assert.Equal(
            $"{first.Sha256.ToLowerInvariant()}  UnderforgeTotemPlaceholders-1.2.3.zip\n",
            File.ReadAllText(Path.Combine(workspace.ArtifactsDirectory, ReleasePackager.ChecksumsFileName)));
    }

    /// <summary>The meshes are not in the repository: a fresh clone has to be built first.</summary>
    [Fact]
    public void A_missing_mesh_or_script_stops_the_archive()
    {
        using var temp = new TempDirectory();
        var workspace = Built(temp);
        File.Delete(workspace.GlassPath(TotemCatalog.All[0]));
        temp.File("source", "repo", "src", "Papyrus", "B.psc");

        var refusal = Assert.Throws<BuildException>(() => ReleasePackager.Package(workspace, "1.2.3"));

        Assert.Contains("Meshes/UFTP/Hunt.nif", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("Scripts/B.pex", refusal.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(workspace.ArtifactsDirectory));
    }

    /// <summary>A copy of a script of SkyUI would break every menu of the player.</summary>
    [Fact]
    public void A_script_of_another_mod_is_reported()
    {
        using var temp = new TempDirectory();
        var workspace = Built(temp);
        temp.File("source", "repo", "src", "Papyrus", "Stubs", "SKI_ConfigBase.psc");
        Assert.Empty(ScriptCompiler.Foreign(workspace));

        temp.File("pex", "repo", "dist", Workspace.ModName, "Scripts", "SKI_ConfigBase.pex");

        Assert.EndsWith("SKI_ConfigBase.pex", Assert.Single(ScriptCompiler.Foreign(workspace)), StringComparison.Ordinal);
    }

    [Fact]
    public void Deploy_writes_one_mod_folder_and_only_what_changed()
    {
        using var temp = new TempDirectory();
        var workspace = Built(temp);
        var mods = temp.Dir("mods");
        temp.File("other", "mods", "Another mod", "Another.esp");

        var first = Mo2Deployer.Deploy(workspace, mods);
        var second = Mo2Deployer.Deploy(workspace, mods);

        Assert.Equal(Path.Combine(mods, Workspace.ModName), first.Folder);
        Assert.Equal(TotemCatalog.All.Count + 4, first.Written);
        Assert.Equal(0, second.Written);
        Assert.Equal("other", File.ReadAllText(Path.Combine(mods, "Another mod", "Another.esp")));
    }

    [Fact]
    public void Writes_outside_the_repository_are_refused()
    {
        using var temp = new TempDirectory();
        var fs = new SafeFs(temp.Dir("repo"));

        Assert.Throws<BuildException>(() => fs.WriteAllText(Path.Combine(temp.Path, "repo-other", "a.txt"), "x"));
        Assert.Throws<BuildException>(() => fs.WriteAllText(Path.Combine(temp.Path, "repo", "..", "a.txt"), "x"));
    }

    [Fact]
    public void Version_is_a_semver_triplet() => Assert.Matches(@"^\d+\.\d+\.\d+$", ModVersion.Current);
}
