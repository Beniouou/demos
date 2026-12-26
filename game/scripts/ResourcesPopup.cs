using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Godot;

namespace Demos.Game;

/// <summary>
/// Le volet « Ressources » de la barre du haut (décidé le 8 décembre 2026) : il se déroule au clic, et seulement au clic.
/// Pour le lieu de la barre (toute la nation ou une commune, flèches pour changer ; 26 décembre 2026), son argent et chaque produit stocké,
/// rangé par famille, en trois colonnes : le stock de l'État, celui de la commune, et le privé et les SCOP.
/// </summary>
public partial class ResourcesPopup : PopupPanel
{
    private readonly GameView _view = null!;
    private readonly BarPlace _place = null!;
    private readonly Label _title = null!;
    private readonly Label _fund = null!;
    private readonly Tree _tree = null!;
    private readonly Dictionary<string, TreeItem> _items = [];
    private string _shape = "";
    private double _sinceRefresh;

    // Quatre fois par seconde suffit : la liste ne bouge qu'au rythme des journées.
    private const double RefreshEvery = 0.25;

    public ResourcesPopup(GameView view, BarPlace place)
    {
        _view = view;
        _place = place;
        AddThemeStyleboxOverride("panel", UiTheme.BarPopup());
        Size = new Vector2I(560, 460);

        var margin = UiTheme.Margin(8);
        AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);
        margin.AddChild(column);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        column.AddChild(header);
        header.AddChild(StepButton("◀", -1));
        _title = UiTheme.Title("");
        header.AddChild(_title);
        header.AddChild(StepButton("▶", +1));
        header.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _fund = UiTheme.Caption("");
        header.AddChild(_fund);

        column.AddChild(UiTheme.Caption("Stocks du lieu choisi, par propriétaire. L'État achète au prix du marché ce qu'il prend au stock de la commune."));

        _tree = new Tree
        {
            HideRoot = true,
            Columns = 4,
            FocusMode = Control.FocusModeEnum.None,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(540, 380),
        };
        var headers = new[] { "Produit", "État", "Commune", "Privé et SCOP" };
        for (var i = 0; i < headers.Length; i++)
        {
            _tree.SetColumnTitle(i, headers[i]);
            _tree.SetColumnExpand(i, i == 0);
            if (i > 0)
                _tree.SetColumnCustomMinimumWidth(i, 100);
        }
        _tree.SetColumnTitlesVisible(true);
        _tree.AddThemeColorOverride("font_color", UiTheme.Text);
        _tree.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        column.AddChild(_tree);

        AboutToPopup += () => { _sinceRefresh = RefreshEvery; _shape = ""; };
    }

    // Constructeur sans paramètre requis par Godot pour le rechargement C#
    public ResourcesPopup() { }

    private Button StepButton(string text, int direction)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += () =>
        {
            _place.Step(_view.CommuneNames(), direction);
            _shape = "";
            _sinceRefresh = RefreshEvery;
        };
        return button;
    }

    public override void _Process(double delta)
    {
        if (!Visible)
            return;
        _sinceRefresh += delta;
        if (_sinceRefresh < RefreshEvery)
            return;
        _sinceRefresh = 0;
        Refresh();
    }

    private void Refresh()
    {
        var communeId = _place.CommuneId(_view.CommuneNames());
        var resources = communeId is null ? _view.NationResources() : _view.CommuneResources(communeId);
        _title.Text = communeId is null ? PlaceOption.NationName : resources.CommuneName;
        _fund.Text = communeId is null ? $"Trésor de l'État {_view.TreasuryBalance:N0}" : $"Caisse {resources.Fund:N0} · Trésor de l'État {_view.TreasuryBalance:N0}";

        var shape = communeId + "|" + string.Join(",", resources.Products.Select(p => p.ProductId).OrderBy(id => id));
        if (shape != _shape)
        {
            _shape = shape;
            Build(resources);
        }
        foreach (var line in resources.Products)
        {
            if (!_items.TryGetValue(line.ProductId, out var item))
                continue;
            Set(item, 1, line.State);
            Set(item, 2, line.Commune);
            Set(item, 3, line.Private);
        }
    }

    private void Build(CommuneResourcesView resources)
    {
        _items.Clear();
        _tree.Clear();
        var root = _tree.CreateItem();
        if (resources.Products.Count == 0)
        {
            var empty = _tree.CreateItem(root);
            empty.SetText(0, "Aucun stock dans ce lieu.");
            empty.SetCustomColor(0, UiTheme.Muted);
            return;
        }

        foreach (var (family, lines) in ProductFamilies.Group(_view, resources.Products, l => l.ProductId,
                     l => ProductFamilies.NameOfProduct(_view, l.ProductId)))
        {
            var familyItem = _tree.CreateItem(root);
            familyItem.SetText(0, $"{ProductFamilies.NameOf(family)} ({lines.Count})");
            familyItem.SetCustomColor(0, UiTheme.Accent);
            foreach (var line in lines)
            {
                var item = _tree.CreateItem(familyItem);
                item.SetText(0, ProductFamilies.NameOfProduct(_view, line.ProductId));
                if (IconRegistry.GetProductIcon(line.ProductId, 18) is { } icon)
                {
                    item.SetIcon(0, icon);
                    item.SetIconMaxWidth(0, 36);
                }
                for (var c = 1; c < 4; c++)
                    item.SetTextAlignment(c, HorizontalAlignment.Right);
                _items[line.ProductId] = item;
            }
        }
    }

    private static void Set(TreeItem item, int column, double quantity)
    {
        var text = quantity > 0.5 ? $"{quantity:N0}" : "—";
        if (item.GetText(column) != text)
            item.SetText(column, text);
        item.SetCustomColor(column, quantity > 0.5 ? UiTheme.Text : UiTheme.Muted);
    }
}
