using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Demos.Game;

/// <summary>
/// Le panneau du coin de la carte, en haut à droite (suivi décidé le 16 décembre 2026, onglets le 17 décembre 2026, Socle,
/// « Lecture de la nation ») : une ligne d'onglets, « Alertes » (petits logos de chaque sorte avec le nombre de cas, fond
/// rouge ; l'onglet n'existe que s'il y a des alertes) puis « Suivi », et le bouton ▴ / ▾ qui replie ou déplie. Le contenu de
/// l'onglet choisi se déroule dessous, par-dessus la carte : chaque alerte avec « Voir », ou le suivi (chantiers, lois
/// votées en attente du 1er du mois, budget voté, lignes bloquées, échéances). Il remplace les pastilles d'alerte et leurs
/// bulles, qui débordaient sur le menu ouvert. Visible aussi menu ouvert. État des onglets : <see cref="TrackerTabs"/>.
/// </summary>
public partial class TrackerPanel : VBoxContainer
{
    /// <summary>Largeur du panneau déplié, en pixels (au moins).</summary>
    private const int Width = 250;

    /// <summary>Hauteur des onglets, en pixels.</summary>
    private const int TabHeight = 30;

    /// <summary>Durée du déroulé et du repli, en secondes.</summary>
    private const double SlideTime = 0.22;

    /// <summary>Un clic sur une ligne ou sur « Voir » : le sujet à ouvrir.</summary>
    public event System.Action<StatusLink>? Opened;

    private readonly TrackerTabs _tabs = new();
    private readonly HBoxContainer _top;
    private readonly Button _alertTab;
    private readonly AlertBadges _badges;
    private readonly Button _trackedTab;
    private readonly Button _fold;
    private readonly Control _drawer;
    private readonly PanelContainer _panel;
    private readonly ScrollContainer _scroll;
    private readonly VBoxContainer _alertList;
    private readonly VBoxContainer _list;
    private float _open = 1f;
    private Tween? _slide;
    private List<string> _shown = [];
    private string _shownAlerts = "";
    private HashSet<string> _alertKeys = [];

    /// <summary>Vrai quand le panneau est déplié (choix du joueur).</summary>
    public bool Expanded => _tabs.Expanded;

    /// <summary>L'onglet montré.</summary>
    public TrackerTab Current => _tabs.Current;

    /// <summary>
    /// Le bas permis pour le panneau, dans les coordonnées de la carte : au-dessus des notifications quand il y en a
    /// (<see cref="OverlayLayout.ListBottom"/>, posé par <see cref="Hud"/>).
    /// </summary>
    public float ListBottom { get; set; } = float.MaxValue;

    /// <summary>Le contenu déplié à l'écran, ou rien s'il est replié.</summary>
    public Box? ShownList => _drawer.Visible && _drawer.Size.Y > 0
        ? new Box(_drawer.GlobalPosition.X, _drawer.GlobalPosition.Y, _drawer.Size.X, _drawer.Size.Y)
        : null;

    public TrackerPanel()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 4);

        _top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkEnd };
        _top.AddThemeConstantOverride("separation", 4);
        AddChild(_top);

        // L'onglet Alertes : les logos et les nombres sont posés dans le bouton, sur le fond rouge des alertes.
        _alertTab = new Button { FocusMode = FocusModeEnum.None, ToggleMode = true, Visible = false };
        _alertTab.AddThemeStyleboxOverride("normal", UiTheme.AlertBadge(hover: false));
        _alertTab.AddThemeStyleboxOverride("hover", UiTheme.AlertBadge(hover: true));
        _alertTab.AddThemeStyleboxOverride("pressed", UiTheme.AlertBadge(hover: true));
        _alertTab.AddThemeStyleboxOverride("hover_pressed", UiTheme.AlertBadge(hover: true));
        _alertTab.Pressed += () => Click(TrackerTab.Alerts);
        _top.AddChild(_alertTab);
        _badges = new AlertBadges();
        _alertTab.AddChild(_badges);

        _trackedTab = new Button
        {
            Text = StatusText.TrackerTab,
            TooltipText = StatusText.TrackerTabTooltip,
            FocusMode = FocusModeEnum.None,
            ToggleMode = true,
            CustomMinimumSize = new Vector2(0, TabHeight),
        };
        _trackedTab.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
        _trackedTab.Pressed += () => Click(TrackerTab.Tracked);
        _top.AddChild(_trackedTab);

        _fold = new Button
        {
            TooltipText = StatusText.TrackerFoldTooltip,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(TabHeight, TabHeight),
        };
        _fold.AddThemeFontSizeOverride("font_size", UiTheme.FontSize + 4);
        _fold.Pressed += () =>
        {
            _tabs.ToggleFold();
            Apply();
        };
        _top.AddChild(_fold);

        // Le tiroir : sa hauteur va de 0 à celle du contenu ; le contenu y est collé en haut, donc il se déroule.
        _drawer = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkEnd };
        AddChild(_drawer);
        _panel = new PanelContainer();
        _panel.AddThemeStyleboxOverride("panel", UiTheme.TrackerOverlay());
        _drawer.AddChild(_panel);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _panel.AddChild(_scroll);
        var content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _scroll.AddChild(content);
        _alertList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _alertList.AddThemeConstantOverride("separation", 2);
        content.AddChild(_alertList);
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 2);
        content.AddChild(_list);
        Apply();
    }

    private void Click(TrackerTab tab)
    {
        _tabs.Click(tab);
        Apply();
    }

    /// <summary>Montre l'état des onglets : onglet enfoncé, contenu, flèche, déroulé.</summary>
    private void Apply()
    {
        _alertTab.Visible = _tabs.AlertsShown;
        _alertTab.SetPressedNoSignal(_tabs.Current == TrackerTab.Alerts && _tabs.Expanded);
        _trackedTab.SetPressedNoSignal(_tabs.Current == TrackerTab.Tracked && _tabs.Expanded);
        _alertList.Visible = _tabs.Current == TrackerTab.Alerts;
        _list.Visible = _tabs.Current == TrackerTab.Tracked;
        _fold.Text = _tabs.Expanded ? StatusText.TrackerFolded : StatusText.TrackerUnfolded;

        var target = _tabs.Expanded ? 1f : 0f;
        if (Mathf.IsEqualApprox(target, _open))
            return;
        _slide?.Kill();
        if (!IsInsideTree())
        {
            _open = target;
            return;
        }
        _slide = CreateTween();
        _slide.TweenMethod(Callable.From<float>(v => _open = v), _open, target, SlideTime)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    public override void _Process(double delta)
    {
        // L'onglet Alertes prend la taille de ses logos.
        var badges = _badges.GetCombinedMinimumSize();
        _alertTab.CustomMinimumSize = new Vector2(badges.X + 16, TabHeight);
        _badges.Position = new Vector2(8, (TabHeight - badges.Y) / 2);
        _badges.Size = badges;

        // Le contenu a la largeur de la ligne des onglets, 250 px au moins ; sa hauteur suit les lignes sans passer le bas
        // permis (bas de la carte, ou haut des notifications) ; la part montrée suit le déroulé (17 décembre 2026).
        var width = OverlayLayout.ListWidth(Width, _top.GetCombinedMinimumSize().X);
        var margins = _panel.GetThemeStylebox("panel").GetMinimumSize();
        var listTop = OffsetTop + _top.Size.Y + GetThemeConstant("separation");
        var bottom = System.Math.Min(ListBottom, GetParentAreaSize().Y - OverlayLayout.Margin);
        var shownList = _tabs.Current == TrackerTab.Alerts ? _alertList : _list;
        var room = OverlayLayout.ListHeight(listTop, shownList.GetCombinedMinimumSize().Y + margins.Y, bottom) - margins.Y;
        _scroll.CustomMinimumSize = new Vector2(width - margins.X, Mathf.Max(0, room));
        var height = room > 0 ? _panel.GetCombinedMinimumSize().Y : 0;
        _drawer.Visible = _open > 0.001f && height > 0;
        _drawer.CustomMinimumSize = new Vector2(width, _drawer.Visible ? Mathf.Round(height * _open) : 0);
        _panel.Size = new Vector2(width, height);
        _panel.Position = Vector2.Zero;

        // Ancré en haut à droite : le coin se resserre quand le contenu se replie (une taille ne rétrécit pas seule).
        var size = GetCombinedMinimumSize();
        OffsetLeft = OffsetRight - size.X;
        OffsetBottom = OffsetTop + size.Y;
    }

    /// <summary>
    /// Montre les alertes : logos et nombres sur l'onglet, chaque cas dans son contenu. Sans alerte, l'onglet disparaît.
    /// Un nouveau cas fait pulser l'onglet, sans changer d'onglet. Rien n'est refait si rien n'a changé.
    /// </summary>
    public void ShowAlerts(IReadOnlyList<NationAlert> alerts)
    {
        var shown = string.Join("\n", alerts.Select(a => a.Key + "|" + a.Text));
        if (shown == _shownAlerts)
            return;
        _shownAlerts = shown;
        var previous = _alertKeys;
        _alertKeys = alerts.Select(a => a.Key).ToHashSet();
        var byKind = alerts.GroupBy(a => a.Kind).ToDictionary(g => g.Key, g => g.ToList());

        _badges.Show(byKind);
        _alertTab.TooltipText = string.Join("\n", byKind.OrderBy(k => k.Key).Select(k => StatusText.KindSummary(k.Key, k.Value.Count)));
        Clear(_alertList);
        foreach (var (kind, cases) in byKind.OrderBy(k => k.Key))
        {
            if (_alertList.GetChildCount() > 0)
                _alertList.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
            var title = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            title.AddThemeConstantOverride("separation", 6);
            title.AddChild(AlertBadges.Icon(kind, cases, 16));
            title.AddChild(UiTheme.Section(StatusText.KindTitle(kind)));
            _alertList.AddChild(title);
            foreach (var alert in cases)
                _alertList.AddChild(AlertLine(alert));
        }

        var had = _tabs.AlertsShown;
        _tabs.SetAlerts(alerts.Count);
        Apply();
        if (had && alerts.Any(a => !previous.Contains(a.Key)))
            Pulse(_alertTab);
    }

    private Control AlertLine(NationAlert alert)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        var label = new Label
        {
            Text = alert.Text,
            TooltipText = string.IsNullOrEmpty(alert.Tooltip) ? alert.Text : $"{alert.Text}\n{alert.Tooltip}",
            MouseFilter = MouseFilterEnum.Pass,
            ClipText = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        label.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
        row.AddChild(label);
        var open = new Button { Text = StatusText.AlertOpen, FocusMode = FocusModeEnum.None };
        open.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 3);
        var link = alert.Link;
        open.Pressed += () => Opened?.Invoke(link);
        row.AddChild(open);
        return row;
    }

    /// <summary>Un nouveau cas : l'onglet grossit et revient, deux fois.</summary>
    private void Pulse(Control tab)
    {
        tab.PivotOffset = tab.Size / 2;
        var tween = CreateTween();
        for (var beat = 0; beat < 2; beat++)
        {
            tween.TweenProperty(tab, "scale", new Vector2(1.15f, 1.15f), 0.18);
            tween.TweenProperty(tab, "scale", Vector2.One, 0.22);
        }
    }

    /// <summary>Montre les lignes du suivi, rangées par section ; la liste n'est refaite que si elle a changé.</summary>
    public void Show(IReadOnlyList<TrackedItem> items)
    {
        var shown = items.Select(i => $"{i.Section}|{i.Text}|{i.Progress:0.00}").ToList();
        if (shown.SequenceEqual(_shown))
            return;
        _shown = shown;

        Clear(_list);
        if (items.Count == 0)
            _list.AddChild(UiTheme.Caption(StatusText.TrackerEmpty));
        foreach (var section in items.GroupBy(i => i.Section).OrderBy(g => g.Key))
        {
            if (_list.GetChildCount() > 0)
                _list.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
            _list.AddChild(UiTheme.Section(StatusText.Section(section.Key)));
            foreach (var item in section)
                _list.AddChild(Line(item));
        }
    }

    private static void Clear(Node list)
    {
        foreach (var child in list.GetChildren())
        {
            list.RemoveChild(child);
            child.QueueFree();
        }
    }

    private Control Line(TrackedItem item)
    {
        var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 0);
        Control text;
        if (item.Link is { } link)
        {
            var button = new Button
            {
                Text = item.Text,
                TooltipText = item.Tooltip,
                Flat = true,
                FocusMode = FocusModeEnum.None,
                Alignment = HorizontalAlignment.Left,
                ClipText = true,
            };
            button.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
            button.Pressed += () => Opened?.Invoke(link);
            text = button;
        }
        else
        {
            var label = new Label
            {
                Text = item.Text,
                TooltipText = item.Tooltip,
                MouseFilter = MouseFilterEnum.Pass,
                ClipText = true,
            };
            label.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
            text = label;
        }
        box.AddChild(text);
        if (item.Progress is { } progress)
            box.AddChild(new ProgressBar
            {
                MinValue = 0, MaxValue = 1, Value = progress, ShowPercentage = false,
                CustomMinimumSize = new Vector2(0, 4), MouseFilter = MouseFilterEnum.Ignore,
            });
        return box;
    }
}
