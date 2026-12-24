using System.Text;
using TotemPlaceholders.Papyrus;

namespace TotemPlaceholders.Tests;

public class PexHeaderTests
{
    private static readonly byte[] Fixed = [0xFA, 0x57, 0xC0, 0xDE, 3, 2, 0, 1, 0, 0, 0, 0, 1, 2, 3, 4];
    private static readonly byte[] Body = [0, 2, 9, 8, 7];

    private static byte[] Pex(string user, string machine) =>
        [.. Fixed, .. Text("A.psc"), .. Text(user), .. Text(machine), .. Body];

    private static byte[] Text(string value) => [0, (byte)value.Length, .. Encoding.ASCII.GetBytes(value)];

    [Fact]
    public void User_and_machine_are_emptied_and_the_rest_is_kept() =>
        Assert.Equal(Pex(string.Empty, string.Empty), PexHeader.Anonymize(Pex("someone", "SOME-PC")));

    [Fact]
    public void An_anonymous_script_is_left_unchanged() =>
        Assert.Equal(Pex(string.Empty, string.Empty), PexHeader.Anonymize(Pex(string.Empty, string.Empty)));

    [Fact]
    public void Another_format_is_refused() =>
        Assert.Throws<BuildException>(() => PexHeader.Anonymize(new byte[32]));

    [Fact]
    public void A_truncated_header_is_refused() =>
        Assert.Throws<BuildException>(() => PexHeader.Anonymize(Pex("someone", "SOME-PC").AsSpan(0, 30)));
}
