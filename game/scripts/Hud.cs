using Demos.Application;
using Godot;

namespace Demos.Game;

/// <summary>
/// Écran de jeu du joueur : barre du haut (avec le bouton du journal), menus à gauche, carte au centre, et par-dessus la
/// carte, en bas à droite, les notifications. N'affiche que l'état de la partie ; les décisions passent par le bureau du
/// joueur. La barre du bas (dernier message, bouton « Camp de base ») est retirée le 16 décembre 2026 : les événements vont
/// au journal et aux notifications, le résultat d'une action en notification.
/// </summary>
public partial class Hud : Control
{
    public TopBar TopBar { get; private set; } = null!;
    public MainMenu Menu { get; private set; } = null!;
    public Demos.Game.Map.MapCanvas Map { get; private set; } = null!;
    private GameView _view = null!;
    private Button _journalButton = null!;
    private JournalPopup _journalPopup = null!;
    private NotificationStack _notifications = null!;

    /// <summary>Le journal des événements de la partie (décidé le 16 décembre 2026).</summary>
    public EventJournal Journal { get; } = new();

    public void Init(GameView view, PlayerDesk desk, string[] speedLabels, string? mapName = null)
    {
        _view = view;
        Theme = UiTheme.Create();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        AddChild(new ColorRect { Color = UiTheme.Background, MouseFilter = MouseFilterEnum.Ignore, AnchorRight = 1, AnchorBottom = 1 });

        var layout = new VBoxContainer { AnchorRight = 1, AnchorBottom = 1, MouseFilter = MouseFilterEnum.Ignore };
        layout.AddThemeConstantOverride("separation", 0);
        AddChild(layout);

        TopBar = new TopBar();
        TopBar.Init(speedLabels);
        layout.AddChild(TopBar);

        // Le journal, dans la barre du haut après la date (décidé le 16 décembre 2026).
        _journalButton = new Button
        {
            Text = "Journal",
            TooltipText = "Les événements de la partie, datés ; « Voir » mène à leur sujet",
            FocusMode = FocusModeEnum.None,
        };
        _journalButton.Pressed += () => _journalPopup.Open(_journalButton);
        TopBar.AddJournalButton(_journalButton);

        var middle = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        middle.AddThemeConstantOverride("separation", 0);
        layout.AddChild(middle);

        Map = new Demos.Game.Map.MapCanvas
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        Map.Init(view, mapName);

        Menu = new MainMenu();
        Menu.Init(view, desk, Map);
        Menu.Message += ShowMessage;
        middle.AddChild(Menu);
        middle.AddChild(Map);

        // Les notifications, par-dessus la carte, en bas à droite.
        _notifications = new NotificationStack();
        AddChild(_notifications);
        _notifications.PlaceBottomRight(12);

        _journalPopup = new JournalPopup();
        _journalPopup.Init(Journal);
        AddChild(_journalPopup);
        Journal.Changed += UpdateJournalButton;
    }

    /// <summary>
    /// Les événements de la partie d'une image : chacun dans le journal, et les importants aussi en notification (décidé le
    /// 16 décembre 2026).
    /// </summary>
    public void Report(System.Collections.Generic.IReadOnlyList<JournalEntry> entries)
    {
        foreach (var entry in entries)
        {
            Journal.Add(entry);
            if (entry.Weight == EventWeight.Important)
                _notifications.Show(entry);
        }
    }

    private void UpdateJournalButton() =>
        _journalButton.Text = Journal.Unread > 0 ? $"Journal ({Journal.Unread})" : "Journal";

    /// <summary>
    /// Le résultat d'une action du joueur menu fermé (pose sur la carte, fondation, placement annulé…) : une notification au
    /// style neutre, qui ne va pas au journal (ce n'est pas un événement de la partie).
    /// </summary>
    public void ShowMessage(string message)
    {
        if (!string.IsNullOrWhiteSpace(message))
            _notifications.Show(new JournalEntry(_view.Today, message, EventWeight.Action));
    }
}
