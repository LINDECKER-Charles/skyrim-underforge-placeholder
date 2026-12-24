using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using TotemPlaceholders.Deployment;
using TotemPlaceholders.Game;
using TotemPlaceholders.Meshes;
using TotemPlaceholders.Packaging;
using TotemPlaceholders.Papyrus;
using TotemPlaceholders.Plugins;
using TotemPlaceholders.Totems;
using TotemPlaceholders.Verification;

namespace TotemPlaceholders.Cli;

internal sealed record CliArguments(string? Game, string? Mods);

/// <summary>One method for each verb of the command line.</summary>
internal sealed class Commands(Workspace workspace, CliArguments arguments)
{
    /// <summary>An expected failure is a message and exit code 1.</summary>
    public static int Run(CliArguments arguments, Func<Commands, int> verb)
    {
        try
        {
            return verb(new Commands(Workspace.Locate(), arguments));
        }
        catch (BuildException ex)
        {
            Log.Error(ex.Message);
            return 1;
        }
    }

    public int Build()
    {
        var game = GameFolder.Locate(arguments.Game);
        using var master = game.OpenMaster();
        var cache = master.ToImmutableLinkCache();

        Log.Step("Socles de l'Underforge");
        var stands = StandReader.ReadStands(cache);
        var anchor = StandReader.ReadAnchor(cache);
        Log.Ok($"{stands.Count} totems et leurs emplacements lus dans {Vanilla.Skyrim.FileName}");

        Log.Step("Meshes en verre");
        var meshes = game.ReadMeshes(stands.Select(s => s.Model));
        workspace.Fs.RecreateDirectory(workspace.GlassDirectory);
        foreach (var stand in stands)
        {
            workspace.Fs.WriteAllBytes(workspace.GlassPath(stand.Totem), GlassMesh.Make(meshes[stand.Model]));
        }

        Log.Ok($"{stands.Count} meshes dans {Relative(workspace.GlassDirectory)}");

        Log.Step("Plugin");
        PluginBuilder.Write(PluginBuilder.Build(stands, anchor), workspace);
        Log.Ok(Relative(workspace.PluginPath));

        Log.Step("Scripts Papyrus");
        Log.Ok($"{ScriptCompiler.Build(workspace, game)} scripts compilés");
        return Verify();
    }

    /// <summary>Checks the built mod folder. Needs no game.</summary>
    public int Verify()
    {
        Log.Step("Vérification");
        ReleasePackager.Files(workspace);
        using var plugin = SkyrimMod.CreateFromBinaryOverlay(new ModPath(workspace.PluginPath), SkyrimRelease.SkyrimSE);
        var sources = ScriptCompiler.Sources(workspace);
        var problems = PluginVerifier.Verify(plugin, sources.Select(ScriptSource.Read).ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase))
            .Concat(TotemCatalog.All.SelectMany(t => GlassVerifier.Verify(t.Mesh, File.ReadAllBytes(workspace.GlassPath(t)))))
            .Concat(ScriptCompiler.Foreign(workspace).Select(s => $"{Relative(s)} : script étranger au mod"))
            .Concat(File.ReadAllBytes(workspace.SequencePath).SequenceEqual(PluginBuilder.Sequence(plugin)) ? [] : [$"{Relative(workspace.SequencePath)} : quêtes de départ inexactes"])
            .Concat(sources.Where(IsStale).Select(s => $"{Path.GetFileName(s)} : modifié depuis sa compilation"))
            .ToList();
        foreach (var problem in problems)
        {
            Log.Error(problem);
        }

        if (problems.Count > 0)
        {
            return 1;
        }

        Log.Ok($"{plugin.EnumerateMajorRecords().Count()} records, aucun du jeu modifié ; {TotemCatalog.All.Count} meshes ; {sources.Count} scripts");
        return 0;
    }

    public int Package()
    {
        if (Verify() != 0)
        {
            return 1;
        }

        Log.Step("Archive");
        var (path, sha256) = ReleasePackager.Package(workspace, ModVersion.Current);
        Log.Ok($"{Relative(path)} (SHA-256 {sha256.ToLowerInvariant()})");
        return 0;
    }

    public int Deploy()
    {
        if (Verify() != 0)
        {
            return 1;
        }

        Log.Step("Dépôt dans MO2");
        var (folder, written, leftovers) = Mo2Deployer.Deploy(workspace, arguments.Mods);
        Log.Ok($"{folder} : {written} fichier(s) écrit(s)");
        foreach (var leftover in leftovers)
        {
            Log.Warn($"{leftover} ne vient pas de cette version : à supprimer s'il vient d'une ancienne");
        }

        Log.Info($"Reste à activer « {Workspace.ModName} » dans MO2.");
        return 0;
    }

    /// <summary>Prints the version and nothing else.</summary>
    public static int Version()
    {
        Console.WriteLine(ModVersion.Current);
        return 0;
    }

    // The build copies a source next to its script once compiled. Line endings may differ after a checkout.
    private bool IsStale(string source)
    {
        var compiled = Path.Combine(workspace.ScriptSourcesDirectory, Path.GetFileName(source));
        return !File.Exists(compiled) || !File.ReadLines(source).SequenceEqual(File.ReadLines(compiled), StringComparer.Ordinal);
    }

    private string Relative(string path) => Path.GetRelativePath(workspace.RepoRoot, path);
}
