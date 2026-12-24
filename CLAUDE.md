# Underforge Totem Placeholders — brief projet

Petit mod Skyrim SE sans SKSE (menu facultatif avec SkyUI) : dans l'Underforge (Compagnons, Blancherive), chaque socle dont
le totem d'Hircine n'est pas encore revenu le montre en verre ; l'examiner donne son nom et un indice.
`UnderforgeTotemPlaceholders.esp` (ESL, seul master `Skyrim.esm`), préfixe `UFTP_`.

## Le clic : poser un totem doit toujours marcher

Au même endroit, le jeu a son propre emplacement, « Totem Receptacle », activé à l'étape 20 de CR12 : quand le joueur
montre le totem à Aela, parfois dans l'Underforge même. Rien à nous ne doit lui prendre un clic. Trois garanties, dont
aucune ne dépend du rythme des scripts :

1. **Le verre ne reçoit jamais de clic.** C'est un `Static`, que le jeu ne sait pas activer, et son mesh n'a aucun bloc
   Havok : le réticule passe au travers. Il reste donc affiché pendant que l'emplacement attend son totem.
2. **L'indice vient d'un socle à part**, jumeau de l'emplacement du jeu (même boîte, même couche 15, sans modèle),
   désactivé au départ. `UFTP_Keeper` ne l'active que s'il ne voit ni totem ni emplacement actif.
3. **Un clic reçu quand même est rendu au jeu.** Entre l'étape 20 et la relecture suivante (une demi-seconde), les deux
   boîtes peuvent coexister : `UFTP_Stand.OnActivate` relit l'emplacement et le totem, et leur passe l'activation.

Pas d'alias posé sur l'activateur du jeu : avant l'étape 20, il est désactivé et ne reçoit rien. `GlassVerifier` et
`PluginVerifier` refusent un bloc `bhk*`, un objet activable en plus des socles, ou un socle qui sert l'emplacement d'un
autre.

## Règles

- **Aucun record du jeu modifié, aucune écriture sur ses références** : lire `IsEnabled()` et passer `Activate()`, rien
  d'autre. Une cellule éditée annulerait la lumière et la musique d'un autre mod : nos objets naissent dans `UFTP_Room`, aux
  coordonnées de l'Underforge, et `UFTP_Keeper` les y déplace.
- **FormIDs figés** (`Plugins/FormIds.cs`, ordre de `TotemCatalog.All`) : les sauvegardes les gardent. Ajouter à la fin.
- **Aucun fichier du jeu dans git.** Les meshes en verre sont faits à la compilation depuis les archives du jeu :
  ignorés par git, livrés seulement dans l'archive de release.
- Positions, noms, boîtes, ordre et étapes sont lus et contrôlés dans `Skyrim.esm` (`Game/StandReader.cs`), jamais recopiés.
- Aspect du verre (`GlassMesh.cs`) : le même que Thieves Guild Trophy Placeholders, à garder à l'identique.
- Hors du dépôt : lecture seule, sauf `deploy` dans le dossier du mod chez MO2, jamais activé d'office.
- Textes du mod, docs publiques et sources en anglais ; `README.fr.md` et sorties de l'outil en français.

## Pièges du jeu

- « Rapporté » se lit sur le totem (`IsEnabled()`), jamais sur CR12 : cette quête recommence pour chaque totem.
- CR12 ne démarre qu'après C06, avec le sang de la bête, et au hasard parmi les missions d'Aela : l'indice ne promet pas
  qu'elle en parle à la première demande.
- Le joueur entre dans l'Underforge avant de savoir ce qu'est le Cercle : `Hints.Early` ne nomme ni la quête ni Hircine.
- Un joueur guéri a perdu `PlayerHasBeastBlood`, mais une chasse déjà acceptée continue. Des mods ouvrent la chasse à
  tous : l'indice dit « usually », et la chasse en cours passe avant les autres cas.
- `UFTP_Menu` ne se charge pas sans SkyUI : rien d'autre ne doit dépendre de lui. Les scripts de SkyUI ne sont que déclarés,
  dans `src/Papyrus/Stubs/` ; livrés, ils casseraient les menus de tous les mods.

## Commandes

```
dotnet run --project src/TotemPlaceholders -- build     # meshes, plugin et scripts dans dist/, puis verify
dotnet run --project src/TotemPlaceholders -- verify    # relit dist/
dotnet run --project src/TotemPlaceholders -- package   # archive de release dans artifacts/
dotnet run --project src/TotemPlaceholders -- deploy --mods <dossier mods de MO2>
dotnet test --solution UnderforgeTotemPlaceholders.slnx
```

## commit

Carte `chemin → scope` (Conventional Commits en français).

| Chemin | Scope |
|---|---|
| `src/Papyrus/` | `(scripts)` |
| `src/TotemPlaceholders/Totems/` | `(totems)` |
| `src/TotemPlaceholders/Meshes/` | `(meshes)` |
| `src/TotemPlaceholders/Plugins/`, `Game/` | `(plugin)` |
| reste de `src/TotemPlaceholders/` | `(outil)` |
| `tests/` | scope du code testé, sinon `test` |
| `dist/` | `build(dist)` |
| `README.md`, `README.fr.md` | `docs(readme)` |
| `docs/images/`, `tools/visuals/` | `(images)` |
| `docs/nexus/` | `docs(nexus)` |
| autres docs | `docs` |
| `.github/workflows/`, `.github/dependabot.yml` | `ci` |
| fichiers de build racine, `CLAUDE.md`, `.gitignore`, `.gitattributes` | `build` / `chore` |
