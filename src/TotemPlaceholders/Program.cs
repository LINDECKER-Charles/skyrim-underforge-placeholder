using System.CommandLine;
using TotemPlaceholders.Cli;

var game = new Option<string?>("--game")
{
    Description = "Dossier de Skyrim Special Edition (défaut : celui que gère MO2).",
    Recursive = true,
};
var mods = new Option<string?>("--mods")
{
    Description = "Dossier mods de MO2, pour deploy (défaut : celui de l'instance globale).",
    Recursive = true,
};

var root = new RootCommand("Construit Underforge Totem Placeholders : meshes en verre, plugin et scripts.");
root.Options.Add(game);
root.Options.Add(mods);

void Verb(string name, string description, Func<Commands, int> verb)
{
    var command = new Command(name, description);
    command.SetAction(parse => Commands.Run(new CliArguments(parse.GetValue(game), parse.GetValue(mods)), verb));
    root.Subcommands.Add(command);
}

Verb("build", "Lit le jeu, écrit le mod dans dist/, puis le vérifie.", c => c.Build());
Verb("verify", "Relit dist/ : plugin, meshes et scripts.", c => c.Verify());
Verb("package", "Vérifie puis archive dist/ dans artifacts/, avec SHA256SUMS.txt.", c => c.Package());
Verb("deploy", "Vérifie puis copie dist/ dans le dossier mods de MO2, sans l'activer.", c => c.Deploy());
Verb("version", "Affiche la version du mod.", _ => Commands.Version());

return root.Parse(args).Invoke();
