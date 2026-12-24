using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using TotemPlaceholders.Game;

namespace TotemPlaceholders.Papyrus;

/// <summary>Compiles <c>src/Papyrus/*.psc</c> with the compiler of the Creation Kit, against the sources of the game.</summary>
internal static class ScriptCompiler
{
    private const string FlagsFileName = "TESV_Papyrus_Flags.flg";
    private const string ZipFolder = "Source/Scripts/";
    private const string StampFileName = ".scripts-zip.sha256";
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    public static IReadOnlyList<string> Sources(Workspace workspace) =>
        [.. Directory.EnumerateFiles(workspace.PapyrusSourceDirectory, "*.psc").Order(StringComparer.OrdinalIgnoreCase)];

    public static string PexPath(Workspace workspace, string source) =>
        Path.Combine(workspace.ScriptsDirectory, Path.GetFileNameWithoutExtension(source) + ".pex");

    /// <summary>Scripts of the mod folder that are not ours. Shipped, they would replace those of the game or of another mod.</summary>
    public static IReadOnlyList<string> Foreign(Workspace workspace)
    {
        var ours = Sources(workspace).Select(Path.GetFileNameWithoutExtension).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. Directory.EnumerateFiles(workspace.ScriptsDirectory, "*", SearchOption.AllDirectories).Where(f => !ours.Contains(Path.GetFileNameWithoutExtension(f)))];
    }

    /// <summary>Rebuilds the Scripts folder of the mod: compiled scripts and their sources.</summary>
    public static int Build(Workspace workspace, GameFolder game)
    {
        if (!File.Exists(game.PapyrusCompiler) || !File.Exists(game.ScriptsZip))
        {
            throw new BuildException($"Creation Kit incomplet : {game.PapyrusCompiler} et {game.ScriptsZip} sont nécessaires.");
        }

        var fs = workspace.Fs;
        ExtractVanillaSources(workspace, game);
        fs.RecreateDirectory(workspace.ScriptsDirectory);
        var log = Run(workspace, game);

        var sources = Sources(workspace);
        var missing = sources.Where(s => !File.Exists(PexPath(workspace, s))).ToList();
        if (missing.Count > 0)
        {
            throw BuildException.WithDetails("Compilation Papyrus en échec :", log.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        foreach (var source in sources)
        {
            var pex = PexPath(workspace, source);
            fs.WriteAllBytes(pex, PexHeader.Anonymize(File.ReadAllBytes(pex)));
            fs.CopyIfChanged(source, Path.Combine(workspace.ScriptSourcesDirectory, Path.GetFileName(source)));
        }

        return sources.Count;
    }

    /// <summary>Once for each version of Scripts.zip.</summary>
    private static void ExtractVanillaSources(Workspace workspace, GameFolder game)
    {
        var folder = workspace.VanillaSourcesDirectory;
        var stamp = Path.Combine(folder, StampFileName);
        var sha256 = FileHash.Sha256(game.ScriptsZip);
        if (File.Exists(stamp) && File.ReadAllText(stamp) == sha256)
        {
            return;
        }

        workspace.Fs.RecreateDirectory(folder);
        using var zip = ZipFile.OpenRead(game.ScriptsZip);
        foreach (var entry in zip.Entries.Where(e => e.Name.Length > 0 && e.FullName.Equals(ZipFolder + e.Name, StringComparison.OrdinalIgnoreCase)))
        {
            entry.ExtractToFile(workspace.Fs.Check(Path.Combine(folder, entry.Name)));
        }

        workspace.Fs.WriteAllText(stamp, sha256);
    }

    private static string Run(Workspace workspace, GameFolder game)
    {
        var start = new ProcessStartInfo(game.PapyrusCompiler)
        {
            WorkingDirectory = workspace.PapyrusWorkDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        string[] arguments =
        [
            workspace.PapyrusSourceDirectory, "-all", "-q", "-op",
            $"-f={FlagsFileName}",
            $"-i={workspace.PapyrusSourceDirectory};{workspace.PapyrusStubsDirectory};{workspace.VanillaSourcesDirectory}",
            $"-o={workspace.Fs.Check(workspace.ScriptsDirectory)}",
        ];
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(start) ?? throw new BuildException($"{start.FileName} n'a pas démarré.");
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(Timeout))
            {
                process.Kill(entireProcessTree: true);
                throw new BuildException($"Compilation Papyrus interrompue après {Timeout.TotalSeconds:0} s.");
            }

            return output.GetAwaiter().GetResult() + errors.GetAwaiter().GetResult();
        }
        catch (Win32Exception ex)
        {
            throw new BuildException($"{start.FileName} impossible à lancer : {ex.Message}", ex);
        }
    }
}
