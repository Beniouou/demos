using System.Linq;
using Godot;

namespace Demos.Game;

/// <summary>
/// Aide → Glossaire (17 décembre 2026, Socle « Lecture de la nation ») : la liste des mots à gauche, par ordre alphabétique,
/// et la fiche du mot choisi à droite, dont les mots voisins sont des liens (un clic passe de l'un à l'autre). Les mots
/// liés de l'interface ouvrent cette page sur eux (<see cref="Show"/>). Textes dans <see cref="GlossaryText"/>.
/// </summary>
public partial class GlossaryPage : HBoxContainer, IMenuPage
{
    private readonly ItemList _terms = null!;
    private readonly HintText _sheet = null!;
    private readonly GlossaryEntry[] _entries = [];

    public GlossaryPage(string? firstId)
    {
        AddThemeConstantOverride("separation", 12);
        _entries = GlossaryText.Entries.OrderBy(e => SortKey(e.Term), System.StringComparer.CurrentCulture).ToArray();

        _terms = new ItemList { CustomMinimumSize = new Vector2(220, 0), SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var entry in _entries)
            _terms.AddItem(entry.Term);
        _terms.ItemSelected += index => ShowEntry(_entries[index]);
        AddChild(_terms);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        AddChild(scroll);
        var margin = UiTheme.Margin(8);
        scroll.AddChild(margin);
        _sheet = new HintText { BbcodeEnabled = true, FitContent = true, SizeFlagsHorizontal = SizeFlags.ExpandFill, SelectionEnabled = false };
        _sheet.AddThemeColorOverride("default_color", UiTheme.Text);
        margin.AddChild(_sheet);

        Show(firstId ?? _entries[0].Id);
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public GlossaryPage() : this(null) { }

    /// <summary>« La Promesse » se range à P.</summary>
    private static string SortKey(string term) => term.StartsWith("La ") ? term[3..] : term;

    /// <summary>Montre la fiche d'un mot (par son identifiant) et le choisit dans la liste.</summary>
    public void Show(string id)
    {
        var index = System.Array.FindIndex(_entries, e => e.Id == id);
        if (index < 0)
            return;
        _terms.Select(index);
        _terms.EnsureCurrentIsVisible();
        ShowEntry(_entries[index]);
    }

    private void ShowEntry(GlossaryEntry entry) =>
        _sheet.Text = GlossaryText.Sheet(entry, UiTheme.ElementSize);

    public void Refresh() { }
}
