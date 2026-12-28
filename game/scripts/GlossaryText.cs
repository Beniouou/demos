using System.Collections.Generic;
using System.Linq;

namespace Demos.Game;

/// <summary>Un mot du glossaire : son identifiant (dans les liens), le mot affiché, sa définition et les mots voisins.</summary>
public sealed record GlossaryEntry(string Id, string Term, string Definition, params string[] SeeAlso);

/// <summary>
/// Le glossaire du joueur (Aide → Glossaire, 17 décembre 2026, Socle « Lecture de la nation ») : les mots de la partie et leur
/// sens, repris du glossaire du document des règles (onglet Socle) pour les mots qui y sont, écrits d'après les règles
/// décidées pour les autres. Un mot de l'interface peut porter un lien vers lui (<see cref="Link"/>) : bulle de la
/// définition au survol, glossaire ouvert sur le mot au clic. Sans Godot (testé dans Demos.Tests) ; aucune règle du jeu ici.
/// </summary>
public static class GlossaryText
{
    /// <summary>Le début des liens du glossaire dans le texte BBCode : « [url=glossaire:legitimite] ».</summary>
    public const string LinkPrefix = "glossaire:";

    // La couleur des mots liés (celle de UiTheme.Accent, recopiée ici pour que le glossaire se teste sans Godot).
    private const string LinkColor = "d9a441";

    public static readonly IReadOnlyList<GlossaryEntry> Entries =
    [
        new("adhesion", "Adhésion",
            "Part des lois qui s'appliquent à une classe qu'elle accepte, de 0 à 1. Une classe qui accepte une loi produit de la légitimité.",
            "legitimite", "aspiration", "classe"),
        new("aspiration", "Aspiration",
            "Ce que veut l'idéologie d'une classe : des lois de son pôle. Elle se mesure par l'adhésion et produit de la légitimité. À ne pas confondre avec le besoin, ce qu'une classe consomme pour vivre.",
            "adhesion", "ideologie", "besoin"),
        new("batiment", "Bâtiment",
            "Structure placée sur la carte qui transforme des matières premières en produits. Son propriétaire est l'État, la commune, une SCOP ou le privé.",
            "emploi", "produit", "matiere-premiere", "scop"),
        new("besoin", "Besoin",
            "Quantité d'une catégorie de produits (se nourrir, s'habiller, se meubler, se distraire) ou de places de logement qu'une classe consomme par jour ; la même pour tous, avec des quantités selon le rang. La part couverte dit si les besoins sont satisfaits.",
            "classe", "rang", "produit"),
        new("caisse", "Caisse de commune",
            "Argent d'une commune, à part du trésor de l'État : elle reçoit l'impôt communal et la dotation, et paie les salaires et les chantiers des bâtiments de la commune.",
            "tresor", "commune"),
        new("charte", "Charte de fondation",
            "Pôle choisi à la fondation d'une commune ; il joue sur les migrations vers elle.",
            "commune", "pole"),
        new("chomage", "Chômage",
            "Part des membres d'une classe (ou d'une commune) qui n'ont pas d'emploi.",
            "emploi", "classe"),
        new("classe", "Classe",
            "Groupe d'individus partageant rang, idéologie et besoins. Dans une commune, une classe forme un groupe local.",
            "rang", "ideologie", "besoin", "adhesion"),
        new("commune", "Commune",
            "Entité politique de base : ses habitants, ses bâtiments, son marché, son stockage et sa caisse. Elle peut être rattachée à une préfecture.",
            "entite-politique", "prefecture", "caisse", "marche"),
        new("emploi", "Emploi",
            "Place de travail d'un bâtiment, occupée par les membres d'une classe ; les emplois pourvus font tourner le bâtiment.",
            "batiment", "chomage"),
        new("entite-politique", "Entité politique",
            "Structure qui gouverne un lieu d'application et vote des lois : la commune, la préfecture, l'État.",
            "commune", "prefecture", "loi"),
        new("etat-terre", "État d'une terre",
            "Ce qui reste du rendement d'une forêt ou d'une terre fertile exploitée : il multiplie la production. Il baisse avec la part occupée de la terre, remonte quand elle n'a plus de bâtiment, et se régénère contre de la légitimité écologiste (EC).",
            "batiment", "legitimite"),
        new("ideologie", "Idéologie",
            "Pôle d'une classe sur chacun des trois axes.",
            "pole", "classe", "aspiration"),
        new("jauge", "Jauge de La Promesse",
            "Mesure de la fidélité de la nation à La Promesse. Restée sous le seuil trop de mois de suite, elle rompt le pacte.",
            "promesse"),
        new("legitimite", "Légitimité",
            "Ressource polaire (un stock par pôle) produite par les classes soumises à des lois qu'elles acceptent ; le joueur la dépense pour agir. Un pôle peut s'endetter en votant une loi à crédit. À ne pas confondre avec l'adhésion.",
            "pole", "adhesion", "loi"),
        new("loi", "Loi",
            "Règle qui produit modificateurs, orientation et autorisations. Elle se compose de briques et entre en vigueur le 1er du mois qui suit son vote.",
            "modificateur", "orientation", "legitimite"),
        new("marche", "Marché",
            "Lieu où les structures privées et coopératives vendent leur production ; l'État et les classes y achètent. Chaque commune a le sien.",
            "commune", "produit"),
        new("matiere-premiere", "Matière première",
            "Ressource extraite, entrée d'un bâtiment.",
            "batiment", "produit"),
        new("modificateur", "Modificateur",
            "Changement additif ou multiplicatif d'une valeur, avec source, cible et portée.",
            "loi"),
        new("orientation", "Orientation",
            "Pôle qu'une loi favorise sur un ou plusieurs axes.",
            "pole", "loi"),
        new("pole", "Pôle",
            "L'un des deux bouts d'un des trois axes politiques : égalitariste (EG) ou ségrégationniste (SE), positiviste (PO) ou écologiste (EC), collectiviste (CO) ou libéral (LI). Chaque pôle a son stock de légitimité.",
            "legitimite", "ideologie", "orientation"),
        new("prefecture", "Préfecture",
            "Entité politique qui regroupe des communes rattachées.",
            "commune", "entite-politique"),
        new("produit", "Produit",
            "Bien ou service consommé par les classes.",
            "besoin", "marche", "matiere-premiere"),
        new("promesse", "La Promesse",
            "Le serment signé au début de la partie : de un à trois axes et des engagements. Un acte qui trahit un engagement fait pâlir l'encre de son article et baisser la jauge.",
            "jauge"),
        new("rang", "Rang",
            "Ouvriers, professions intermédiaires, cadres.",
            "classe", "besoin"),
        new("ressources", "Ressources matérielles",
            "Biens et matières produits par les structures, rangés dans le stockage de leur commune : au stock de l'État, à celui de la commune, et au privé et aux SCOP.",
            "tresor", "commune"),
        new("saison", "Saison",
            "Quart d'année : climat et évolutions lentes (démographie, passages entre classes, recherche). L'économie, elle, se calcule chaque jour."),
        new("scop", "SCOP",
            "Société coopérative : une entreprise qui appartient à ceux qui y travaillent.",
            "batiment", "marche"),
        new("service-commun", "Service commun",
            "Par une loi, les travailleurs du public et les sans-emploi se partagent le travail public et reçoivent des biens gratuits, à la place du salaire et de l'allocation chômage.",
            "emploi", "chomage", "loi", "caisse"),
        new("tresor", "Trésor",
            "Argent de l'État, issu des impôts prélevés chaque jour ; il paie le budget et les bâtiments de l'État.",
            "caisse", "ressources"),
    ];

    private static readonly Dictionary<string, GlossaryEntry> ById = Entries.ToDictionary(e => e.Id);

    /// <summary>Le mot du glossaire de cet identifiant, ou null.</summary>
    public static GlossaryEntry? Find(string id) => ById.GetValueOrDefault(id);

    /// <summary>L'identifiant d'un lien du glossaire (« glossaire:legitimite » → « legitimite »), ou null pour un autre lien.</summary>
    public static string? IdOfLink(string meta) =>
        meta.StartsWith(LinkPrefix, System.StringComparison.Ordinal) ? meta[LinkPrefix.Length..] : null;

    /// <summary>
    /// Un mot de l'interface lié au glossaire, en BBCode : souligné, la définition dans une bulle au survol, le glossaire ouvert
    /// sur ce mot au clic (le texte doit être dans un <c>HintText</c>). Un identifiant inconnu laisse le texte tel quel.
    /// </summary>
    public static string Link(string text, string id)
    {
        if (Find(id) is not { } entry)
            return text;
        var hint = $"{entry.Term} : {entry.Definition}\n(Clic : le glossaire, Aide → Glossaire)"
            .Replace("\"", "'").Replace("[", "(").Replace("]", ")");
        return $"[url={LinkPrefix}{id}][hint=\"{hint}\"][color=#{LinkColor}]{text.Replace("[", "[lb]")}[/color][/hint][/url]";
    }

    /// <summary>
    /// La définition d'un mot, à ajouter à la bulle d'un bouton ou d'un chiffre (barre du haut) ; coupée en lignes de
    /// <see cref="TooltipLine"/> caractères au plus, car la bulle ordinaire de Godot ne va pas à la ligne.
    /// </summary>
    public static string Tooltip(string id) =>
        Find(id) is { } entry ? "\n\n" + Wrap($"{entry.Term} : {entry.Definition}", TooltipLine) : "";

    /// <summary>La longueur des lignes d'une définition dans une bulle ordinaire.</summary>
    public const int TooltipLine = 60;

    /// <summary>Coupe un texte en lignes de <paramref name="width"/> caractères au plus, entre les mots.</summary>
    public static string Wrap(string text, int width)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in text.Split(' '))
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > width)
            {
                lines.Add(line);
                line = word;
            }
            else
                line = line.Length == 0 ? word : $"{line} {word}";
        }
        if (line.Length > 0)
            lines.Add(line);
        return string.Join("\n", lines);
    }

    /// <summary>
    /// La fiche d'un mot dans la page du glossaire : le mot, sa définition, et les mots voisins en liens (bulles
    /// imbriquées : un clic passe d'un mot à l'autre).
    /// </summary>
    public static string Sheet(GlossaryEntry entry, int titleSize)
    {
        var see = entry.SeeAlso.Where(id => Find(id) is not null).Select(id => Link(Find(id)!.Term, id)).ToList();
        return $"[font_size={titleSize}][b]{entry.Term}[/b][/font_size]\n\n{entry.Definition}"
            + (see.Count > 0 ? $"\n\nVoir aussi : {string.Join(", ", see)}" : "");
    }
}
