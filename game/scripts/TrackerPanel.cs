using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Demos.Game;

/// <summary>
/// La liste du suivi et son coin, en haut à droite de la carte (décidé le 16 décembre 2026, Socle, « Lecture de la nation ») :
/// chantiers, lois votées en attente du 1er du mois, budget voté, lignes bloquées, échéances. Le bouton « Suivi »
/// (<see cref="Tab"/>) reste toujours tout en haut du coin, les logos d'alerte en colonne dessous (<see cref="AddBelow"/>) ;
/// la liste se déplie par-dessus la carte, à gauche du bouton, et se replie en glissant vers lui. La carte garde toute sa
/// largeur. Un menu ouvert cache la liste, pas le bouton. Un clic sur une ligne mène à son sujet.
/// </summary>
public partial class TrackerPanel : HBoxContainer
{
    /// <summary>Largeur de la liste dépliée, en pixels.</summary>
    private const int Width = 250;

    /// <summary>Durée du dépliage et du repliage, en secondes.</summary>
    private const double SlideTime = 0.22;

    public event System.Action<StatusLink>? Opened;

    /// <summary>Le bouton qui déplie et replie la liste, toujours en haut du coin.</summary>
    public Button Tab { get; }

    /// <summary>Vrai quand la liste est dépliée (choix du joueur ; un menu ouvert la cache sans le changer).</summary>
    public bool Expanded { get; private set; } = true;

    private readonly Control _drawer;
    private readonly PanelContainer _panel;
    private readonly ScrollContainer _scroll;
    private readonly VBoxContainer _list;
    private readonly VBoxContainer _column;
    private float _open = 1f;
    private bool _menuOpen;
    private Tween? _slide;
    private List<string> _shown = [];

    public TrackerPanel()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 6);

        // Le tiroir : sa largeur va de 0 à Width ; la liste y est collée à droite, donc elle sort du bouton.
        _drawer = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        AddChild(_drawer);
        _panel = new PanelContainer();
        _panel.AddThemeStyleboxOverride("panel", UiTheme.TrackerOverlay());
        _drawer.AddChild(_panel);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _panel.AddChild(_scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 2);
        _scroll.AddChild(_list);

        _column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        _column.AddThemeConstantOverride("separation", 6);
        AddChild(_column);
        Tab = new Button
        {
            Text = StatusText.TrackerHide,
            TooltipText = StatusText.TrackerToggleTooltip,
            FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
        };
        Tab.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
        Tab.Pressed += Toggle;
        _column.AddChild(Tab);
    }

    /// <summary>Pose un contrôle sous le bouton (les logos d'alerte), aligné à droite.</summary>
    public void AddBelow(Control control)
    {
        control.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        _column.AddChild(control);
    }

    private void Toggle()
    {
        Expanded = !Expanded;
        Tab.Text = Expanded ? StatusText.TrackerHide : StatusText.TrackerShow;
        _slide?.Kill();
        var target = Expanded ? 1f : 0f;
        if (!IsInsideTree())
        {
            _open = target;
            return;
        }
        _slide = CreateTween();
        _slide.TweenMethod(Callable.From<float>(v => _open = v), _open, target, SlideTime)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    /// <summary>Un menu ouvert cache la liste (pas le bouton) : la carte est alors étroite.</summary>
    public void Place(bool menuOpen) => _menuOpen = menuOpen;

    public override void _Process(double delta)
    {
        // La hauteur suit les lignes, sans dépasser la carte ; la largeur suit le dépliage.
        var margins = _panel.GetThemeStylebox("panel").GetMinimumSize();
        var room = GetParentAreaSize().Y - OffsetTop - 16 - margins.Y;
        _scroll.CustomMinimumSize = new Vector2(Width - margins.X, Mathf.Max(0, Mathf.Min(_list.GetCombinedMinimumSize().Y, room)));
        var height = _panel.GetCombinedMinimumSize().Y;
        var shown = _menuOpen ? 0f : _open;
        _drawer.Visible = shown > 0.001f;
        _drawer.CustomMinimumSize = new Vector2(Mathf.Round(Width * shown), _drawer.Visible ? height : 0);
        _panel.Size = new Vector2(Width, height);
        _panel.Position = new Vector2(_drawer.CustomMinimumSize.X - Width, 0);

        // Ancré en haut à droite : le coin se resserre quand la liste se replie (une taille ne rétrécit pas seule).
        var size = GetCombinedMinimumSize();
        OffsetLeft = OffsetRight - size.X;
        OffsetBottom = OffsetTop + size.Y;
    }

    /// <summary>Montre les lignes, rangées par section ; la liste n'est refaite que si elle a changé.</summary>
    public void Show(IReadOnlyList<TrackedItem> items)
    {
        var shown = items.Select(i => $"{i.Section}|{i.Text}|{i.Progress:0.00}").ToList();
        if (shown.SequenceEqual(_shown))
            return;
        _shown = shown;

        foreach (var child in _list.GetChildren())
        {
            _list.RemoveChild(child);
            child.QueueFree();
        }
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
