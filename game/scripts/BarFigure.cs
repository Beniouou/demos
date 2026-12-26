using Godot;

namespace Demos.Game;

/// <summary>
/// Un chiffre de la barre du haut (26 décembre 2026) : son nom en petit au-dessus, le chiffre et sa flèche de tendance
/// dessous. Un clic ouvre sa page ; si le nom est un choix (« Chômage ▾ »), un clic sur le nom ouvre la liste.
/// </summary>
public partial class BarFigure : PanelContainer
{
    private readonly Label? _name;
    private readonly Button? _choice;
    private readonly Label _value = null!;
    private readonly Label _trend = null!;
    private readonly StyleBoxFlat _hover = null!;

    public event System.Action? Clicked;
    public event System.Action? NameClicked;

    public BarFigure(string name, float width, bool choice = false)
    {
        CustomMinimumSize = new Vector2(width, 0);
        MouseDefaultCursorShape = CursorShape.PointingHand;
        _hover = Frame(UiTheme.Hover);
        var rest = Frame(Colors.Transparent);
        AddThemeStyleboxOverride("panel", rest);
        MouseEntered += () => AddThemeStyleboxOverride("panel", _hover);
        MouseExited += () => AddThemeStyleboxOverride("panel", rest);

        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", -3);
        AddChild(column);
        if (choice)
        {
            _choice = Compact(new Button { Text = name, SizeFlagsHorizontal = SizeFlags.ShrinkBegin }, 0);
            _choice.AddThemeFontSizeOverride("font_size", UiTheme.SectionSize);
            _choice.AddThemeColorOverride("font_color", UiTheme.Muted);
            _choice.Pressed += () => NameClicked?.Invoke();
            column.AddChild(_choice);
        }
        else
        {
            _name = UiTheme.Caption(name);
            _name.AddThemeFontSizeOverride("font_size", UiTheme.SectionSize);
            column.AddChild(_name);
        }
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 3);
        column.AddChild(row);
        _value = new Label { MouseFilter = MouseFilterEnum.Ignore };
        _value.AddThemeFontSizeOverride("font_size", UiTheme.FontSize + 2);
        row.AddChild(_value);
        _trend = UiTheme.TrendArrow();
        row.AddChild(_trend);
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public BarFigure() { }

    public void SetName(string name, string? choiceTooltip = null)
    {
        if (_name is not null)
            _name.Text = name;
        if (_choice is not null)
        {
            _choice.Text = name;
            _choice.TooltipText = choiceTooltip ?? "";
        }
    }

    public void SetValue(string text, bool bad)
    {
        _value.Text = text;
        _value.AddThemeColorOverride("font_color", bad ? UiTheme.Danger : UiTheme.Text);
    }

    /// <param name="upIsBad">Vrai si une hausse est mauvaise (rouge) ; null si elle n'est ni bonne ni mauvaise (gris).</param>
    public void SetTrend(TrendText.Direction? direction, bool? upIsBad = false)
    {
        UiTheme.ShowTrend(_trend, direction, upIsBad ?? false);
        if (upIsBad is null)
            _trend.AddThemeColorOverride("font_color", UiTheme.Muted);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            return;
        AcceptEvent();
        Clicked?.Invoke();
    }

    private static StyleBoxFlat Frame(Color color)
    {
        var box = new StyleBoxFlat { BgColor = color, ContentMarginLeft = 5, ContentMarginRight = 5, ContentMarginTop = 0, ContentMarginBottom = 0 };
        box.SetCornerRadiusAll(4);
        return box;
    }

    /// <summary>Un bouton sans fond et aux marges serrées, pour la barre du haut.</summary>
    public static Button Compact(Button button, float margin)
    {
        button.FocusMode = FocusModeEnum.None;
        var empty = new StyleBoxEmpty { ContentMarginLeft = margin, ContentMarginRight = margin, ContentMarginTop = 0, ContentMarginBottom = 0 };
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            button.AddThemeStyleboxOverride(state, empty);
        button.AddThemeColorOverride("font_hover_color", UiTheme.Accent);
        return button;
    }
}
