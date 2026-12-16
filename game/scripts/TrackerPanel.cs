using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Demos.Game;

/// <summary>
/// La liste du suivi, à droite de la carte (décidé le 16 décembre 2026, Socle, « Lecture de la nation ») : chantiers, lois
/// votées en attente du 1er du mois, budget voté, lignes bloquées, échéances. Un seul bouton « Suivi » (<see cref="Tab"/>,
/// 16 décembre 2026) : dépliée, il est l'en-tête de la liste ; repliée, la liste disparaît, la carte va jusqu'au bord et le
/// bouton passe en haut à droite de la carte, sous les logos d'alerte (le coin que le Hud donne par <see cref="Attach"/>).
/// Liste et bouton se cachent quand un menu est ouvert (la place manque en 1600 px). Un clic sur une ligne mène à son sujet.
/// </summary>
public partial class TrackerPanel : PanelContainer
{
    /// <summary>Largeur de la liste dépliée, en pixels.</summary>
    private const int Width = 250;

    public event System.Action<StatusLink>? Opened;

    /// <summary>Le bouton qui déplie et replie la liste : en-tête de la liste dépliée, ou dans le coin de la carte repliée.</summary>
    public Button Tab { get; }

    /// <summary>Vrai quand la liste est dépliée (choix du joueur ; un menu ouvert la cache sans le changer).</summary>
    public bool Expanded { get; private set; } = true;

    private readonly HBoxContainer _header;
    private readonly VBoxContainer _list;
    private Container? _corner;
    private List<string> _shown = [];

    public TrackerPanel()
    {
        Tab = new Button
        {
            Text = StatusText.TrackerHide,
            TooltipText = StatusText.TrackerToggleTooltip,
            FocusMode = FocusModeEnum.None,
        };
        Tab.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
        Tab.Pressed += Toggle;

        CustomMinimumSize = new Vector2(Width, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeStyleboxOverride("panel", UiTheme.StatusPanel());
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);
        AddChild(column);
        _header = new HBoxContainer();
        column.AddChild(_header);
        _header.AddChild(Tab);
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        column.AddChild(scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(_list);
    }

    /// <summary>Le coin de la carte où le bouton va quand la liste est repliée.</summary>
    public void Attach(Container corner) => _corner = corner;

    private void Toggle()
    {
        Expanded = !Expanded;
        Tab.Text = Expanded ? StatusText.TrackerHide : StatusText.TrackerShow;
        Container? home = Expanded ? _header : _corner;
        if (home is null || Tab.GetParent() == home)
            return;
        Tab.GetParent()?.RemoveChild(Tab);
        home.AddChild(Tab);
        Tab.SizeFlagsHorizontal = Expanded ? SizeFlags.ShrinkBegin : SizeFlags.ShrinkEnd;
    }

    /// <summary>Montre ou cache la liste et son bouton : la liste seulement si elle est dépliée et qu'aucun menu n'est ouvert.</summary>
    public void Place(bool menuOpen)
    {
        Visible = Expanded && !menuOpen;
        Tab.Visible = !menuOpen;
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
