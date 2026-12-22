using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Demos.Domain.Politics;

namespace Demos.Game;

/// <summary>
/// Mise en forme des fiches (texte BBCode d'un RichTextLabel) : titres, texte discret, pastilles des pôles, et les mots
/// des lois (sujet d'une brique, valeur d'un curseur, sorte de changement).
/// </summary>
public static class SheetText
{
    // Les trois niveaux de titre (forme des menus, 22 décembre 2026, réglages dans <see cref="UiTheme"/>) : le titre de la page
    // n'est que dans l'en-tête du panneau ; une fiche a des parties (petites majuscules discrètes, sans souligné) et le nom
    // de son élément en gras. Une partie qui a une bulle la porte sur un « (?) » souligné de pointillés, pas sur son titre.

    /// <summary>Le nom de l'élément d'une fiche (une loi, un groupe, un bâtiment), en gras, tel qu'il s'écrit.</summary>
    public static string Heading(string text) => $"[font_size={UiTheme.ElementSize}][b]{Escape(text)}[/b][/font_size]\n\n";

    /// <summary>Un titre de partie, en tête de la fiche (sans ligne vide avant).</summary>
    public static string Part(string text) => $"{PartTitle(text)}\n";

    public static string Section(string text) => $"\n{PartTitle(text)}\n";

    private static string PartTitle(string text) =>
        $"[font_size={UiTheme.SectionSize}][color=#{UiTheme.Muted.ToHtml(false)}]{Escape(text.ToUpperInvariant())}[/color][/font_size]";

    // La marque d'une bulle sur un titre de partie : le titre reste sans souligné.
    private static string HintMark(string hint) => Hint(Muted("(?)"), hint);

    public static string Muted(string text) => $"[color=#{UiTheme.Muted.ToHtml(false)}]{Escape(text)}[/color]";

    /// <summary>Un texte discret avec une bulle d'aide au survol.</summary>
    public static string Muted(string text, string hint) => Hint(Muted(text), hint);

    /// <summary>Un titre de section avec une bulle d'aide au survol.</summary>
    public static string Section(string text, string hint) => $"\n{PartTitle(text)} {HintMark(hint)}\n";

    /// <summary>
    /// Un titre de section lié au glossaire (17 décembre 2026) : sa bulle d'aide, suivie de la définition du mot ; un clic
    /// ouvre Aide → Glossaire sur ce mot (dans un <see cref="HintText"/>).
    /// </summary>
    public static string Section(string text, string hint, string glossaryId) =>
        GlossaryText.Find(glossaryId) is null
            ? Section(text, hint)
            : $"\n{PartTitle(text)} [url={GlossaryText.LinkPrefix}{glossaryId}]"
              + HintMark(hint + GlossaryText.Tooltip(glossaryId) + "\n(Clic : le glossaire)")
              + "[/url]\n";

    /// <summary>
    /// Des lignes « libellé : valeur » en tableau à deux colonnes (forme des menus, 22 décembre 2026 : la fiche d'un bâtiment
    /// et la page Commandes n'étaient qu'un bloc de phrases) : le libellé discret à gauche, la valeur à droite, qui va à la
    /// ligne. Une ligne sans « : » suit le tableau, en phrase.
    /// </summary>
    public static string Rows(IEnumerable<string> lines) => Rows(lines.Select(Split));

    /// <summary>Des paires libellé, valeur (le libellé vide : la valeur seule, en phrase sous le tableau).</summary>
    public static string Rows(IEnumerable<(string Label, string Value)> rows)
    {
        var table = new System.Text.StringBuilder();
        var after = new List<string>();
        foreach (var (label, value) in rows)
        {
            if (label.Length == 0)
            {
                after.Add(Escape(value));
                continue;
            }
            table.Append($"[cell padding=0,2,18,2]{Muted(label)}[/cell][cell expand=1 padding=0,2,0,2]{Escape(value)}[/cell]");
        }
        var text = table.Length > 0 ? $"[table=2]{table}[/table]\n" : "";
        return after.Count == 0 ? text : text + (text.Length > 0 ? "\n" : "") + string.Join("\n", after);
    }

    // « Libellé : valeur » coupé au premier « : » ; une phrase sans libellé reste entière.
    private static (string Label, string Value) Split(string line)
    {
        var colon = line.IndexOf(" : ", System.StringComparison.Ordinal);
        return colon > 0 && colon <= 48 ? (line[..colon], line[(colon + 3)..]) : ("", line);
    }

    /// <summary>Un mot lié au glossaire (bulle de sa définition, glossaire au clic).</summary>
    public static string Term(string text, string glossaryId) => GlossaryText.Link(text, glossaryId);

    /// <summary>
    /// Une bulle d'aide au survol d'un texte BBCode déjà mis en forme. Le texte de la bulle ne peut contenir ni
    /// guillemet ni crochet (ils fermeraient la balise) : ils sont remplacés.
    /// </summary>
    public static string Hint(string bbcode, string hint) =>
        $"[hint=\"{hint.Replace("\"", "'").Replace("[", "(").Replace("]", ")")}\"]{bbcode}[/hint]";

    /// <summary>Le carré de couleur du propriétaire d'un bâtiment (État, SCOP, privé), avec son nom au survol.</summary>
    public static string OwnerSquare(Ownership ownership) =>
        Hint($"[color=#{UiTheme.OwnershipColor(ownership).ToHtml(false)}]■[/color]", ownership switch
        {
            Ownership.Public => "Bâtiment d'État",
            Ownership.Cooperative => "SCOP (coopérative)",
            _ => "Entreprise privée",
        });

    /// <summary>
    /// Le nom affiché d'une structure ; pour un bâtiment, précédé du carré de son propriétaire : « ■ Atelier (Farine) ».
    /// </summary>
    public static string Structure(GameView view, string structureId) =>
        view.OwnershipOf(structureId) is { } ownership
            ? $"{OwnerSquare(ownership)} {Escape(view.NameOf(structureId))}"
            : Escape(view.NameOf(structureId));

    /// <summary>Le logo du pôle (sinon un carré de sa couleur), son nom au survol.</summary>
    public static string Chip(Orientation pole) =>
        Hint(IconRegistry.PoleInline(pole) ?? $"[color=#{UiTheme.PoleColor(pole).ToHtml(false)}]■[/color]",
            $"{pole.Code} : pôle {WorldText.PoleName(pole)}");

    /// <summary>Les logos de plusieurs pôles, suivis de leurs codes : « ■■ EG CO » ; le nom de chaque pôle au survol.</summary>
    public static string Chips(IEnumerable<Orientation> poles)
    {
        var list = poles.Distinct().ToList();
        return list.Count == 0
            ? ""
            : $"{string.Concat(list.Select(Chip))} {string.Join(" ", list.Select(p => Hint(p.Code, $"{p.Code} : pôle {WorldText.PoleName(p)}")))}";
    }

    // Un crochet ouvrant serait lu comme une balise BBCode.
    public static string Escape(string text) => text.Replace("[", "[lb]");

    /// <summary>À qui ou à quoi s'applique une brique, en mots.</summary>
    public static string Subject(LawSubject subject) => subject.Kind switch
    {
        SubjectKind.Everyone => "tout le monde",
        SubjectKind.Rank => string.Join(", ", subject.Values.Select(RankName)),
        SubjectKind.Ownership => "entreprises " + string.Join(", ", subject.Values.Select(OwnershipName)),
        SubjectKind.BuildingType => "bâtiments : " + string.Join(", ", subject.Values),
        SubjectKind.Category => "catégories : " + string.Join(", ", subject.Values),
        SubjectKind.Need => "produits de besoin : " + string.Join(", ", subject.Values.Select(NeedName)),
        _ => subject.Value ?? "",
    };

    /// <summary>La valeur d'un curseur selon la famille de la brique : « autorisé », « +20 % », « 2,1 ».</summary>
    public static string Value(BrickFamily family, double value) => family switch
    {
        BrickFamily.Permission => value >= 0.5 ? "autorisé" : "interdit",
        BrickFamily.Modifier => $"{value * 100:+0;−0;0} %",
        _ => $"{value:0.##}",
    };

    public static string ChangeKind(LawChangeKind kind) => kind switch
    {
        LawChangeKind.Enact => "Nouvelle loi",
        LawChangeKind.Amend => "Modification",
        _ => "Abrogation",
    };

    private static string RankName(string rank) => rank switch
    {
        "Workers" => "ouvriers",
        "Intermediate" => "professions intermédiaires",
        "Executives" => "cadres",
        _ => rank,
    };

    private static string OwnershipName(string ownership) => ownership switch
    {
        "Public" => "publiques",
        "Private" => "privées",
        "Cooperative" => "coopératives (SCOP)",
        _ => ownership,
    };

    private static string NeedName(string need) => need switch
    {
        "Food" => "alimentaire",
        "Clothing" => "vestimentaire",
        "Furniture" => "mobilier",
        "Leisure" => "loisirs",
        _ => need,
    };
}
