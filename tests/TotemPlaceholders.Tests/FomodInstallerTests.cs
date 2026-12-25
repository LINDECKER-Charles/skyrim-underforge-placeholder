using System.Text;
using System.Xml.Linq;
using TotemPlaceholders.Packaging;

namespace TotemPlaceholders.Tests;

/// <summary>The installer thanks the player, asks nothing, and installs the whole mod.</summary>
public class FomodInstallerTests
{
    private static readonly string[] ModFiles =
        ["Mod.esp", "Meshes/A/B.nif", "Scripts/A.pex", "Scripts/Source/A.psc", "Seq/Mod.seq"];

    /// <summary>With an installer, a mod manager installs what the installer lists and nothing else.</summary>
    [Fact]
    public void Every_file_of_the_mod_is_installed_where_it_was()
    {
        var items = FomodInstaller.ModuleConfig("1.2.3", ModFiles).Element("requiredInstallFiles")!.Elements().ToList();

        Assert.Equal(
            [("file", "Mod.esp"), ("folder", "Meshes"), ("folder", "Scripts"), ("folder", "Seq")],
            items.Select(i => (i.Name.LocalName, i.Attribute("source")!.Value)));
        Assert.All(items, i => Assert.Equal(i.Attribute("source")!.Value, i.Attribute("destination")!.Value));
    }

    [Fact]
    public void The_only_option_thanks_the_player_and_cannot_be_unticked()
    {
        var config = FomodInstaller.ModuleConfig("1.2.3", ModFiles);

        Assert.Equal(FomodInstaller.BannerPath, config.Element("moduleImage")!.Attribute("path")!.Value);
        Assert.Equal("SelectAll", Assert.Single(config.Descendants("group")).Attribute("type")!.Value);
        var option = Assert.Single(config.Descendants("plugin"));
        Assert.StartsWith("Thank you for installing", option.Element("description")!.Value, StringComparison.Ordinal);
        Assert.Contains(" 1.2.3. ", option.Element("description")!.Value, StringComparison.Ordinal);
        Assert.Equal(FomodInstaller.BannerPath, option.Element("image")!.Attribute("path")!.Value);
        Assert.Equal("Required", Assert.Single(option.Descendants("type")).Attribute("name")!.Value);
    }

    [Fact]
    public void Entries_are_the_same_every_time_and_hold_readable_xml()
    {
        byte[] banner = [1, 2, 3];

        var first = FomodInstaller.Entries("1.2.3", ModFiles, banner);
        var second = FomodInstaller.Entries("1.2.3", ModFiles, banner);

        Assert.Equal([FomodInstaller.InfoPath, FomodInstaller.ModuleConfigPath, FomodInstaller.BannerPath], first.Select(e => e.Path));
        Assert.All(first.Zip(second), pair => Assert.Equal(pair.First.Content, pair.Second.Content));
        var info = XElement.Parse(Encoding.UTF8.GetString(first[0].Content));
        Assert.Equal("HexAnti", info.Element("Author")!.Value);
        Assert.Equal("1.2.3", info.Element("Version")!.Value);
        Assert.Equal("config", XElement.Parse(Encoding.UTF8.GetString(first[1].Content)).Name.LocalName);
        Assert.Same(banner, first[2].Content);
    }
}
