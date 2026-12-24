using nifly;
using TotemPlaceholders.Meshes;

namespace TotemPlaceholders.Verification;

/// <summary>Reads a glass mesh back: see-through, without a colour, and with nothing that the crosshair could meet.</summary>
internal static class GlassVerifier
{
    /// <summary>All that a shape is made of. No collision, no controller, no interpolator, no skin, no particle.</summary>
    private static readonly HashSet<string> Known =
    [
        "BSFadeNode", "NiNode", "BSOrderedNode", "BSTriShape", "BSLightingShaderProperty", "BSShaderTextureSet", "NiAlphaProperty",
    ];

    private const string Havok = "bhk";

    public static IReadOnlyList<string> Verify(string name, byte[] mesh)
    {
        using var nif = new NifFile(new vectoruchar(mesh));
        var problems = new List<string>();
        void Check(bool condition, string problem)
        {
            if (!condition)
            {
                problems.Add($"{name} : {problem}");
            }
        }

        var header = nif.GetHeader();
        var blocks = GlassMesh.Blocks(header).ToList();
        Check(nif.IsValid() && !nif.HasUnknown(), "mesh illisible");

        // A body, of any kind, would let the glass take a click meant for the receptacle of the game.
        var bodies = blocks.Select(b => b.GetBlockName()).Where(b => b.StartsWith(Havok, StringComparison.Ordinal)).Distinct().ToList();
        Check(bodies.Count == 0 && blocks.OfType<NiAVObject>().All(b => b.collisionRef.IsEmpty()), $"collision restante : {string.Join(", ", bodies)}");

        // The game follows the link of a forgotten animation, and crashes; the libraries that read meshes do not notice.
        var foreign = blocks.Select(b => b.GetBlockName()).Distinct().Except(Known).Except(bodies).ToList();
        Check(foreign.Count == 0, $"blocs inattendus : {string.Join(", ", foreign)}");

        var shapes = nif.GetShapes().ToList();
        Check(shapes.Count > 0, "aucune forme");
        foreach (var shape in shapes)
        {
            var shader = header.GetBlockById(header.GetBlockID(nif.GetShader(shape))) as BSLightingShaderProperty;
            Check(shader is not null && Math.Abs(shader.alpha - GlassMesh.Opacity) < 0.001f, $"{shape.name.get()} n'est pas transparent");
            Check(nif.GetAlphaProperty(shape)?.flags is GlassMesh.Blended or GlassMesh.BlendedAndCut, $"{shape.name.get()} n'est pas mélangé au fond");
            Check(nif.GetTexturePathByIndex(shape, 0).Length > 0 && nif.GetTexturePathByIndex(shape, 1).Length > 0, $"{shape.name.get()} a perdu ses textures");
            Check(shader is not null && IsColourless(nif, shape, shader), $"{shape.name.get()} garde les couleurs de l'objet");
        }

        for (uint id = 0; id < blocks.Count; id++)
        {
            using var links = new setNiRef();
            blocks[(int)id].GetChildRefs(links);
            blocks[(int)id].GetPtrs(links);
            Check(links.All(l => l.IsEmpty() || l.index < blocks.Count), $"bloc {id} lié à un bloc absent");
        }

        return problems;
    }

    /// <summary>The picture, the colours painted on the shape and the shine: each of the three can bring the gold back.</summary>
    private static bool IsColourless(NifFile nif, NiShape shape, BSLightingShaderProperty shader)
    {
        var shine = shader.specularColor;
        var isPainted = (shader.shaderFlags2 & GlassMesh.VertexColours) != 0;
        if (shine.x != shine.y || shine.y != shine.z || isPainted != shape.HasVertexColors())
        {
            return false;
        }

        if (nif.GetAlphaProperty(shape)?.flags != GlassMesh.BlendedAndCut)
        {
            return !isPainted && nif.GetTexturePathByIndex(shape, 0).Equals(GlassMesh.Picture, StringComparison.OrdinalIgnoreCase);
        }

        using var colours = new vectorColor4();
        return isPainted && nif.GetColorsForShape(shape, colours) && colours.All(GlassMesh.IsEngraving);
    }
}
