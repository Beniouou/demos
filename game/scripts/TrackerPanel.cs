using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Demos.Game;

/// <summary>
/// La liste du suivi et son coin, en haut à droite de la carte (décidé le 16 décembre 2026, Socle, « Lecture de la nation ») :
/// chantiers, lois votées en attente du 1er du mois, budget voté, lignes bloquées, échéances. En haut, une ligne : les
/// logos d'alerte (<see cref="AddBeside"/>) puis le bouton « Suivi » (<see cref="Tab"/>), qui reste toujours dans le coin ;
/// la liste se déroule dessous, par-dessus la carte, et se replie en remontant vers le bouton. La carte garde toute sa
/// largeur. Un menu ouvert cache la liste, pas le bouton. Un clic sur une ligne mène à son sujet.
/// </summary>
public partial class TrackerPanel : VBoxContainer
{
    /// <summary>Largeur de la liste dépliée, en pixels.</summary>
    private const int Width = 250;

    /// <summary>Durée du déroulé et du repli, en secondes.</summary>
    private const double SlideTime = 0.22;

    public event System.Action<StatusLink>? Opened;

    /// <summary>Le bouton qui déroule et replie la liste, toujours dans le coin.</summary>
    public Button Tab { get; }

    /// <summary>Vrai quand la liste est dépliée (choix du joueur ; un menu ouvert la cache sans le changer).</summary>
    public bool Expanded { get; private set; } = true;

    private readonly HBoxContainer _top;
    private readonly Control _drawer;
    private readonly PanelContainer _panel;
    private readonly ScrollContainer _scroll;
    private readonly VBoxContainer _list;
    private float _open = 1f;
    private bool _menuOpen;
    private Tween? _slide;
    private List<string> _shown = [];

    public TrackerPanel()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 6);

        _top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkEnd };
        _top.AddThemeConstantOverride("separation", 6);
        AddChild(_top);
        Tab = new Button
        {
            Text = StatusText.TrackerHide,
            TooltipText = StatusText.TrackerToggleTooltip,
            FocusMode = FocusModeEnum.None,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        Tab.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
        Tab.Pressed += Toggle;
        _top.AddChild(Tab);

        // Le tiroir : sa hauteur va de 0 à celle de la liste ; la liste y est collée en haut, donc elle se déroule.
        _drawer = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkEnd };
        AddChild(_drawer);
        _panel = new PanelContainer();
        _panel.AddThemeStyleboxOverride("panel", UiTheme.TrackerOverlay());
        _drawer.AddChild(_panel);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _panel.AddChild(_scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 2);
        _scroll.AddChild(_list);
    }

    /// <summary>Pose un contrôle à gauche du bouton (les logos d'alerte).</summary>
    public void AddBeside(Control control)
    {
        control.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _top.AddChild(control);
        _top.MoveChild(control, 0);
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
        // La hauteur suit les lignes, sans dépasser la carte ; la part montrée suit le déroulé.
        var margins = _panel.GetThemeStylebox("panel").GetMinimumSize();
        var room = GetParentAreaSize().Y - OffsetTop - _top.Size.Y - 22 - margins.Y;
        _scroll.CustomMinimumSize = new Vector2(Width - margins.X, Mathf.Max(0, Mathf.Min(_list.GetCombinedMinimumSize().Y, room)));
        var height = _panel.GetCombinedMinimumSize().Y;
        var shown = _menuOpen ? 0f : _open;
        _drawer.Visible = shown > 0.001f;
        _drawer.CustomMinimumSize = new Vector2(Width, _drawer.Visible ? Mathf.Round(height * shown) : 0);
        _panel.Size = new Vector2(Width, height);
        _panel.Position = Vector2.Zero;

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
