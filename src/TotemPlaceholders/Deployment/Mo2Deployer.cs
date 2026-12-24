using TotemPlaceholders.Game;
using TotemPlaceholders.Packaging;

namespace TotemPlaceholders.Deployment;

/// <summary>
/// Copies the built mod into the mods folder of Mod Organizer 2, the only write outside the repository. The mod is not
/// enabled: modlist.txt and plugins.txt belong to the player.
/// </summary>
internal static class Mo2Deployer
{
    private const string MetaFileName = "meta.ini";

    /// <param name="modsDirectory">Null: the one of the only global instance of MO2 for this game.</param>
    /// <returns>The mod folder, how many files changed in it, and the files that the mod does not have, or no longer.</returns>
    public static (string Folder, int Written, IReadOnlyList<string> Leftovers) Deploy(Workspace workspace, string? modsDirectory)
    {
        var mods = modsDirectory
            ?? Mo2Instance.Agreed(GameFolder.GameName, i => i.ModsDirectory)
            ?? throw new BuildException("Instance de MO2 introuvable ou ambiguë : passer --mods <dossier mods>.");
        if (!Directory.Exists(mods))
        {
            throw new BuildException($"Dossier mods de MO2 introuvable : {mods}");
        }

        var target = Path.Combine(mods, Workspace.ModName);
        var fs = workspace.Fs.With(target);
        try
        {
            var files = ReleasePackager.Files(workspace).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var written = files.Count(f => fs.CopyIfChanged(Path.Combine(workspace.DistDirectory, f), Path.Combine(target, f)));
            var meta = Path.Combine(target, MetaFileName);
            if (!File.Exists(meta))
            {
                fs.WriteAllText(meta, $"[General]\r\ngameName=SkyrimSE\r\nmodid=0\r\nversion={ModVersion.Current}\r\n");
                written++;
            }

            // Reported, not deleted: the player may have put them there.
            return (target, written, [.. ReleasePackager.FilesIn(target).Where(f => f != MetaFileName && !files.Contains(f))]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new BuildException($"Écriture impossible dans {target} (le jeu utilise un fichier ?) : {ex.Message}", ex);
        }
    }
}
