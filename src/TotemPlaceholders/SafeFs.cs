namespace TotemPlaceholders;

/// <summary>
/// Every write of the tool goes through this class: a path is accepted only inside the repository or inside one of
/// the extra roots granted explicitly (the single new MO2 mod folder of <c>deploy</c>). Anything else throws before
/// touching the disk, so a bug can never write into the game, another mod or the MO2 profile.
/// </summary>
internal sealed class SafeFs
{
    private readonly List<string> _roots;

    public SafeFs(string repoRoot) => _roots = [Normalize(repoRoot)];

    /// <summary>Same policy plus one more writable folder.</summary>
    public SafeFs With(string extraRoot)
    {
        var copy = new SafeFs(_roots[0]);
        copy._roots.AddRange(_roots.Skip(1));
        copy._roots.Add(Normalize(extraRoot));
        return copy;
    }

    public bool IsAllowed(string path)
    {
        var full = Normalize(path);
        return _roots.Any(root => full.Equals(root, StringComparison.OrdinalIgnoreCase)
            || full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
    }

    public string Check(string path) =>
        IsAllowed(path)
            ? Path.GetFullPath(path)
            : throw new BuildException($"Écriture refusée hors du dépôt : {path}");

    public void CreateDirectory(string path) => Directory.CreateDirectory(Check(path));

    public void WriteAllBytes(string path, ReadOnlySpan<byte> content)
    {
        var target = Check(path);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        AtomicFile.Write(target, content);
    }

    public void WriteAllText(string path, string content) =>
        WriteAllBytes(path, new System.Text.UTF8Encoding(false).GetBytes(content));

    /// <summary>Copies a file (read from anywhere) to a checked destination; skips identical content.</summary>
    public bool CopyIfChanged(string source, string target)
    {
        var destination = Check(target);
        if (File.Exists(destination) && FileHash.Sha256(destination) == FileHash.Sha256(source))
        {
            return false;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(source, destination, overwrite: true);
        return true;
    }

    /// <summary>Deletes <paramref name="path"/> with its content if present, then creates it empty.</summary>
    public void RecreateDirectory(string path)
    {
        var target = Check(path);
        if (Directory.Exists(target))
        {
            Directory.Delete(target, recursive: true);
        }

        Directory.CreateDirectory(target);
    }

    public void DeleteFile(string path)
    {
        var target = Check(path);
        if (File.Exists(target))
        {
            File.Delete(target);
        }
    }

    private static string Normalize(string path) =>
        Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
