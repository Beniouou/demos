using Godot;

namespace Demos.Game;

/// <summary>
/// Journal → Réglage des messages (décidé le 17 décembre 2026, Socle « Lecture de la nation ») : pour chaque catégorie d'événements, une
/// liste « Notification + Journal », « Journal seulement » ou « Rien ». Le réglage ne dure que la partie
/// (<see cref="MessageSettings"/>).
/// </summary>
public partial class MessageSettingsPage : ScrollContainer, IMenuPage
{
    public MessageSettingsPage(MessageSettings settings)
    {
        HorizontalScrollMode = ScrollMode.Disabled;
        var margin = UiTheme.Margin(8);
        AddChild(margin);
        var content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        content.AddThemeConstantOverride("separation", 10);
        margin.AddChild(content);

        content.AddChild(UiTheme.Section("Où vont les messages de la partie"));
        var intro = new Label
        {
            Text = "« Notification + Journal » : le message s'affiche en bas à droite et reste dans le Journal (onglet « Événements »). " +
                   "« Journal seulement » : il ne va qu'au Journal. « Rien » : il n'est pas gardé. Le réglage dure le temps de la partie.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        intro.AddThemeColorOverride("font_color", UiTheme.Muted);
        content.AddChild(intro);

        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 8);
        content.AddChild(grid);

        foreach (var category in System.Enum.GetValues<MessageCategory>())
        {
            var name = new Label
            {
                Text = MessageSettings.Name(category),
                TooltipText = MessageSettings.Description(category),
                MouseFilter = MouseFilterEnum.Pass,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            grid.AddChild(name);

            var choice = new OptionButton { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(240, 0), TooltipText = MessageSettings.Description(category) };
            foreach (var option in System.Enum.GetValues<MessageChoice>())
                choice.AddItem(MessageSettings.Name(option), (int)option);
            choice.Select(choice.GetItemIndex((int)settings.Of(category)));
            var chosen = category;
            choice.ItemSelected += index => settings.Set(chosen, (MessageChoice)choice.GetItemId((int)index));
            grid.AddChild(choice);
        }
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public MessageSettingsPage() : this(new MessageSettings()) { }

    public void Refresh() { }
}
