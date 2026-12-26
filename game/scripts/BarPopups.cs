using System.Collections.Generic;
using Demos.Application;
using Godot;

namespace Demos.Game;

/// <summary>
/// Une liste de la barre du haut où l'on choisit une ligne (26 décembre 2026) : elle se remplit à l'ouverture, se refait
/// chaque jour joué, et se ferme au choix.
/// </summary>
public abstract partial class BarListPopup : PopupPanel
{
    private const int RowHeight = 31;
    private const int MaxHeight = 480;

    private readonly GameView _view = null!;
    private readonly int _width;
    private System.DateOnly _day;

    protected Tree Table { get; } = null!;

    protected BarListPopup(GameView view, int width, int columns)
    {
        _view = view;
        _width = width;
        AddThemeStyleboxOverride("panel", UiTheme.BarPopup());
        Table = new Tree
        {
            HideRoot = true,
            Columns = columns,
            FocusMode = Control.FocusModeEnum.None,
            SelectMode = Tree.SelectModeEnum.Row,
        };
        Table.AddThemeColorOverride("font_color", UiTheme.Text);
        Table.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        var margin = UiTheme.Margin(6);
        margin.AddChild(Table);
        AddChild(margin);
        Table.ItemSelected += () =>
        {
            // Le choix attend la fin du clic : l'arbre n'aime pas être refait pendant qu'il choisit une ligne.
            if (Table.GetSelected() is { } item)
                CallDeferred(MethodName.Take, item.GetIndex());
        };
        AboutToPopup += Rebuild;
    }

    protected BarListPopup() { }

    private void Take(int index)
    {
        Hide();
        Choose(index);
    }

    public override void _Process(double delta)
    {
        if (Visible && _view.Today != _day)
            Rebuild();
    }

    private void Rebuild()
    {
        _day = _view.Today;
        Table.Clear();
        var rows = Fill(Table, Table.CreateItem());
        var titles = Table.ColumnTitlesVisible ? 1 : 0;
        Table.CustomMinimumSize = new Vector2(_width, Mathf.Min(MaxHeight, (rows + titles) * RowHeight + 6));
        ResetSize();
    }

    /// <summary>Clique sur une ligne de la liste ouverte (essai « --verifier-barre »).</summary>
    public System.Threading.Tasks.Task PickForTest(int index)
    {
        var area = Table.GetItemAreaRect(Table.GetRoot().GetChild(index), 0);
        return TopBar.ClickAt(this, Table.GlobalPosition + area.Position + new Vector2(40, area.Size.Y / 2));
    }

    /// <summary>Remplit la liste et rend le nombre de lignes.</summary>
    protected abstract int Fill(Tree table, TreeItem root);

    protected abstract void Choose(int index);

    protected static void Number(TreeItem item, int column, string text, bool bad)
    {
        item.SetText(column, text);
        item.SetTextAlignment(column, HorizontalAlignment.Right);
        if (bad)
            item.SetCustomColor(column, UiTheme.Danger);
    }
}

/// <summary>
/// La liste des lieux : toute la nation (son argent est le trésor de l'État), puis chaque commune (sa caisse), avec leurs
/// habitants et l'indicateur choisi. Le trésor s'y lit donc aussi quand la barre montre une commune.
/// </summary>
public partial class PlacePopup : BarListPopup
{
    private readonly GameView _view = null!;
    private readonly BarPlace _place = null!;
    private readonly System.Func<BarIndicator> _indicator = null!;
    private readonly List<string?> _ids = [];

    public PlacePopup(GameView view, BarPlace place, System.Func<BarIndicator> indicator) : base(view, 580, 4)
    {
        _view = view;
        _place = place;
        _indicator = indicator;
        Table.ColumnTitlesVisible = true;
        for (var column = 0; column < 4; column++)
        {
            Table.SetColumnExpand(column, column == 0);
            Table.SetColumnTitleAlignment(column, column == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right);
            if (column > 0)
                Table.SetColumnCustomMinimumWidth(column, column == 3 ? 120 : 95);
        }
        Table.SetColumnClipContent(0, true);
    }

    public PlacePopup() { }

    protected override int Fill(Tree table, TreeItem root)
    {
        var indicator = _indicator();
        table.SetColumnTitle(0, "Lieu");
        table.SetColumnTitle(1, "Habitants");
        table.SetColumnTitle(2, IndicatorText.Name(indicator));
        table.SetColumnTitle(3, "Trésor / Caisse");

        var communes = _view.Communes();
        var shown = _place.CommuneId(_view.CommuneNames());
        _ids.Clear();
        Add(PlaceOption.Nation, PlaceFigures.Of(communes), _view.TreasuryBalance, "Trésor de l'État");
        foreach (var commune in communes)
            Add(PlaceOption.Commune(commune.Id, commune.Name), PlaceFigures.Of([commune]), commune.Fund, $"Caisse de {commune.Name}");
        return _ids.Count;

        void Add(PlaceOption place, PlaceFigures figures, double money, string moneyName)
        {
            _ids.Add(place.Id);
            var item = table.CreateItem(root);
            item.SetText(0, place.Name);
            if (place.Icon is not null)
                item.SetIcon(0, place.Icon);
            if (place.Id == shown)
                item.SetCustomColor(0, UiTheme.Accent);
            Number(item, 1, $"{figures.Residents:N0}", false);
            Number(item, 2, IndicatorText.Value(indicator, figures.Of(indicator)), figures.IsBad(indicator));
            Number(item, 3, $"{money:N0}", money <= 0);
            item.SetTooltipText(3, $"{moneyName} : {money:N0}");
        }
    }

    protected override void Choose(int index)
    {
        if (index >= 0 && index < _ids.Count)
            _place.Show(_ids[index]);
    }
}

/// <summary>Le choix de l'indicateur : les cinq, avec leur valeur dans le lieu montré.</summary>
public partial class IndicatorPopup : BarListPopup
{
    private readonly GameView _view = null!;
    private readonly BarPlace _place = null!;
    private readonly System.Func<BarIndicator> _indicator = null!;
    private readonly System.Action<BarIndicator> _choose = null!;

    public IndicatorPopup(GameView view, BarPlace place, System.Func<BarIndicator> indicator, System.Action<BarIndicator> choose)
        : base(view, 260, 2)
    {
        _view = view;
        _place = place;
        _indicator = indicator;
        _choose = choose;
        Table.SetColumnExpand(1, false);
        Table.SetColumnCustomMinimumWidth(1, 80);
    }

    public IndicatorPopup() { }

    protected override int Fill(Tree table, TreeItem root)
    {
        var figures = TopBar.FiguresOf(_view, _place.CommuneId(_view.CommuneNames()));
        var indicators = System.Enum.GetValues<BarIndicator>();
        foreach (var indicator in indicators)
        {
            var chosen = indicator == _indicator();
            var item = table.CreateItem(root);
            item.SetText(0, $"{(chosen ? "●" : "○")} {IndicatorText.FullName(indicator)}");
            if (chosen)
                item.SetCustomColor(0, UiTheme.Accent);
            Number(item, 1, IndicatorText.Value(indicator, figures.Of(indicator)), figures.IsBad(indicator));
        }
        return indicators.Length;
    }

    protected override void Choose(int index) => _choose((BarIndicator)index);
}
