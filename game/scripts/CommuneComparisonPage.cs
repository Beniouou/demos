using System.Linq;
using Demos.Application;
using Godot;

namespace Demos.Game;

/// <summary>
/// Société → Comparatif des communes (décidé le 17 décembre 2026, Socle « Lecture de la nation ») : toutes les communes dans un tableau,
/// une colonne par chiffre (<see cref="ComparisonColumn"/>), triable au clic sur l'en-tête, les communes épinglées en tête
/// (★ dans la première colonne). Double-clic sur une ligne : le menu Communes sur elle. La commune du menu Communes est
/// en couleur. En lecture seule ; calcul dans <see cref="CommuneComparison"/>, textes dans <see cref="ComparisonText"/>.
/// </summary>
public partial class CommuneComparisonPage : VBoxContainer, IMenuPage
{
    private const int PinColumn = 0;

    private readonly GameView _view = null!;
    private readonly CommunePins _pins = null!;
    private readonly TrendHistory _trends = null!;
    private readonly CommuneFocus _focus = null!;
    private readonly System.Action<string> _open = null!;
    private readonly Tree _table = null!;
    private ComparisonColumn _sort = ComparisonColumn.Residents;
    private bool _descending = true;
    private string _shown = "";
    private System.DateOnly _day;

    public CommuneComparisonPage(GameView view, CommunePins pins, TrendHistory trends, CommuneFocus focus, System.Action<string> open)
    {
        _view = view;
        _pins = pins;
        _trends = trends;
        _focus = focus;
        _open = open;
        AddThemeConstantOverride("separation", 8);

        var intro = new Label { Text = ComparisonText.Intro, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        intro.AddThemeColorOverride("font_color", UiTheme.Muted);
        AddChild(intro);

        var columns = System.Enum.GetValues<ComparisonColumn>();
        _table = new Tree
        {
            Columns = columns.Length + 1,
            HideRoot = true,
            ColumnTitlesVisible = true,
            SelectMode = Tree.SelectModeEnum.Single,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            FocusMode = FocusModeEnum.None,
        };
        _table.SetColumnTitle(PinColumn, "★");
        _table.SetColumnTitleTooltipText(PinColumn, ComparisonText.PinTooltip);
        _table.SetColumnExpand(PinColumn, false);
        _table.SetColumnCustomMinimumWidth(PinColumn, 32);
        foreach (var column in columns)
        {
            var index = (int)column + 1;
            _table.SetColumnTitleTooltipText(index, ComparisonText.Tooltip(column));
            _table.SetColumnExpand(index, true);
            _table.SetColumnExpandRatio(index, column == ComparisonColumn.Name ? 4 : 2);
            _table.SetColumnClipContent(index, true);
            if (column == ComparisonColumn.Name)
                _table.SetColumnCustomMinimumWidth(index, 200); // 200 px : le nom entier, la page a la largeur large du panneau (forme des menus, 22 décembre 2026 ; avant 140, puis 190).

            _table.SetColumnTitleAlignment(index, column == ComparisonColumn.Name ? HorizontalAlignment.Left : HorizontalAlignment.Right);
        }
        _table.ColumnTitleClicked += (column, _) => SortBy((int)column);
        _table.CellSelected += OnCellSelected;
        _table.ItemActivated += () =>
        {
            if (_table.GetSelected()?.GetMetadata(PinColumn).AsString() is { Length: > 0 } id)
                CallDeferred(MethodName.OpenCommune, id);
        };
        AddChild(_table);
        _pins.Changed += Invalidate;
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public CommuneComparisonPage() { }

    public override void _ExitTree()
    {
        if (_pins is not null)
            _pins.Changed -= Invalidate;
    }

    private void Invalidate() => _shown = "";

    private void SortBy(int column)
    {
        if (column == PinColumn)
            return;
        var chosen = (ComparisonColumn)(column - 1);
        // Un second clic inverse l'ordre ; une nouvelle colonne trie du plus grand au plus petit (les noms de A à Z).
        _descending = chosen == _sort ? !_descending : chosen is not (ComparisonColumn.Name or ComparisonColumn.MainPole);
        _sort = chosen;
        _shown = "";
    }

    /// <summary>Trie par une colonne (clic sur l'indicateur de la barre du haut, 26 décembre 2026).</summary>
    public void SortOn(ComparisonColumn column, bool descending)
    {
        _sort = column;
        _descending = descending;
        _shown = "";
    }

    private void OnCellSelected()
    {
        if (_table.GetSelectedColumn() != PinColumn || _table.GetSelected()?.GetMetadata(PinColumn).AsString() is not { Length: > 0 } id)
            return;
        // Le clic sur ★ change l'épingle ; le tableau se refait à l'image suivante.
        CallDeferred(MethodName.TogglePin, id);
    }

    private void TogglePin(string id) => _pins.Toggle(id);

    private void OpenCommune(string id) => _open(id);

    public void Refresh()
    {
        // Les chiffres changent une fois par jour : le tableau ne se refait qu'au jour suivant, au tri ou à l'épingle.
        var key = $"{_sort}|{_descending}|{string.Join(",", _pins.Ids)}|{_focus.Id}";
        if (key == _shown && _day == _view.Today)
            return;
        _shown = key;
        _day = _view.Today;

        var rows = CommuneComparison.Sort(
            CommuneComparison.Rows(_view.Communes(), _pins, _trends.CommuneResidentsChange, _view.LegitimacyLedger().Gains),
            _sort, _descending);

        foreach (var column in System.Enum.GetValues<ComparisonColumn>())
        {
            var arrow = column == _sort ? (_descending ? " ▼" : " ▲") : "";
            _table.SetColumnTitle((int)column + 1, ComparisonText.Title(column) + arrow);
        }

        _table.Clear();
        var root = _table.CreateItem();
        foreach (var row in rows)
        {
            var item = _table.CreateItem(root);
            item.SetText(PinColumn, row.Pinned ? "★" : "☆");
            item.SetTooltipText(PinColumn, row.Pinned ? ComparisonText.UnpinTooltip : ComparisonText.PinTooltip);
            item.SetCustomColor(PinColumn, row.Pinned ? UiTheme.Accent : UiTheme.Muted);
            item.SetTextAlignment(PinColumn, HorizontalAlignment.Center);
            item.SetMetadata(PinColumn, row.Id);

            Set(item, ComparisonColumn.Name, row.Name, row.Id == _focus.Id ? $"{row.Name} : la commune choisie" : "Double-clic : les pages de la commune (Économie → Unités de production)");
            if (row.Id == _focus.Id)
                item.SetCustomColor((int)ComparisonColumn.Name + 1, UiTheme.Accent);
            Set(item, ComparisonColumn.Residents, ComparisonText.Residents(row));
            Set(item, ComparisonColumn.Unemployment, $"{row.Unemployment:P0}");
            Set(item, ComparisonColumn.Needs, $"{row.Needs:P0}");
            Set(item, ComparisonColumn.FreeHousing, ComparisonText.FreeHousing(row));
            if (row.FreeHousing < 0)
                item.SetCustomColor((int)ComparisonColumn.FreeHousing + 1, UiTheme.Danger);
            Set(item, ComparisonColumn.Fund, $"{row.Fund:N0}");
            if (row.Fund <= 0)
                item.SetCustomColor((int)ComparisonColumn.Fund + 1, UiTheme.Danger);
            Set(item, ComparisonColumn.TaxRate, $"{row.TaxRate:P2}");
            Set(item, ComparisonColumn.Storage, ComparisonText.Storage(row), ComparisonText.StorageTooltip(row));
            Set(item, ComparisonColumn.Adhesion, $"{row.Adhesion:P0}");
            Set(item, ComparisonColumn.MainPole, ComparisonText.MainPole(row), ComparisonText.MainPoleTooltip(row));
            if (row.MainPole is { } pole)
                item.SetCustomColor((int)ComparisonColumn.MainPole + 1, UiTheme.PoleColor(pole));
        }
    }

    private static void Set(TreeItem item, ComparisonColumn column, string text, string? tooltip = null)
    {
        var index = (int)column + 1;
        item.SetText(index, text);
        item.SetTextAlignment(index, column == ComparisonColumn.Name ? HorizontalAlignment.Left : HorizontalAlignment.Right);
        item.SetTooltipText(index, tooltip ?? text);
    }
}
