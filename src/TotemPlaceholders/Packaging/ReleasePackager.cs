using System.IO.Compression;
using TotemPlaceholders.Totems;

namespace TotemPlaceholders.Packaging;

/// <summary>
/// Release archive of the built mod folder, followed by the installer that thanks the player (see
/// <see cref="FomodInstaller"/>). Entries are sorted and dated alike: the same files give the same archive with a given
/// .NET runtime.
/// </summary>
internal static class ReleasePackager
{
    public const string ChecksumsFileName = "SHA256SUMS.txt";
    public static readonly DateTimeOffset EntryTimestamp = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static string ArchiveFileName(string version) => $"{Workspace.PluginName}-{version}.zip";

    /// <summary>Files of the mod folder, relative to it, separated by <c>/</c>.</summary>
    public static IReadOnlyList<string> Files(Workspace workspace)
    {
        var dist = workspace.DistDirectory;
        var files = Directory.Exists(dist) ? FilesIn(dist) : [];
        var needed = new[] { workspace.PluginPath, workspace.SequencePath }
            .Concat(TotemCatalog.All.Select(workspace.GlassPath))
            .Concat(Papyrus.ScriptCompiler.Sources(workspace).Select(s => Papyrus.ScriptCompiler.PexPath(workspace, s)))
            .Select(f => Relative(dist, f));
        var missing = needed.Except(files, StringComparer.OrdinalIgnoreCase).ToList();
        return missing.Count == 0 ? files : throw BuildException.WithDetails("Dossier du mod incomplet, lancer d'abord la commande build :", missing);
    }

    public static IReadOnlyList<string> FilesIn(string folder) =>
        [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(f => Relative(folder, f)).Order(StringComparer.Ordinal)];

    /// <returns>The archive and its SHA-256.</returns>
    public static (string Path, string Sha256) Package(Workspace workspace, string version)
    {
        var name = ArchiveFileName(version);
        var files = Files(workspace);
        if (!File.Exists(workspace.BannerPath))
        {
            throw new BuildException($"{Relative(workspace.RepoRoot, workspace.BannerPath)} absent : bannière de l'installeur.");
        }

        var archive = Zip(
            files.Select(f => (f, File.ReadAllBytes(Path.Combine(workspace.DistDirectory, f))))
                .Concat(FomodInstaller.Entries(version, files, File.ReadAllBytes(workspace.BannerPath))));
        var sha256 = FileHash.Sha256(archive);
        var path = Path.Combine(workspace.ArtifactsDirectory, name);
        workspace.Fs.WriteAllBytes(path, archive);
        workspace.Fs.WriteAllText(Path.Combine(workspace.ArtifactsDirectory, ChecksumsFileName), $"{sha256.ToLowerInvariant()}  {name}\n");
        return (path, sha256);
    }

    private static byte[] Zip(IEnumerable<(string Name, byte[] Content)> files)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in files)
            {
                var entry = zip.CreateEntry(name, CompressionLevel.SmallestSize);
                entry.LastWriteTime = EntryTimestamp;
                using var stream = entry.Open();
                stream.Write(content);
            }
        }

        return buffer.ToArray();
    }

    private static string Relative(string folder, string file) => Path.GetRelativePath(folder, file).Replace(Path.DirectorySeparatorChar, '/');
}
