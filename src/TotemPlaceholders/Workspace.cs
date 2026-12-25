using TotemPlaceholders.Totems;

namespace TotemPlaceholders;

/// <summary>Well-known paths of the repository, and names of what the mod folder holds.</summary>
internal sealed record Workspace(string RepoRoot)
{
    public const string SolutionFileName = "UnderforgeTotemPlaceholders.slnx";
    public const string ModName = "Underforge Totem Placeholders";
    public const string PluginName = "UnderforgeTotemPlaceholders";
    public const string PluginFileName = PluginName + ".esp";

    private const string GlassFolder = "UFTP";

    /// <summary>Git-ignored scratch area.</summary>
    public string WorkDirectory => Path.Combine(RepoRoot, "work");

    public string BuildDirectory => Path.Combine(WorkDirectory, "build");

    public string PapyrusWorkDirectory => Path.Combine(WorkDirectory, "papyrus");

    public string VanillaSourcesDirectory => Path.Combine(PapyrusWorkDirectory, "vanilla");

    public string PapyrusSourceDirectory => Path.Combine(RepoRoot, "src", "Papyrus");

    /// <summary>Scripts of other mods, declared for the compiler. Never compiled nor shipped: a copy of ours would replace the real one.</summary>
    public string PapyrusStubsDirectory => Path.Combine(PapyrusSourceDirectory, "Stubs");

    /// <summary>Built mod folder, which a mod manager installs as is.</summary>
    public string DistDirectory => Path.Combine(RepoRoot, "dist", ModName);

    public string PluginPath => Path.Combine(DistDirectory, PluginFileName);

    /// <summary>Tells the game which quests of the plugin start by themselves, for a save already in progress.</summary>
    public string SequencePath => Path.Combine(DistDirectory, "Seq", PluginName + ".seq");

    public string ScriptsDirectory => Path.Combine(DistDirectory, "Scripts");

    public string ScriptSourcesDirectory => Path.Combine(ScriptsDirectory, "Source");

    public string GlassDirectory => Path.Combine(DistDirectory, "Meshes", GlassFolder);

    /// <summary>Git-ignored output of <c>package</c>.</summary>
    public string ArtifactsDirectory => Path.Combine(RepoRoot, "artifacts");

    /// <summary>Banner of the repository, also shown by the installer of the archive.</summary>
    public string BannerPath => Path.Combine(RepoRoot, "docs", "images", "banner.jpg");

    public SafeFs Fs => new(RepoRoot);

    /// <summary>Glass mesh of a totem, as a record names it.</summary>
    public static string GlassModel(Totem totem) => $@"{GlassFolder}\{totem.Mesh}.nif";

    public string GlassPath(Totem totem) => Path.Combine(GlassDirectory, totem.Mesh + ".nif");

    public static Workspace Locate()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, SolutionFileName)))
                {
                    return new Workspace(dir.FullName);
                }
            }
        }

        throw new BuildException($"Racine du dépôt introuvable ({SolutionFileName}) depuis le dossier courant.");
    }
}
