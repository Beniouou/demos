using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Demos.Game.Map;

/// <summary>
/// La barre des modes de carte, en haut à gauche de la carte (décidé le 16 décembre 2026, Socle, « Lecture de la nation ») :
/// un bouton par mode, un seul enfoncé, et la légende du mode choisi en dessous. Sur une carte étroite (menu ouvert), les
/// boutons passent à la ligne (<see cref="FitWidth"/>). « Légitimité ▾ » ouvre en plus la liste de ses trois vues, une seule à
/// la fois (22 décembre 2026).
/// </summary>
public partial class MapModeBar : PanelContainer
{
    private MapCanvas _map = null!;
    private HFlowContainer _row = null!;
    private HFlowContainer _legend = null!;
    private readonly Dictionary<MapMode, Button> _buttons = [];
    private Button _layers = null!;
    private PopupMenu _views = null!;
    private VBoxContainer _column = null!;
    private MapPage? _drop;

    public void Init(MapCanvas map)
    {
        _map = map;
        TooltipText = StatusText.ModeBarTooltip;
        MouseFilter = MouseFilterEnum.Stop;
        AddThemeStyleboxOverride("panel", UiTheme.StatusPanel());

        var column = _column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 2);
        AddChild(column);
        _row = new HFlowContainer();
        _row.AddThemeConstantOverride("h_separation", 2);
        _row.AddThemeConstantOverride("v_separation", 2);
        column.AddChild(_row);

        var group = new ButtonGroup();
        foreach (var (mode, name, tooltip) in MapModes.All)
        {
            var button = new Button
            {
                Text = name,
                TooltipText = tooltip,
                ToggleMode = true,
                ButtonGroup = group,
                FocusMode = FocusModeEnum.None,
                ButtonPressed = mode == MapMode.World,
            };
            button.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
            button.Pressed += () =>
            {
                Choose(mode);
                ChosenByHand?.Invoke(name);
                if (mode == MapMode.Legitimacy)
                    OpenViews();
            };
            _row.AddChild(button);
            _buttons[mode] = button;
        }

        // Les trois vues du mode Légitimité, à choix unique : la liste se referme après le clic.
        _views = new PopupMenu();
        foreach (var (view, name, tooltip) in LegitimacyMap.All)
        {
            _views.AddRadioCheckItem(name, (int)view);
            _views.SetItemTooltip(_views.GetItemIndex((int)view), tooltip);
        }
        _views.IdPressed += id => ChooseView((LegitimacyMapView)(int)id);
        AddChild(_views);
        ShowViewName();

        // Les calques de l'ancien menu Carte (relief, biomes, gisements, politique, production et transport, leur légende)
        // et le recadrage sur la capitale, dans la même barre que les modes (décidé le 21 décembre 2026).
        _row.AddChild(new VSeparator());
        _layers = new Button
        {
            Text = "Calques ▾",
            ToggleMode = true,
            FocusMode = FocusModeEnum.None,
            TooltipText = "Les calques de la carte, à cocher : relief, biomes, gisements, politique, production et transport (touche M).",
        };
        _layers.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
        _layers.Toggled += on =>
        {
            if (on)
                OpenLayers();
            else
                CloseLayers();
        };
        _row.AddChild(_layers);
        var recenter = new Button
        {
            Icon = IconRegistry.GetMenuIcon("Carte", 16),
            FocusMode = FocusModeEnum.None,
            TooltipText = "Recadrer la carte sur la capitale",
        };
        recenter.Pressed += () => _map.CenterOnCapital();
        _row.AddChild(recenter);

        _legend = new HFlowContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        _legend.AddThemeConstantOverride("h_separation", 4);
        column.AddChild(_legend);
    }

    /// <summary>
    /// Donne à la barre sa largeur : celle d'une seule ligne de boutons, ou moins si la carte n'a pas la place (les boutons
    /// et la légende passent alors à la ligne).
    /// </summary>
    public void FitWidth(float room)
    {
        var margins = GetThemeStylebox("panel").GetMinimumSize().X;
        // Les calques ouverts suivent la place de la carte (étroite quand un menu est ouvert).
        if (_drop is not null)
            _drop.CustomMinimumSize = new Vector2(Mathf.Min(LayersWidth, room - margins), LayersHeight);
        var natural = Mathf.Max(OneLine(_row, 2), _legend.Visible ? OneLine(_legend, 4) : 0) + margins;
        Size = new Vector2(Mathf.Min(natural, room), 0);
    }

    /// <summary>La largeur d'un conteneur si tous ses enfants tenaient sur une ligne.</summary>
    private static float OneLine(Container row, int separation)
    {
        var width = 0f;
        var count = 0;
        foreach (var child in row.GetChildren())
        {
            if (child is not Control { Visible: true } control || control.IsQueuedForDeletion())
                continue;
            width += control.GetCombinedMinimumSize().X;
            count++;
        }
        return width + separation * System.Math.Max(0, count - 1);
    }

    /// <summary>Déroule la liste des vues sous le bouton « Légitimité ▾ », la vue active cochée.</summary>
    public void OpenViews()
    {
        foreach (var (view, _, _) in LegitimacyMap.All)
            _views.SetItemChecked(_views.GetItemIndex((int)view), view == _map.LegitimacyView);
        var button = _buttons[MapMode.Legitimacy];
        _views.Position = (Vector2I)(button.GetScreenPosition() + new Vector2(0, button.Size.Y));
        _views.ResetSize();
        _views.Popup();
    }

    private void ChooseView(LegitimacyMapView view)
    {
        _map.SetLegitimacyView(view);
        ShowViewName();
        if (_map.Mode == MapMode.Legitimacy)
            ShowLegend(MapMode.Legitimacy);
    }

    /// <summary>Le bouton porte le nom de la vue active : « Légitimité : Adhésion ▾ ».</summary>
    private void ShowViewName()
    {
        var button = _buttons[MapMode.Legitimacy];
        var (_, name, tooltip) = LegitimacyMap.All.First(v => v.View == _map.LegitimacyView);
        button.Text = $"Légitimité : {name} ▾";
        button.TooltipText = $"{tooltip}\nUn clic ouvre la liste des trois vues.";
    }

    /// <summary>Ouvre ou ferme les calques (bouton « Calques ▾ », touche M).</summary>
    public void ToggleLayers() => _layers.ButtonPressed = !_layers.ButtonPressed;

    /// <summary>Les calques déroulés sous leur bouton : la page de l'ancien menu Carte, reconstruite à chaque ouverture.</summary>
    private void OpenLayers()
    {
        // Sous les boutons et la légende du mode, dans la barre elle-même : elle grandit, et le coin de la carte en tient
        // compte comme pour la légende.
        CloseLayers();
        _drop = new MapPage(_map) { CustomMinimumSize = new Vector2(LayersWidth, LayersHeight) };
        _column.AddChild(_drop);
    }

    private void CloseLayers()
    {
        _drop?.QueueFree();
        _drop = null;
        Size = Vector2.Zero;
    }

    private const float LayersWidth = 360;
    private const float LayersHeight = 440;

    /// <summary>
    /// Un mode choisi à la main (clic sur son bouton, essais : « --mode Chômage ») : le mode de carte lié au domaine
    /// (<see cref="DomainMapMode"/>, 21 décembre 2026) le laisse tant que le joueur ne revient pas à « Monde ».
    /// </summary>
    public event System.Action<string>? ChosenByHand;

    /// <summary>Choisit un mode par son nom dans la barre, comme d'un clic (essais : « --mode Chômage »). Le nom d'une vue de la
    /// légitimité (« --mode Production ») choisit cette vue et son mode.</summary>
    public void Select(string name)
    {
        if (LegitimacyMap.ViewOf(name) is { } view)
        {
            ChooseView(view);
            name = MapModes.All.First(m => m.Mode == MapMode.Legitimacy).Name;
        }
        if (Show(name))
            ChosenByHand?.Invoke(name);
    }

    /// <summary>Met la carte dans un mode par son nom, sans que ce soit un choix du joueur (le mode lié au domaine ouvert).</summary>
    public bool Show(string name)
    {
        foreach (var (mode, modeName, _) in MapModes.All)
        {
            if (modeName != name)
                continue;
            _buttons[mode].ButtonPressed = true;
            Choose(mode);
            return true;
        }
        return false;
    }

    /// <summary>Vrai si la barre a un mode de ce nom.</summary>
    public static bool Has(string name) => MapModes.All.Any(m => m.Name == name);

    private void Choose(MapMode mode)
    {
        _map.SetMode(mode);
        ShowLegend(mode);
    }

    private void ShowLegend(MapMode mode)
    {
        foreach (var child in _legend.GetChildren())
            child.QueueFree();
        var legend = MapModes.Legend(mode, _map.LegitimacyView);
        _legend.Visible = legend.Count > 0;
        foreach (var (color, text) in legend)
        {
            _legend.AddChild(new TextureRect
            {
                Texture = UiTheme.Square(color, 12, 12),
                StretchMode = TextureRect.StretchModeEnum.KeepCentered,
                MouseFilter = MouseFilterEnum.Ignore,
            });
            var label = UiTheme.Caption(text);
            label.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 3);
            _legend.AddChild(label);
        }
    }
}
