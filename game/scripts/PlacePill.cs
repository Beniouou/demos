using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Godot;

namespace Demos.Game;

/// <summary>Un lieu que la pastille propose : son identifiant (null pour toute la nation), son nom et son logo.</summary>
public sealed record PlaceOption(string? Id, string Name, Texture2D? Icon = null)
{
    /// <summary>Le nom du lieu « toute la nation », le même sur toutes les pages.</summary>
    public const string NationName = "Toute la nation";

    public static PlaceOption Nation => new(null, NationName, IconRegistry.GetCategoryIcon("Administration", 16));

    public static PlaceOption Commune(string id, string name) =>
        new(id, name, IconRegistry.GetBuildingIcon("mairie", null, 16) ?? IconRegistry.GetCategoryIcon("Administration", 16));
}

/// <summary>
/// Une page qui montre un lieu au choix (toute la nation ou une commune, ou une entité politique pour le Code civil) : le
/// lieu se choisit dans la pastille de l'en-tête du panneau (forme des menus, « Choix du lieu », 22 décembre 2026), plus
/// dans la page. Les filtres propres à une page (organisme, bâtiment) restent dans la page.
/// </summary>
public interface IPlacePage
{
    /// <summary>Les lieux que la page sait montrer, dans l'ordre de la liste.</summary>
    IReadOnlyList<PlaceOption> Places();

    /// <summary>Le lieu montré (null pour toute la nation).</summary>
    string? PlaceId { get; }

    void ChoosePlace(string? id);
}

/// <summary>
/// La liste des communes liée à la commune choisie (<see cref="CommuneFocus"/>) : dans la pastille des pages d'une commune,
/// et nulle part ailleurs (test MenuColumnTests) ; la changer change la commune de toutes ses pages.
/// </summary>
public sealed class FocusMenu
{
    private readonly CommuneFocus _focus;
    private readonly List<string> _ids = [];
    private string _shape = "";

    public OptionButton Button { get; } = new()
    {
        FocusMode = Control.FocusModeEnum.None,
        FitToLongestItem = false,
        ClipText = true,
        TooltipText = "La commune de ces pages : la changer ici la change dans toutes ses pages",
    };

    public FocusMenu(CommuneFocus focus)
    {
        _focus = focus;
        Button.ItemSelected += index =>
        {
            if (index >= 0 && index < _ids.Count)
                _focus.Select(_ids[(int)index]);
        };
    }

    /// <summary>Refait la liste si une commune est fondée ou renommée, et montre la commune choisie.</summary>
    public void Refresh(IReadOnlyList<CommuneView> communes)
    {
        var current = _focus.Current(communes);
        var shape = string.Join(";", communes.Select(c => $"{c.Id}:{c.Name}"));
        if (shape != _shape)
        {
            _shape = shape;
            _ids.Clear();
            Button.Clear();
            foreach (var commune in communes)
            {
                var option = PlaceOption.Commune(commune.Id, commune.Name);
                _ids.Add(commune.Id);
                if (option.Icon is not null)
                    Button.AddIconItem(option.Icon, option.Name);
                else
                    Button.AddItem(option.Name);
            }
            if (communes.Count == 0)
                Button.AddItem("Aucune commune");
        }
        var index = current is null ? -1 : _ids.IndexOf(current.Id);
        if (index >= 0 && Button.Selected != index)
            Button.Select(index);
    }
}

/// <summary>
/// La pastille du lieu, à droite de l'en-tête du panneau, à côté de « Fermer » (forme des menus, 22 décembre 2026) : la
/// même sur toutes les pages qui dépendent d'un lieu. « Toute la nation » seule sur une page de la nation ; la liste des
/// lieux sur une page qui en montre un au choix (<see cref="IPlacePage"/>) ; ◀ commune ▶ sur une page de la commune.
/// Cachée sur une page qui ne dépend d'aucun lieu (Journal, Aide…).
/// </summary>
public partial class PlacePill : PanelContainer
{
    // Même cadre et même taille dans les trois modes (Nation, Commune, Choice) : les listes sont plates, dans le cadre
    // de la pastille, et prennent la place laissée par les flèches (proposition : 300 × 40 px).
    private static readonly Vector2 PillSize = new(300, 40);

    private enum Mode { None, Nation, Commune, Choice }

    private readonly GameView _view = null!;
    private readonly CommuneFocus _focus = null!;
    private readonly FocusMenu _communes = null!;
    private readonly Button _previous = null!;
    private readonly Button _next = null!;
    private readonly Label _nation = null!;
    private readonly OptionButton _choice = null!;
    private readonly List<string?> _choiceIds = [];
    private string _choiceShape = "";
    private IPlacePage? _page;
    private Mode _mode;

    public PlacePill(GameView view, CommuneFocus focus)
    {
        _view = view;
        _focus = focus;
        AddThemeStyleboxOverride("panel", UiTheme.PlacePill());
        CustomMinimumSize = PillSize;
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 4);
        row.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddChild(row);

        _previous = Arrow("◀", "Commune précédente", -1);
        row.AddChild(_previous);

        _nation = new Label { Text = PlaceOption.NationName, VerticalAlignment = VerticalAlignment.Center };
        var nationRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        nationRow.AddThemeConstantOverride("separation", 6);
        if (PlaceOption.Nation.Icon is { } icon)
            nationRow.AddChild(new TextureRect { Texture = icon, StretchMode = TextureRect.StretchModeEnum.KeepCentered });
        nationRow.AddChild(_nation);
        var nationBox = Indent(nationRow);
        nationBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(nationBox);

        _communes = new FocusMenu(focus);
        Inside(_communes.Button);
        row.AddChild(_communes.Button);

        _choice = new OptionButton
        {
            FocusMode = FocusModeEnum.None,
            FitToLongestItem = false,
            ClipText = true,
            TooltipText = "Le lieu que montre la page",
        };
        Inside(_choice);
        _choice.ItemSelected += index =>
        {
            if (_page is not null && index >= 0 && index < _choiceIds.Count)
                _page.ChoosePlace(_choiceIds[(int)index]);
        };
        row.AddChild(_choice);

        _next = Arrow("▶", "Commune suivante", 1);
        row.AddChild(_next);
        Show(Mode.None);
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public PlacePill() { }

    /// <summary>Une page sans lieu : la pastille est cachée.</summary>
    public void ShowNone() => Show(Mode.None);

    /// <summary>Une page de toute la nation : « Toute la nation », sans choix.</summary>
    public void ShowNation() => Show(Mode.Nation);

    /// <summary>Une page de la commune choisie : ◀ liste des communes ▶.</summary>
    public void ShowCommune() => Show(Mode.Commune);

    /// <summary>Une page qui montre un lieu au choix : la liste de ses lieux.</summary>
    public void ShowChoice(IPlacePage page)
    {
        if (!ReferenceEquals(page, _page))
            _choiceShape = "";
        _page = page;
        Show(Mode.Choice);
    }

    /// <summary>Suit la partie (communes fondées, commune choisie, lieu de la page) ; appelé à chaque image.</summary>
    public void Refresh()
    {
        switch (_mode)
        {
            case Mode.Commune:
                var communes = _view.Communes();
                _communes.Refresh(communes);
                _previous.Disabled = _next.Disabled = communes.Count < 2;
                break;
            case Mode.Choice when _page is not null:
                FillChoice(_page);
                break;
        }
    }

    private void Show(Mode mode)
    {
        _mode = mode;
        if (mode != Mode.Choice)
            _page = null;
        Visible = mode != Mode.None;
        _previous.Visible = _next.Visible = _communes.Button.Visible = mode == Mode.Commune;
        _nation.GetParent<Control>().GetParent<Control>().Visible = mode == Mode.Nation;
        _choice.Visible = mode == Mode.Choice;
        Refresh();
    }

    private void FillChoice(IPlacePage page)
    {
        var places = page.Places();
        var shape = string.Join(";", places.Select(p => $"{p.Id}:{p.Name}"));
        if (shape != _choiceShape)
        {
            _choiceShape = shape;
            _choiceIds.Clear();
            _choice.Clear();
            foreach (var place in places)
            {
                _choiceIds.Add(place.Id);
                if (place.Icon is not null)
                    _choice.AddIconItem(place.Icon, place.Name);
                else
                    _choice.AddItem(place.Name);
            }
        }
        var index = _choiceIds.IndexOf(page.PlaceId);
        if (index >= 0 && _choice.Selected != index)
            _choice.Select(index);
        _choice.Disabled = places.Count < 2;
    }

    private Button Arrow(string text, string tooltip, int direction)
    {
        var button = new Button { Text = text, Flat = true, FocusMode = FocusModeEnum.None, TooltipText = tooltip };
        button.Pressed += () => _focus.Step(_view.Communes(), direction);
        return button;
    }

    // Une liste dans la pastille : plate (le cadre est celui de la pastille), elle remplit la place.
    private static void Inside(OptionButton list)
    {
        list.Flat = true;
        list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        list.CustomMinimumSize = Vector2.Zero;
    }

    private static MarginContainer Indent(Control child)
    {
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 8);
        margin.AddThemeConstantOverride("margin_right", 8);
        margin.AddChild(child);
        return margin;
    }
}
