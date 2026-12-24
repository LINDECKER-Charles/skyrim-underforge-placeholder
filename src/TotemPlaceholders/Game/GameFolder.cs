using Mutagen.Bethesda;
using Mutagen.Bethesda.Archives;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using TotemPlaceholders.Deployment;

namespace TotemPlaceholders.Game;

/// <summary>Installation of Skyrim Special Edition: only ever read.</summary>
internal sealed record GameFolder(string Path)
{
    public const string GameName = "Skyrim Special Edition";
    private const string MeshArchives = "Skyrim - Meshes*.bsa";

    public string Data => System.IO.Path.Combine(Path, "Data");

    public string PapyrusCompiler => System.IO.Path.Combine(Path, "Papyrus Compiler", "PapyrusCompiler.exe");

    /// <summary>Sources of the scripts of the game, installed by the Creation Kit.</summary>
    public string ScriptsZip => System.IO.Path.Combine(Data, "Scripts.zip");

    /// <param name="path">Null: the one that Mod Organizer 2 manages.</param>
    public static GameFolder Locate(string? path)
    {
        path ??= Mo2Instance.Agreed(GameName, i => i.GamePath);
        if (path is null)
        {
            throw new BuildException("Dossier de Skyrim Special Edition introuvable : passer --game <dossier>.");
        }

        var folder = new GameFolder(System.IO.Path.GetFullPath(path));
        return File.Exists(System.IO.Path.Combine(folder.Data, Vanilla.Skyrim.FileName))
            ? folder
            : throw new BuildException($"{Vanilla.Skyrim.FileName} introuvable dans {folder.Data}.");
    }

    public ISkyrimModDisposableGetter OpenMaster() =>
        SkyrimMod.CreateFromBinaryOverlay(new ModPath(System.IO.Path.Combine(Data, Vanilla.Skyrim.FileName)), SkyrimRelease.SkyrimSE);

    /// <summary>Meshes of the base game, straight from its archives: a loose file may come from a mod.</summary>
    /// <param name="models">Paths as records write them, under <c>meshes\</c>.</param>
    public IReadOnlyDictionary<string, byte[]> ReadMeshes(IEnumerable<string> models)
    {
        var wanted = models.ToDictionary(ArchivePath, m => m, StringComparer.OrdinalIgnoreCase);
        var found = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var archive in Directory.EnumerateFiles(Data, MeshArchives).Order(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var file in Archive.CreateReader(GameRelease.SkyrimSE, archive).Files)
            {
                if (wanted.TryGetValue(file.Path.ToString().Replace('/', '\\'), out var model))
                {
                    found[model] = file.GetBytes();
                }
            }
        }

        var missing = wanted.Values.Where(m => !found.ContainsKey(m)).ToList();
        return missing.Count == 0 ? found : throw BuildException.WithDetails("Meshes absents des archives du jeu :", missing);
    }

    private static string ArchivePath(string model) => @"meshes\" + model.Replace('/', '\\');
}
