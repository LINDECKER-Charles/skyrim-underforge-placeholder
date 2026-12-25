using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace TotemPlaceholders.Packaging;

/// <summary>
/// FOMOD installer of the release archive (MO2, Vortex): the banner of the mod and a single "Thanks" option, ticked and
/// impossible to untick (<c>SelectAll</c> group, <c>Required</c> plugin). The files of the mod are installed by
/// <c>requiredInstallFiles</c>, listed from the archive itself, exactly as without the installer; the <c>fomod/</c>
/// folder is never installed.
/// </summary>
internal static class FomodInstaller
{
    public const string InfoPath = "fomod/info.xml";
    public const string ModuleConfigPath = "fomod/ModuleConfig.xml";
    public const string BannerPath = "fomod/images/banner.jpg";

    private const string ModName = Workspace.ModName;
    private const string Author = "ShirouEmiya2420";
    private const string Website = "https://www.nexusmods.com/skyrimspecialedition/mods/204948";
    private const string Summary = "Every totem still to bring back to the Underforge waits on its stand as a glass cast.";
    private const string ThanksOption = "Thanks";
    private const string SchemaLocation = "http://qconsulting.ca/fo3/ModConfig5.0.xsd";

    private static readonly XNamespace Xsi = "http://www.w3.org/2001/XMLSchema-instance";

    /// <summary>Entries that follow the mod files in the archive.</summary>
    /// <param name="modFiles">Paths of the mod files in the archive, separated by <c>/</c>.</param>
    /// <param name="banner">JPEG shown by the installer.</param>
    public static IReadOnlyList<(string Path, byte[] Content)> Entries(string version, IEnumerable<string> modFiles, byte[] banner) =>
    [
        (InfoPath, Serialize(Info(version))),
        (ModuleConfigPath, Serialize(ModuleConfig(version, modFiles))),
        (BannerPath, banner),
    ];

    public static XElement Info(string version) =>
        new(
            "fomod",
            new XElement("Name", ModName),
            new XElement("Author", Author),
            new XElement("Version", version),
            new XElement("Website", Website),
            new XElement("Description", Summary));

    public static XElement ModuleConfig(string version, IEnumerable<string> modFiles) =>
        new(
            "config",
            new XAttribute(XNamespace.Xmlns + "xsi", Xsi.NamespaceName),
            new XAttribute(Xsi + "noNamespaceSchemaLocation", SchemaLocation),
            new XElement("moduleName", ModName),
            new XElement("moduleImage", new XAttribute("path", BannerPath)),
            new XElement("requiredInstallFiles", InstalledItems(modFiles)),
            new XElement(
                "installSteps",
                new XAttribute("order", "Explicit"),
                new XElement(
                    "installStep",
                    new XAttribute("name", ThanksOption),
                    new XElement("optionalFileGroups", new XAttribute("order", "Explicit"), ThanksGroup(version)))));

    private static XElement ThanksGroup(string version) =>
        new(
            "group",
            new XAttribute("name", ThanksOption),
            new XAttribute("type", "SelectAll"),
            new XElement(
                "plugins",
                new XAttribute("order", "Explicit"),
                new XElement(
                    "plugin",
                    new XAttribute("name", ThanksOption),
                    new XElement("description", $"Thank you for installing {ModName} {version}. Good hunting to you and the Companions!"),
                    new XElement("image", new XAttribute("path", BannerPath)),
                    new XElement("typeDescriptor", new XElement("type", new XAttribute("name", "Required"))))));

    /// <summary>One <c>file</c> per file at the root of the archive, one <c>folder</c> per top-level folder.</summary>
    private static IEnumerable<XElement> InstalledItems(IEnumerable<string> modFiles) =>
        modFiles
            .Select(path => path.Split('/'))
            .Select(segments => (Name: segments[0], IsFolder: segments.Length > 1))
            .Distinct()
            .Select(item => new XElement(
                item.IsFolder ? "folder" : "file",
                new XAttribute("source", item.Name),
                new XAttribute("destination", item.Name)));

    private static byte[] Serialize(XElement root)
    {
        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = true,
            NewLineChars = "\r\n",
        };
        using var buffer = new MemoryStream();
        using (var writer = XmlWriter.Create(buffer, settings))
        {
            root.Save(writer);
        }

        return buffer.ToArray();
    }
}
