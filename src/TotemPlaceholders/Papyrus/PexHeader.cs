using System.Buffers.Binary;

namespace TotemPlaceholders.Papyrus;

/// <summary>
/// Header of a compiled Skyrim script (big-endian): magic, version, game and compilation time (16 bytes), then three
/// length-prefixed strings: source file, user and machine. The compiler fills the last two from the session it runs in;
/// the game never reads them.
/// </summary>
internal static class PexHeader
{
    private const uint Magic = 0xFA57C0DE;
    private const int FixedLength = 16;

    /// <summary>The same script with empty user and machine names; everything else is kept byte for byte.</summary>
    public static byte[] Anonymize(ReadOnlySpan<byte> pex)
    {
        if (pex.Length < FixedLength || BinaryPrimitives.ReadUInt32BigEndian(pex) != Magic)
        {
            throw new BuildException("En-tête .pex inattendu : ce n'est pas un script Skyrim compilé.");
        }

        var user = SkipString(pex, FixedLength);
        var body = SkipString(pex, SkipString(pex, user));
        return [.. pex[..user], 0, 0, 0, 0, .. pex[body..]];
    }

    private static int SkipString(ReadOnlySpan<byte> pex, int offset)
    {
        var end = offset + sizeof(ushort);
        if (end <= pex.Length)
        {
            end += BinaryPrimitives.ReadUInt16BigEndian(pex[offset..]);
        }

        return end <= pex.Length ? end : throw new BuildException("En-tête .pex tronqué.");
    }
}
