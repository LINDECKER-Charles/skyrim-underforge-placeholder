#:package Mutagen.Bethesda.Skyrim
#:property PublishAot=false
#:property TreatWarningsAsErrors=false

// Writes what the pictures need, read from the game and from the built mod: the Underforge as Skyrim.esm furnishes it,
// the totems in glass and for real, with the meshes and the textures they name. Everything goes to work/visuals/.
//   dotnet run tools/visuals/export.cs -- <folder of the game> <folder of the repository>
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Archives;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Aspects;
using Mutagen.Bethesda.Skyrim;

const uint Underforge = 0x0165A6;
const int Disabled = 0x800;
var data = Path.Combine(args[0], "Data");
var mod = Path.Combine(args[1], "dist", "Underforge Totem Placeholders");
var output = Path.Combine(args[1], "work", "visuals");

using var game = SkyrimMod.CreateFromBinaryOverlay(new ModPath(Path.Combine(data, "Skyrim.esm")), SkyrimRelease.SkyrimSE);
using var ours = SkyrimMod.CreateFromBinaryOverlay(new ModPath(Path.Combine(mod, "UnderforgeTotemPlaceholders.esp")), SkyrimRelease.SkyrimSE);
var forms = game.ToImmutableLinkCache();
var own = ours.ToImmutableLinkCache();
var cell = game.Cells.SelectMany(b => b.SubBlocks).SelectMany(s => s.Cells).Single(c => c.FormKey.ID == Underforge);
var placed = cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>().ToDictionary(r => r.FormKey);

var objects = placed.Values.Where(IsShown).Select(Describe).OfType<Thing>().ToList();
var totems = ours.EnumerateMajorRecords<IPlacedObjectGetter>()
    .Select(r => (Reference: r, Script: r.VirtualMachineAdapter?.Scripts.FirstOrDefault(s => s.Name == "UFTP_Stand")))
    .Where(t => t.Script is not null)
    .Select(t =>
    {
        FormKey Property(string name) => t.Script!.Properties.OfType<IScriptObjectPropertyGetter>().Single(p => p.Name == name).Object.FormKey;
        string Text(string name) => own.Resolve<IMessageGetter>(Property(name)).Description.String!;
        var glass = own.Resolve<IPlacedObjectGetter>(Property("Glass"));
        var model = own.Resolve<IStaticGetter>(glass.Base.FormKey).Model!;
        return new Totem(Path.GetFileNameWithoutExtension(model.File.GivenPath), Mesh(model)!, Mesh(forms.Resolve<IModeledGetter>(placed[Property("Totem")].Base.FormKey).Model)!,
            Position(glass), Rotation(glass), glass.Scale ?? 1, Text("Hint"), Text("EarlyHint"), Prompt(own.Resolve<IActivatorGetter>(t.Reference.Base.FormKey)), Prompt(forms.Resolve<IActivatorGetter>(placed[Property("Receptacle")].Base.FormKey)));
    })
    .ToList();

var ambient = cell.Lighting?.AmbientColor ?? System.Drawing.Color.Gray;
if (forms.TryResolve<ILightingTemplateGetter>(cell.LightingTemplate.FormKey, out var template) && cell.Lighting?.Inherits.HasFlag(CellLighting.Inherit.AmbientColor) != false)
{
    ambient = template.AmbientColor;
}

Directory.CreateDirectory(output);
File.WriteAllText(Path.Combine(output, "underforge.json"), JsonSerializer.Serialize(
    new { ambient = new[] { ambient.R, ambient.G, ambient.B }.Select(c => (int)c), objects, totems },
    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true }));

var archives = Directory.EnumerateFiles(data, "Skyrim - *.bsa").SelectMany(a => Archive.CreateReader(GameRelease.SkyrimSE, a).Files)
    .GroupBy(f => Clean(f.Path.ToString())).ToDictionary(g => g.Key, g => g.First());
var textures = objects.SelectMany(o => o.Swaps ?? []).SelectMany(s => s.Maps).OfType<string>().ToHashSet();
var missing = new List<string>();
foreach (var mesh in objects.Select(o => o.Model).Concat(totems.SelectMany(t => new[] { t.Glass, t.Real })).OfType<string>().Distinct())
{
    if (Copy(mesh) is { } bytes)
    {
        textures.UnionWith(TexturePath().Matches(Encoding.Latin1.GetString(bytes)).Select(m => Under("textures/", m.Value)!));
    }
}

foreach (var texture in textures)
{
    Copy(texture);
}

Console.WriteLine($"{objects.Count} objects, {totems.Count} totems, {textures.Count} textures, missing: {(missing.Count == 0 ? "none" : string.Join(", ", missing))}");
return 0;

bool IsShown(IPlacedObjectGetter reference)
{
    var parent = reference.EnableParent;
    if (parent is null || !placed.TryGetValue(parent.Reference.FormKey, out var marker))
    {
        return (reference.MajorRecordFlagsRaw & Disabled) == 0;
    }

    return IsShown(marker) != parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent);
}

Thing? Describe(IPlacedObjectGetter reference)
{
    if (reference.Placement is null || !forms.TryResolve<ISkyrimMajorRecordGetter>(reference.Base.FormKey, out var form))
    {
        return null;
    }

    var light = form is ILightGetter l ? new Lamp(l.Radius + (reference.Radius ?? 0), l.FadeValue, [l.Color.R, l.Color.G, l.Color.B]) : null;
    var model = (form as IModeledGetter)?.Model;
    var mesh = Mesh(model) is { } file && !Helper().IsMatch(file) ? file : null;
    var swaps = model?.AlternateTextures?.Select(s => new Swap(s.Name, Maps(s.NewTexture.FormKey))).ToList();
    return mesh is null && light is null ? null
        : new Thing(reference.FormKey.IDString(), form.EditorID ?? "", mesh, Position(reference), Rotation(reference), reference.Scale ?? 1, swaps, light);
}

// What the game writes under the crosshair: the verb, then the name.
static string[] Prompt(IActivatorGetter activator) => [activator.ActivateTextOverride!.String!, activator.Name!.String!];

string?[] Maps(FormKey set) => forms.TryResolve<ITextureSetGetter>(set, out var t)
    ? [Under("textures/", t.Diffuse?.GivenPath), Under("textures/", t.NormalOrGloss?.GivenPath)]
    : [];

byte[]? Copy(string path)
{
    var loose = Path.Combine(mod, path);
    var bytes = File.Exists(loose) ? File.ReadAllBytes(loose) : archives.TryGetValue(path, out var file) ? file.GetBytes() : null;
    if (bytes is null)
    {
        missing.Add(path);
        return null;
    }

    var target = Path.GetFullPath(Path.Combine(output, "data", path));
    if (!target.StartsWith(Path.GetFullPath(output), StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException($"path out of the work folder: {path}");
    }

    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
    File.WriteAllBytes(target, bytes);
    return bytes;
}

static float[] Position(IPlacedObjectGetter r) => [r.Placement!.Position.X, r.Placement.Position.Y, r.Placement.Position.Z];

static float[] Rotation(IPlacedObjectGetter r) => [r.Placement!.Rotation.X, r.Placement.Rotation.Y, r.Placement.Rotation.Z];

static string? Mesh(IModelGetter? model) => Under("meshes/", model?.File.GivenPath);

static string Clean(string path) => path.Trim().Replace('\\', '/').ToLowerInvariant();

static string? Under(string root, string? path)
{
    if (string.IsNullOrWhiteSpace(path))
    {
        return null;
    }

    var clean = Clean(path);
    var at = clean.LastIndexOf(root, StringComparison.Ordinal);
    return at >= 0 ? clean[at..] : root + clean.TrimStart('/');
}

internal sealed record Lamp(float Radius, float Fade, int[] Color);

internal sealed record Swap(string Shape, string?[] Maps);

internal sealed record Thing(string Id, string EditorId, string? Model, float[] Position, float[] Rotation, float Scale, List<Swap>? Swaps, Lamp? Light);

internal sealed record Totem(string Name, string Glass, string Real, float[] Position, float[] Rotation, float Scale, string Hint, string EarlyHint, string[] Prompt, string[] Receptacle);

internal static partial class Program
{
    // Markers of the editor: never seen in game.
    [GeneratedRegex(@"(^|/)(marker|effects/fxcameraattach)|marker[^/]*\.nif$")]
    private static partial Regex Helper();

    [GeneratedRegex(@"[\x20-\x7e]{3,}?\.dds", RegexOptions.IgnoreCase)]
    private static partial Regex TexturePath();
}
