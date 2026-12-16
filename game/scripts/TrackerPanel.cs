using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Demos.Game;

/// <summary>
/// La liste du suivi, à droite de la carte (décidé le 16 décembre 2026, Socle, « Lecture de la nation ») : chantiers, lois
/// votées en attente du 1er du mois, budget voté, lignes bloquées, échéances. Repliable : repliée, il ne reste que son
/// bouton ; elle se cache quand un menu est ouvert (la place manque en 1600 px). Un clic sur une ligne mène à son sujet.
/// </summary>
public partial class TrackerPanel : HBoxContainer
{
    /// <summary>Largeur de la liste dépliée, en pixels.</summary>
    private const int Width = 250;

    public event System.Action<StatusLink>? Opened;

    private Button _toggle = null!;
    private PanelContainer _panel = null!;
    private VBoxContainer _list = null!;
    private List<string> _shown = [];

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 0);
        MouseFilter = MouseFilterEnum.Ignore;

        _toggle = new Button
        {
            Text = StatusText.TrackerHide,
            TooltipText = StatusText.TrackerToggleTooltip,
            FocusMode = FocusModeEnum.None,
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
        };
        _toggle.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
        _toggle.Pressed += Toggle;
        AddChild(_toggle);

        _panel = new PanelContainer { CustomMinimumSize = new Vector2(Width, 0), SizeFlagsVertical = SizeFlags.ExpandFill };
        _panel.AddThemeStyleboxOverride("panel", UiTheme.StatusPanel());
        AddChild(_panel);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _panel.AddChild(scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(_list);
    }

    private void Toggle()
    {
        _panel.Visible = !_panel.Visible;
        _toggle.Text = _panel.Visible ? StatusText.TrackerHide : StatusText.TrackerShow;
    }

    /// <summary>Montre les lignes, rangées par section ; la liste n'est refaite que si elle a changé.</summary>
    public void Show(IReadOnlyList<TrackedItem> items)
    {
        var shown = items.Select(i => $"{i.Section}|{i.Text}|{i.Progress:0.00}").ToList();
        if (shown.SequenceEqual(_shown))
            return;
        _shown = shown;

        foreach (var child in _list.GetChildren())
            child.QueueFree();
        _list.AddChild(UiTheme.Title(StatusText.TrackerTitle));
        if (items.Count == 0)
            _list.AddChild(UiTheme.Caption(StatusText.TrackerEmpty));
        foreach (var section in items.GroupBy(i => i.Section).OrderBy(g => g.Key))
        {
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
