using nifly;
using TotemPlaceholders.Meshes;
using TotemPlaceholders.Verification;

namespace TotemPlaceholders.Tests;

public class GlassTests
{
    private const string Colour = @"textures\a.dds", Normal = @"textures\a_n.dds";

    /// <summary>A totem as the game makes them, with a second shape: a body, and what tells the game about it.</summary>
    private static byte[] Item(ushort? alphaFlags = null)
    {
        using var nif = new NifFile();
        nif.CreateNamedBSFadeNode(NiVersion.getSSE(), "Item");
        var header = nif.GetHeader();
        AddShape(nif, "Item:0", 0);
        AddShape(nif, "Item:1", 100);
        if (alphaFlags is { } flags)
        {
            using var alpha = new NiAlphaProperty { flags = flags, threshold = 200 };
            foreach (var shape in nif.GetShapes())
            {
                shape.SetAlphaPropertyRef(header.AddBlock(alpha.Clone()));
            }
        }

        var root = nif.GetRootNode();
        using var bsx = new BSXFlags { name = new NiStringRef("BSX"), integerData = 0xC2 };
        root.extraDataRefs.AddBlockRef(header.AddBlock(bsx.Clone()));

        using var marker = new BSInvMarker { name = new NiStringRef("INV") };
        root.extraDataRefs.AddBlockRef(header.AddBlock(marker.Clone()));

        using var hull = new bhkBoxShape { radius = 0.05f };
        using var body = new bhkRigidBodyT { shapeRef = new NiBlockRefbhkShape(header.AddBlock(hull.Clone())), collisionFilter = new HavokFilter { layer = 4 }, collisionFilterCopy = new HavokFilter { layer = 4 }, mass = 10, motionSystem = 3, qualityType = 4 };
        using var collision = new bhkCollisionObject { flags = 129 };
        collision.bodyRef.index = header.AddBlock(body.Clone());
        collision.targetRef.index = header.GetBlockID(root);
        root.collisionRef.index = header.AddBlock(collision.Clone());
        return Save(nif);
    }

    private static void AddShape(NifFile nif, string name, float z)
    {
        using var corners = new vectorVector3([new(0, 0, z), new(10, 0, z), new(0, 10, z)]);
        using var normals = new vectorVector3([new(0, 0, 1), new(0, 0, 1), new(0, 0, 1)]);
        using var faces = new vectorTriangle([new(0, 1, 2)]);
        using var uvs = new vectorVector2([new(0, 0), new(1, 0), new(0, 1)]);
        var shape = nif.CreateShapeFromData(name, corners, faces, uvs, normals);
        nif.SetTextureSlot(shape, Colour, 0);
        nif.SetTextureSlot(shape, Normal, 1);

        using var gold = new Color4(1, 0.85f, 0, 1);
        using var paint = new vectorColor4([gold, gold, gold]);
        shape.SetVertexColors(true);
        nif.SetColorsForShape(shape, paint);
        var shader = Shader(nif, shape);
        shader.shaderFlags2 |= GlassMesh.VertexColours;
        shader.specularColor = new Vector3(0.96f, 0.86f, 0.55f);
    }

    private static BSLightingShaderProperty Shader(NifFile nif, NiShape shape) =>
        (BSLightingShaderProperty)nif.GetHeader().GetBlockById(nif.GetHeader().GetBlockID(nif.GetShader(shape)));

    private static byte[] Save(NifFile nif)
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Dir(), "item.nif");
        Assert.Equal(0, nif.Save(path));
        return File.ReadAllBytes(path);
    }

    [Fact]
    public void An_item_is_not_glass() => Assert.NotEmpty(GlassVerifier.Verify("item", Item()));

    /// <summary>The crosshair goes through: a click can only reach the receptacle of the game.</summary>
    [Fact]
    public void Glass_has_nothing_that_a_click_could_meet()
    {
        using var nif = new NifFile(new vectoruchar(GlassMesh.Make(Item())));

        Assert.DoesNotContain(GlassMesh.Blocks(nif.GetHeader()), b => b is bhkRefObject or NiCollisionObject or BSXFlags or BSInvMarker);
        Assert.True(nif.GetRootNode().collisionRef.IsEmpty());
        Assert.Equal(0u, nif.GetRootNode().extraDataRefs.GetSize());
    }

    [Fact]
    public void A_body_left_behind_is_reported()
    {
        using var nif = new NifFile(new vectoruchar(GlassMesh.Make(Item())));
        var header = nif.GetHeader();
        using var hull = new bhkBoxShape();
        using var body = new bhkRigidBody { shapeRef = new NiBlockRefbhkShape(header.AddBlock(hull.Clone())) };
        using var collision = new bhkCollisionObject();
        collision.bodyRef.index = header.AddBlock(body.Clone());
        nif.GetRootNode().collisionRef.index = header.AddBlock(collision.Clone());

        Assert.Contains("collision restante", Assert.Single(GlassVerifier.Verify("glass", Save(nif))), StringComparison.Ordinal);
    }

    /// <summary>The game follows it whatever the flags say.</summary>
    [Fact]
    public void An_animation_left_behind_is_reported()
    {
        using var nif = new NifFile(new vectoruchar(GlassMesh.Make(Item())));
        using var clock = new BSLightingShaderPropertyFloatController();
        var header = nif.GetHeader();
        var shader = Shader(nif, nif.GetShapes()[0]);
        shader.controllerRef.index = header.AddBlock(clock.Clone());

        Assert.Contains(GlassVerifier.Verify("glass", Save(nif)), p => p.Contains("BSLightingShaderPropertyFloatController", StringComparison.Ordinal));
    }

    [Fact]
    public void Glass_keeps_the_relief_of_the_item_and_none_of_its_colours()
    {
        var glass = GlassMesh.Make(Item());

        Assert.Empty(GlassVerifier.Verify("glass", glass));
        using var nif = new NifFile(new vectoruchar(glass));
        Assert.Equal(2, nif.GetShapes().Count);
        Assert.All(nif.GetShapes(), s =>
        {
            Assert.Equal(GlassMesh.Picture, nif.GetTexturePathByIndex(s, 0), ignoreCase: true);
            Assert.Equal(Normal, nif.GetTexturePathByIndex(s, 1), ignoreCase: true);
            Assert.False(s.HasVertexColors());
            Assert.Equal(GlassMesh.Blended, nif.GetAlphaProperty(s).flags);
        });
    }

    [Fact]
    public void A_picture_left_behind_is_reported() => AssertColourIsReported((nif, shape) => nif.SetTextureSlot(shape, Colour, 0));

    [Fact]
    public void A_golden_shine_left_behind_is_reported() => AssertColourIsReported((nif, shape) => Shader(nif, shape).specularColor = new Vector3(0.96f, 0.86f, 0.55f));

    [Fact]
    public void Paint_left_behind_is_reported() => AssertColourIsReported((nif, shape) =>
    {
        shape.SetVertexColors(true);
        Shader(nif, shape).shaderFlags2 |= GlassMesh.VertexColours;
    });

    private static void AssertColourIsReported(Action<NifFile, NiShape> bringBack)
    {
        using var nif = new NifFile(new vectoruchar(GlassMesh.Make(Item())));
        bringBack(nif, nif.GetShapes()[0]);

        Assert.Contains("couleurs", Assert.Single(GlassVerifier.Verify("glass", Save(nif))), StringComparison.Ordinal);
    }

    /// <summary>Otherwise the holes of the picture would show as a pane.</summary>
    [Fact]
    public void A_shape_cut_out_by_its_picture_stays_so()
    {
        var glass = GlassMesh.Make(Item(alphaFlags: 0x12EC));

        Assert.Empty(GlassVerifier.Verify("glass", glass));
        using var nif = new NifFile(new vectoruchar(glass));
        Assert.All(nif.GetShapes(), s =>
        {
            Assert.Equal(Colour, nif.GetTexturePathByIndex(s, 0), ignoreCase: true);
            Assert.Equal(GlassMesh.BlendedAndCut, nif.GetAlphaProperty(s).flags);
            Assert.Equal((byte)(200 * GlassMesh.Opacity), nif.GetAlphaProperty(s).threshold);
        });
    }
}
