using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Godot;

namespace Demos.Game;

/// <summary>
/// Schéma de la nation (Lecture de la nation, étape 2, décidé et codé le 17 décembre 2026, Socle ; ancien Lois → Tableau
/// politique, menu à lui seul en plein écran depuis le même jour) : un seul écran,
/// en lecture seule, avec les lois en vigueur, les groupes et leur adhésion, les pôles et leur légitimité, les besoins, le
/// budget et le trésor, et les liens que les règles calculent entre eux (<see cref="GameView.PoliticalBoard"/>). En haut,
/// le choix « Toute la nation » ou une commune ; au milieu le dessin (<see cref="PoliticalBoardCanvas"/>) ; en bas la fiche
/// de l'élément choisi et « Voir », qui ouvre sa page. Le tableau ne propose rien (Socle, « Retour au joueur »).
/// </summary>
public partial class PoliticalBoardPage : VBoxContainer, IMenuPage, IPlacePage
{
    private readonly GameView _view = null!;
    private readonly System.Action<string, string> _openTab = null!;
    private readonly OptionButton _scope = null!;
    private readonly PoliticalBoardCanvas _canvas = null!;
    private readonly RichTextLabel _sheet = null!;
    private readonly Button _see = null!;
    private readonly Button _circle = null!;
    private readonly Button _columns = null!;
    private readonly Button _zoom = null!;
    private readonly OptionButton _buildingMenu = null!;
    private readonly List<string?> _buildingIds = [];
    private string? _buildingCategory;
    private readonly List<string?> _scopeIds = [];
    private Dictionary<string, string> _domains = [];
    private PoliticalBoardView? _board;
    private string _shownKey = "";

    public PoliticalBoardPage(GameView view, System.Action<string, string> openTab)
    {
        _view = view;
        _openTab = openTab;
        AddThemeConstantOverride("separation", 6);

        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 10);
        _scope = new OptionButton { TooltipText = PoliticalBoardText.ScopeTooltip, CustomMinimumSize = new Vector2(220, 0), FocusMode = FocusModeEnum.None, Visible = false };
        _scope.ItemSelected += _ => { _shownKey = ""; Refresh(); };
        top.AddChild(_scope);
        // La disposition (cercle à secteurs ou colonnes) et le zoom sur l'élément choisi (17 décembre 2026).
        var layouts = new ButtonGroup();
        _circle = new Button { Text = PoliticalBoardText.Circle, ToggleMode = true, ButtonGroup = layouts, ButtonPressed = true, FocusMode = FocusModeEnum.None, TooltipText = PoliticalBoardText.LayoutTooltip };
        _columns = new Button { Text = PoliticalBoardText.Columns, ToggleMode = true, ButtonGroup = layouts, FocusMode = FocusModeEnum.None, TooltipText = PoliticalBoardText.LayoutTooltip };
        _zoom = new Button { Text = PoliticalBoardText.ZoomButton, ToggleMode = true, FocusMode = FocusModeEnum.None, TooltipText = PoliticalBoardText.ZoomTooltip };
        top.AddChild(_circle);
        top.AddChild(_columns);
        top.AddChild(_zoom);
        var intro = new Label
        {
            Text = PoliticalBoardText.Intro,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center,
        };
        intro.AddThemeColorOverride("font_color", UiTheme.Muted);
        top.AddChild(intro);
        AddChild(top);

        _canvas = new PoliticalBoardCanvas();
        _canvas.SelectionChanged += _ => ShowSheet();
        AddChild(_canvas);
        _circle.Pressed += () => { _canvas.SetLayout(BoardLayout.Circle); ShowSheet(); };
        _columns.Pressed += () => { _canvas.SetLayout(BoardLayout.Columns); ShowSheet(); };
        _zoom.Toggled += on => { _canvas.SetZoom(on); ShowSheet(); };

        var legend = new Label { Text = PoliticalBoardText.Legend, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        legend.AddThemeColorOverride("font_color", UiTheme.Muted);
        legend.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 3);
        AddChild(legend);

        var bottom = new HBoxContainer { CustomMinimumSize = new Vector2(0, 136) };
        bottom.AddThemeConstantOverride("separation", 10);
        _sheet = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = false,
            ScrollActive = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        bottom.AddChild(_sheet);
        _buildingMenu = new OptionButton { Visible = false, FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ShrinkBegin, ClipText = true, CustomMinimumSize = new Vector2(220, 0), TooltipText = PoliticalBoardText.BuildingMenuTooltip };
        _buildingMenu.ItemSelected += index => { if (_buildingCategory is { } category) _canvas.ChooseBuilding(category, _buildingIds[(int)index]); };
        bottom.AddChild(_buildingMenu);
        _see = new Button { Text = PoliticalBoardText.See, SizeFlagsVertical = SizeFlags.ShrinkBegin, Disabled = true, FocusMode = FocusModeEnum.None };
        _see.Pressed += OpenSelected;
        bottom.AddChild(_see);
        AddChild(bottom);
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public PoliticalBoardPage() { }

    public void Refresh()
    {
        UpdateScopes();
        var communeId = _scope.Selected >= 0 && _scope.Selected < _scopeIds.Count ? _scopeIds[_scope.Selected] : null;
        // Les chiffres changent une fois par jour (et au vote d'une loi, au 1er du mois) : le tableau se refait alors seulement.
        var key = $"{communeId}|{_view.Today}|{_view.Laws().Count}";
        if (key == _shownKey && _board is not null)
            return;
        _shownKey = key;
        _domains = _view.LawDomains().ToDictionary(d => d.Id, d => d.Name);
        _board = _view.PoliticalBoard(communeId);
        _canvas.SetBoard(_board, _domains);
        ChooseFromCommandLine();
        ShowSheet();
    }

    private static bool _commandLineRead;
    private static string? _commandLineChoice;

    // Essai : « -- --menu "Schéma de la nation" --tableau pole:CO » choisit un élément dès qu'il est sur le tableau (captures ; les besoins
    // n'y sont qu'après la première journée).
    private void ChooseFromCommandLine()
    {
        if (!_commandLineRead)
        {
            _commandLineRead = true;
            var args = OS.GetCmdlineUserArgs();
            var index = System.Array.IndexOf(args, "--tableau");
            if (index >= 0 && index + 1 < args.Length)
                _commandLineChoice = args[index + 1];
            // « --disposition colonnes » et « --zoom » : la disposition et le zoom (captures).
            var layout = System.Array.IndexOf(args, "--disposition");
            if (layout >= 0 && layout + 1 < args.Length && args[layout + 1] == "colonnes")
            {
                _columns.ButtonPressed = true;
                _canvas.SetLayout(BoardLayout.Columns);
            }
            if (args.Contains("--zoom"))
                _zoom.ButtonPressed = true;
        }
        if (_commandLineChoice is { } node && _canvas.Select(node))
            _commandLineChoice = null;
    }

    // Toute la nation ou une commune, choisie dans la pastille de l'en-tête (forme des menus, 22 décembre 2026) ; le menu de la
    // page, caché, garde le choix.
    public IReadOnlyList<PlaceOption> Places()
    {
        UpdateScopes();
        return _view.CommuneNames().Select(c => PlaceOption.Commune(c.Id, c.Name)).Prepend(PlaceOption.Nation).ToList();
    }

    public string? PlaceId => _scope.Selected >= 0 && _scope.Selected < _scopeIds.Count ? _scopeIds[_scope.Selected] : null;

    public void ChoosePlace(string? id)
    {
        var index = _scopeIds.IndexOf(id);
        if (index < 0 || index == _scope.Selected)
            return;
        _scope.Selected = index;
        _shownKey = "";
    }

    private void UpdateScopes()
    {
        var communes = _view.CommuneNames();
        var ids = communes.Select(c => (string?)c.Id).Prepend(null).ToList();
        if (ids.SequenceEqual(_scopeIds))
            return;
        var chosen = _scope.Selected >= 0 && _scope.Selected < _scopeIds.Count ? _scopeIds[_scope.Selected] : null;
        _scopeIds.Clear();
        _scopeIds.AddRange(ids);
        _scope.Clear();
        _scope.AddItem(PoliticalBoardText.Nation);
        foreach (var (_, name) in communes)
            _scope.AddItem(name);
        _scope.Selected = System.Math.Max(0, _scopeIds.IndexOf(chosen));
        _shownKey = "";
    }

    private void ShowSheet()
    {
        if (_board is null)
            return;
        var selected = _canvas.Selected;
        _sheet.Text = PoliticalBoardText.Sheet(_board, selected, _domains);
        _see.Disabled = selected is null || PoliticalBoardText.Destination(selected) is null;
        UpdateBuildingMenu(selected);
    }

    /// <summary>
    /// Hors des colonnes, le bâtiment d'une catégorie se choisit sous le schéma : le menu montre les bâtiments de la catégorie
    /// choisie (ou de celle du bâtiment choisi).
    /// </summary>
    private void UpdateBuildingMenu(string? selected)
    {
        var category = _canvas.CategoryOf(selected);
        var buildings = category is null ? null : _board?.Categories.FirstOrDefault(c => c.Name == category);
        _buildingMenu.Visible = buildings is not null && (_canvas.Layout != BoardLayout.Columns || _canvas.Zoom);
        if (buildings is null)
            return;
        if (category != _buildingCategory || _buildingIds.Count != buildings.Buildings.Count + 1)
        {
            _buildingCategory = category;
            _buildingIds.Clear();
            _buildingMenu.Clear();
            _buildingMenu.AddItem(PoliticalBoardText.AllBuildings(buildings));
            _buildingIds.Add(null);
            var severalCommunes = _board!.CommuneId is null && buildings.Buildings.Select(b => b.CommuneName).Distinct().Count() > 1;
            foreach (var building in buildings.Buildings)
            {
                _buildingMenu.AddItem(PoliticalBoardText.BuildingItem(building, severalCommunes));
                _buildingIds.Add(building.Id);
            }
        }
        var chosen = _board!.BuildingOf(selected ?? "")?.Id;
        _buildingMenu.Select(System.Math.Max(0, _buildingIds.IndexOf(chosen)));
    }

    private void OpenSelected()
    {
        if (_canvas.Selected is { } node && PoliticalBoardText.Destination(node) is { } target)
            _openTab(target.Menu, target.Tab);
    }
}
