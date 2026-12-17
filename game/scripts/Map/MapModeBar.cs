using System.Collections.Generic;
using Godot;

namespace Demos.Game.Map;

/// <summary>
/// La barre des modes de carte, en haut à gauche de la carte (décidé le 16 décembre 2026, Socle, « Lecture de la nation ») :
/// un bouton par mode, un seul enfoncé, et la légende du mode choisi en dessous. Sur une carte étroite (menu ouvert), les
/// boutons passent à la ligne (<see cref="FitWidth"/>).
/// </summary>
public partial class MapModeBar : PanelContainer
{
    private MapCanvas _map = null!;
    private HFlowContainer _row = null!;
    private HFlowContainer _legend = null!;
    private readonly Dictionary<MapMode, Button> _buttons = [];

    public void Init(MapCanvas map)
    {
        _map = map;
        TooltipText = StatusText.ModeBarTooltip;
        MouseFilter = MouseFilterEnum.Stop;
        AddThemeStyleboxOverride("panel", UiTheme.StatusPanel());

        var column = new VBoxContainer();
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
            button.Pressed += () => Choose(mode);
            _row.AddChild(button);
            _buttons[mode] = button;
        }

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

    /// <summary>Choisit un mode par son nom dans la barre (essais : « --mode Chômage »).</summary>
    public void Select(string name)
    {
        foreach (var (mode, modeName, _) in MapModes.All)
        {
            if (modeName != name)
                continue;
            _buttons[mode].ButtonPressed = true;
            Choose(mode);
        }
    }

    private void Choose(MapMode mode)
    {
        _map.SetMode(mode);
        foreach (var child in _legend.GetChildren())
            child.QueueFree();
        var legend = MapModes.Legend(mode);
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
