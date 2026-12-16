using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Demos.Game;

/// <summary>
/// La bande d'alertes sous la barre du haut (décidé le 16 décembre 2026, Socle, « Lecture de la nation ») : chaque problème
/// en cours y reste tant qu'il dure, et un clic mène à son sujet. Elle dit ce qui se passe, jamais quoi faire. Toujours
/// visible (« Aucune alerte » quand tout va), pour que la carte ne saute pas.
/// </summary>
public partial class AlertStrip : PanelContainer
{
    /// <summary>Un clic sur une alerte : son sujet à ouvrir.</summary>
    public event System.Action<StatusLink>? Opened;

    private HFlowContainer _row = null!;
    private Label _empty = null!;
    private List<string> _shown = [];

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", UiTheme.StatusPanel());
        _row = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
        _row.AddThemeConstantOverride("h_separation", 6);
        _row.AddThemeConstantOverride("v_separation", 3);
        AddChild(_row);
        _empty = UiTheme.Caption(StatusText.NoAlert);
        _row.AddChild(_empty);
    }

    /// <summary>Montre les alertes ; la bande n'est refaite que si la liste ou un texte a changé.</summary>
    public void Show(IReadOnlyList<NationAlert> alerts)
    {
        var shown = alerts.Select(a => a.Key + "|" + a.Text).ToList();
        if (shown.SequenceEqual(_shown))
            return;
        _shown = shown;

        foreach (var child in _row.GetChildren().Where(c => c != _empty))
            child.QueueFree();
        _empty.Visible = alerts.Count == 0;
        foreach (var alert in alerts)
            _row.AddChild(Chip(alert));
    }

    private Button Chip(NationAlert alert)
    {
        var button = new Button
        {
            Text = alert.Text,
            TooltipText = alert.Tooltip,
            FocusMode = FocusModeEnum.None,
        };
        button.AddThemeStyleboxOverride("normal", UiTheme.AlertChip(hover: false));
        button.AddThemeStyleboxOverride("hover", UiTheme.AlertChip(hover: true));
        button.AddThemeStyleboxOverride("pressed", UiTheme.AlertChip(hover: true));
        button.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
        button.Pressed += () => Opened?.Invoke(alert.Link);
        return button;
    }
}
