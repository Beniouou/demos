using System.Collections.Generic;
using Godot;

namespace Demos.Game.Map;

/// <summary>
/// La barre des modes de carte, en haut à gauche de la carte (décidé le 16 décembre 2026, Socle, « Lecture de la nation ») :
/// un bouton par mode, un seul enfoncé, et la légende du mode choisi en dessous.
/// </summary>
public partial class MapModeBar : PanelContainer
{
    private MapCanvas _map = null!;
    private HBoxContainer _legend = null!;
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
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 2);
        column.AddChild(row);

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
            row.AddChild(button);
            _buttons[mode] = button;
        }

        _legend = new HBoxContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        _legend.AddThemeConstantOverride("separation", 4);
        column.AddChild(_legend);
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
