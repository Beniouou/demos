using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Demos.Game;

/// <summary>
/// Les alertes en logos, à gauche du bouton « Suivi », en haut à droite de la carte (décidé le 16 décembre 2026,
/// Socle, « Lecture de la nation », remplace la bande de textes) : un logo par sorte d'alerte, sur une pastille rouge, avec le nombre de cas ; au survol, une bulle
/// courte (« Faim dans 3 communes ») ; au clic, une bulle sous le logo avec chaque cas en une ligne et « Voir », qui mène à
/// son sujet. Rien ne s'affiche quand tout va bien. Un logo dont un cas apparaît pulse brièvement, sans pause. Les alertes
/// disent ce qui se passe, jamais quoi faire.
/// </summary>
public partial class AlertBadges : HBoxContainer
{
    /// <summary>Taille d'un logo, en pixels.</summary>
    private const int IconSize = 22;

    /// <summary>Un clic sur « Voir » : le sujet à ouvrir.</summary>
    public event System.Action<StatusLink>? Opened;

    private readonly Dictionary<AlertKind, (Button Button, Label Count)> _badges = [];
    private Dictionary<AlertKind, List<NationAlert>> _alerts = [];
    private HashSet<string> _keys = [];
    private string _shown = "";
    private PopupPanel _popup = null!;
    private VBoxContainer _popupList = null!;
    private AlertKind? _popupKind;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 6);
        _popup = new PopupPanel();
        _popup.PopupHide += () => _popupKind = null;
        AddChild(_popup);
        _popupList = new VBoxContainer();
        _popupList.AddThemeConstantOverride("separation", 4);
        _popup.AddChild(_popupList);
    }

    /// <summary>Montre les alertes ; les logos ne sont refaits que si la liste ou un texte a changé.</summary>
    public void Show(IReadOnlyList<NationAlert> alerts)
    {
        var shown = string.Join("\n", alerts.Select(a => a.Key + "|" + a.Text));
        if (shown == _shown)
            return;
        _shown = shown;

        var previous = _keys;
        _keys = alerts.Select(a => a.Key).ToHashSet();
        _alerts = alerts.GroupBy(a => a.Kind).ToDictionary(g => g.Key, g => g.ToList());

        foreach (var kind in System.Enum.GetValues<AlertKind>())
        {
            var cases = _alerts.GetValueOrDefault(kind);
            if (cases is null || cases.Count == 0)
            {
                if (_badges.Remove(kind, out var gone))
                    gone.Button.QueueFree();
                continue;
            }
            if (!_badges.TryGetValue(kind, out var badge))
            {
                badge = Badge(kind);
                _badges[kind] = badge;
                AddChild(badge.Button);
            }
            MoveChild(badge.Button, -1);
            badge.Count.Text = $"{cases.Count}";
            badge.Button.TooltipText = StatusText.KindSummary(kind, cases.Count);
            if (kind == AlertKind.PoleDebt)
                badge.Button.Icon = PoleIcon(cases);
            if (cases.Any(a => !previous.Contains(a.Key)))
                Pulse(badge.Button);
        }

        // La bulle ouverte suit les cas de sa sorte, ou se ferme s'il n'y en a plus.
        if (_popupKind is { } open)
        {
            if (_alerts.ContainsKey(open))
                FillPopup(open);
            else
                _popup.Hide();
        }
    }

    private (Button, Label) Badge(AlertKind kind)
    {
        var button = new Button
        {
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(IconSize + 18, IconSize + 12),
            IconAlignment = HorizontalAlignment.Center,
            ExpandIcon = false,
            PivotOffset = new Vector2(IconSize + 18, IconSize + 12) / 2,
        };
        button.AddThemeStyleboxOverride("normal", UiTheme.AlertBadge(hover: false));
        button.AddThemeStyleboxOverride("hover", UiTheme.AlertBadge(hover: true));
        button.AddThemeStyleboxOverride("pressed", UiTheme.AlertBadge(hover: true));
        var icon = kind switch
        {
            AlertKind.Hunger => IconRegistry.GetProductIcon("pain", IconSize),
            AlertKind.EmptyFund => IconRegistry.GetTreasuryIcon(IconSize),
            AlertKind.BlockedLine => IconRegistry.GetCategoryIcon("Logistique", IconSize),
            _ => null,
        };
        if (icon is not null)
            button.Icon = icon;
        else if (kind == AlertKind.PromiseGauge)
        {
            button.Text = StatusText.PromiseGlyph;
            button.AddThemeFontSizeOverride("font_size", UiTheme.TitleSize);
        }

        // Le nombre de cas, en bas à droite de la pastille.
        var count = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        count.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
        count.AddThemeColorOverride("font_color", UiTheme.Text);
        count.AddThemeColorOverride("font_outline_color", Colors.Black);
        count.AddThemeConstantOverride("outline_size", 4);
        button.AddChild(count);
        count.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        count.OffsetRight = -3;
        count.OffsetBottom = 1;

        button.Pressed += () => TogglePopup(kind, button);
        return (button, count);
    }

    /// <summary>L'insigne du pôle le plus endetté.</summary>
    private static Texture2D? PoleIcon(List<NationAlert> cases) =>
        cases.FirstOrDefault(a => a.Pole is not null)?.Pole is { } pole ? IconRegistry.GetPoleIcon(pole, IconSize) : null;

    private void TogglePopup(AlertKind kind, Button button)
    {
        if (_popup.Visible && _popupKind == kind)
        {
            _popup.Hide();
            return;
        }
        _popupKind = kind;
        FillPopup(kind);
        _popup.ResetSize();
        var size = _popup.Size;
        var below = button.GetScreenPosition() + new Vector2(button.Size.X - size.X, button.Size.Y + 4);
        _popup.Popup(new Rect2I((Vector2I)below, size));
    }

    private void FillPopup(AlertKind kind)
    {
        foreach (var child in _popupList.GetChildren())
            child.QueueFree();
        _popupList.AddChild(UiTheme.Section(StatusText.KindTitle(kind)));
        foreach (var alert in _alerts.GetValueOrDefault(kind) ?? [])
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            row.AddChild(new Label
            {
                Text = alert.Text,
                TooltipText = alert.Tooltip,
                MouseFilter = MouseFilterEnum.Pass,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            });
            var open = new Button { Text = StatusText.AlertOpen, FocusMode = FocusModeEnum.None };
            var link = alert.Link;
            open.Pressed += () =>
            {
                _popup.Hide();
                Opened?.Invoke(link);
            };
            row.AddChild(open);
            _popupList.AddChild(row);
        }
    }

    /// <summary>Un nouveau cas : le logo grossit et revient, deux fois.</summary>
    private void Pulse(Control badge)
    {
        var tween = CreateTween();
        for (var beat = 0; beat < 2; beat++)
        {
            tween.TweenProperty(badge, "scale", new Vector2(1.25f, 1.25f), 0.18);
            tween.TweenProperty(badge, "scale", Vector2.One, 0.22);
        }
    }
}
