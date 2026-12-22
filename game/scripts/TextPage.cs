using Godot;

namespace Demos.Game;

/// <summary>
/// Une page de texte qui défile : son texte suit la partie, ou reste fixe (page à venir, en gris). Le texte est en BBCode
/// (Aide → Commandes en tableaux « touche : effet », forme des menus, 22 décembre 2026).
/// </summary>
public partial class TextPage : ScrollContainer, IMenuPage
{
    private readonly System.Func<string>? _describe;
    private readonly RichTextLabel _text;

    public TextPage(System.Func<string>? describe, string fixedText = "")
    {
        _describe = describe;
        HorizontalScrollMode = ScrollMode.Disabled;
        var margin = UiTheme.Margin(8);
        AddChild(margin);

        _text = new HintText
        {
            BbcodeEnabled = true,
            FitContent = true,
            SelectionEnabled = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Text = SheetText.Escape(fixedText),
        };
        _text.AddThemeColorOverride("default_color", describe is null ? UiTheme.Muted : UiTheme.Text);
        margin.AddChild(_text);
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public TextPage() : this(null) { }

    public void Refresh()
    {
        // Le texte n'est remis que s'il change : sinon la page remonterait en haut à chaque image.
        if (_describe is not null && _describe() is var text && text != _text.Text)
            _text.Text = text;
    }
}
