using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using TotemPlaceholders.Game;
using TotemPlaceholders.Plugins;
using TotemPlaceholders.Totems;

namespace TotemPlaceholders.Verification;

/// <summary>Reads the built plugin back and checks its contract. Needs neither the game nor the Creation Kit.</summary>
internal static class PluginVerifier
{
    private const int Persistent = 0x400, InitiallyDisabled = 0x800;
    private const string Prefix = "UFTP_", StandScript = "UFTP_Stand";

    /// <param name="sources">Every script the mod ships, by name.</param>
    public static IReadOnlyList<string> Verify(ISkyrimModGetter plugin, IReadOnlyDictionary<string, ScriptSource> sources)
    {
        var records = plugin.EnumerateMajorRecords().ToList();
        return [.. Header(plugin), .. Records(plugin, records), .. Placeholders(records), .. Clicks(records), .. Properties(records, sources)];
    }

    private static IEnumerable<string> Header(ISkyrimModGetter plugin)
    {
        if (!plugin.ModHeader.Flags.HasFlag(SkyrimModHeader.HeaderFlag.Small))
        {
            yield return "drapeau ESL absent";
        }

        if (plugin.ModHeader.Stats.Version is not (> 1.695f and < 1.705f))
        {
            yield return $"en-tête {plugin.ModHeader.Stats.Version:0.00} au lieu de {PluginBuilder.HeaderVersion:0.00}";
        }

        if (!plugin.ModHeader.MasterReferences.Select(m => m.Master).SequenceEqual([Vanilla.Skyrim]))
        {
            yield return "seul master attendu : Skyrim.esm";
        }
    }

    private static IEnumerable<string> Records(ISkyrimModGetter plugin, List<IMajorRecordGetter> records)
    {
        var ids = records.Select(r => r.FormKey).ToHashSet();
        foreach (var record in records)
        {
            if (record.FormKey.ModKey != plugin.ModKey)
            {
                yield return $"{Describe(record)} : modifie un record du jeu";
            }

            if (record.FormKey.ID is < FormIds.Min or > FormIds.Max)
            {
                yield return $"{Describe(record)} : hors de la plage ESL";
            }

            if (record.EditorID?.StartsWith(Prefix, StringComparison.Ordinal) != true)
            {
                yield return $"{Describe(record)} : EditorID sans préfixe {Prefix}";
            }

            foreach (var link in record.EnumerateFormLinks().Where(l => l.FormKey.ModKey == plugin.ModKey && !ids.Contains(l.FormKey)))
            {
                yield return $"{Describe(record)} : lié à {link.FormKey}, absent du plugin";
            }
        }
    }

    /// <summary>Each totem has its glass and its stand, which a script can hold and which nobody sees before it says so.</summary>
    private static IEnumerable<string> Placeholders(List<IMajorRecordGetter> records)
    {
        var references = records.OfType<IPlacedObjectGetter>().ToDictionary(r => r.FormKey.ID);
        for (var i = 0; i < TotemCatalog.All.Count; i++)
        {
            foreach (var (id, what) in new[] { (FormIds.GlassReference(i), "verre"), (FormIds.StandReference(i), "socle") })
            {
                if (!references.TryGetValue(id, out var reference))
                {
                    yield return $"{TotemCatalog.All[i].Name} : {what} absent";
                }
                else if ((reference.MajorRecordFlagsRaw & (Persistent | InitiallyDisabled)) != (Persistent | InitiallyDisabled))
                {
                    yield return $"{TotemCatalog.All[i].Name} : {what} à rendre persistant et désactivé au départ";
                }
            }
        }
    }

    /// <summary>
    /// Nothing of ours may keep a click from the base game. The glass is a static, which cannot be activated. What can be
    /// is a stand, twin of a receptacle of the game, whose script hands the click over to that very receptacle.
    /// </summary>
    private static IEnumerable<string> Clicks(List<IMajorRecordGetter> records)
    {
        var statics = records.OfType<IStaticGetter>().Select(s => s.FormKey).Append(Vanilla.XMarker).ToHashSet();
        var pairs = TotemCatalog.All.Select((t, i) => (Stand: FormIds.StandReference(i), Totem: t)).ToDictionary(p => p.Stand, p => p.Totem);
        foreach (var reference in records.OfType<IPlacedObjectGetter>().Where(r => !statics.Contains(r.Base.FormKey)))
        {
            if (!pairs.TryGetValue(reference.FormKey.ID, out var totem))
            {
                yield return $"{Describe(reference)} : objet activable en plus des socles";
                continue;
            }

            if (reference.Primitive is not { Type: PlacedPrimitive.TypeEnum.Box } || reference.CollisionLayer != StandReader.NonCollidable)
            {
                yield return $"{totem.Name} : le socle doit être une boîte sur la couche {StandReader.NonCollidable}, comme l'emplacement du jeu";
            }

            var links = reference.VirtualMachineAdapter?.Scripts.Where(s => s.Name == StandScript).SelectMany(s => s.Properties).OfType<IScriptObjectPropertyGetter>()
                .ToDictionary(p => p.Name, p => p.Object.FormKey) ?? [];
            if (links.GetValueOrDefault("Receptacle") != Vanilla.Form(totem.Receptacle) || links.GetValueOrDefault("Totem") != Vanilla.Form(totem.Reference))
            {
                yield return $"{totem.Name} : le socle ne rend pas le clic à son emplacement et à son totem";
            }
        }

        foreach (var stand in records.OfType<IActivatorGetter>().Where(a => a.Model is not null))
        {
            yield return $"{Describe(stand)} : un socle n'a pas de modèle, son verre est à part";
        }
    }

    private static IEnumerable<string> Properties(List<IMajorRecordGetter> records, IReadOnlyDictionary<string, ScriptSource> sources)
    {
        foreach (var (owner, script) in Scripts(records).Where(s => s.Script.Name != SkyUi.PlayerAliasScript))
        {
            if (!sources.TryGetValue(script.Name, out var source))
            {
                yield return $"{owner} : script {script.Name} sans source";
                continue;
            }

            var filled = script.Properties.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var unknown in filled.Except(source.Properties, StringComparer.OrdinalIgnoreCase))
            {
                yield return $"{owner} : {script.Name} ne déclare pas {unknown}";
            }

            foreach (var empty in source.Properties.Except(filled, StringComparer.OrdinalIgnoreCase))
            {
                yield return $"{owner} : {script.Name}.{empty} n'est pas rempli";
            }
        }
    }

    private static IEnumerable<(string Owner, IScriptEntryGetter Script)> Scripts(IEnumerable<IMajorRecordGetter> records)
    {
        foreach (var record in records)
        {
            var scripts = record switch
            {
                IQuestGetter { VirtualMachineAdapter: { } quest } => quest.Scripts.Concat(quest.Aliases.SelectMany(a => a.Scripts)),
                IPlacedObjectGetter { VirtualMachineAdapter: { } reference } => reference.Scripts,
                _ => [],
            };
            foreach (var script in scripts)
            {
                yield return (Describe(record), script);
            }
        }
    }

    private static string Describe(IMajorRecordGetter record) => $"{record.EditorID ?? record.Registration.Name} [{record.FormKey.IDString()}]";
}
