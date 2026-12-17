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
    private AlertBadges _alerts = null!;
    private TrackerPanel _tracker = null!;

    /// <summary>Largeur minimale de la carte quand un menu est ouvert, en pixels.</summary>
    private const int MapMinWidth = 320;
    private Demos.Game.Map.MapModeBar _modeBar = null!;
    /// <summary>Le moment (en ms) du dernier relevé de l'état de la nation : au plus deux par seconde.</summary>
    private ulong _statusAt;
    private System.DateOnly _statusDay;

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
        // La carte peut descendre à 320 px de large (400 par défaut) : le menu Communes demande 1 222 px et l'écran
        // doit tenir en 1 600 px (16 décembre 2026).
        Map.CustomMinimumSize = new Vector2(MapMinWidth, Map.CustomMinimumSize.Y);

        // La barre des modes de carte, en haut à gauche de la carte (16 décembre 2026).
        _modeBar = new Demos.Game.Map.MapModeBar();
        _modeBar.Init(Map);
        Map.AddChild(_modeBar);
        _modeBar.Position = new Vector2(8, 8);
        // En haut à droite de la carte (16 décembre 2026) : les alertes en logos puis le bouton « Suivi », sur une ligne ;
        // la liste du suivi se déroule dessous, par-dessus la carte.
        _tracker = new TrackerPanel();
        _tracker.Opened += Open;
        Map.AddChild(_tracker);
        _tracker.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _tracker.GrowHorizontal = GrowDirection.Begin;
        _tracker.OffsetRight = -8;
        _tracker.OffsetTop = 8;
        _alerts = new AlertBadges();
        _alerts.Opened += Open;
        _tracker.AddBeside(_alerts);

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

    /// <summary>
    /// Sur une carte étroite (menu ouvert), la barre des modes passe à la ligne et le coin du suivi descend sous elle
    /// plutôt que de la recouvrir (16 décembre 2026).
    /// </summary>
    private void PlaceCorners()
    {
        _modeBar.FitWidth(Map.Size.X - 2 * _modeBar.Position.X);
        var beside = _modeBar.Position.X + _modeBar.Size.X + 8 <= Map.Size.X + _tracker.OffsetRight - _tracker.Size.X;
        _tracker.OffsetTop = beside ? 8 : _modeBar.Position.Y + _modeBar.Size.Y + 6;
    }

    /// <summary>
    /// L'état de la nation, à chaque image : les logos d'alerte, la liste du suivi et le mode de carte, relevés au plus deux
    /// fois par seconde ou à chaque nouveau jour.
    /// </summary>
    public void RefreshStatus()
    {
        // Un menu ouvert rétrécit la carte : la liste du suivi se cache, son bouton reste.
        _tracker.Place(Menu.IsOpen);
        PlaceCorners();
        var now = Time.GetTicksMsec();
        if (_view.Today == _statusDay && now - _statusAt < 500)
            return;
        _statusAt = now;
        _statusDay = _view.Today;
        _alerts.Show(NationStatus.Alerts(_view));
        _tracker.Show(NationStatus.Tracked(_view));
        Map.RefreshMode(_view);
    }

    /// <summary>Choisit un mode de carte par son nom (essais : « --mode Chômage »).</summary>
    public void SelectMapMode(string name) => _modeBar.Select(name);

    /// <summary>Ouvre le sujet d'une alerte ou d'une ligne du suivi.</summary>
    private void Open(StatusLink link)
    {
        switch (link.Kind)
        {
            case StatusLinkKind.CommuneTab when link.Id is { } communeId:
                Menu.ShowCommuneTab(communeId, link.Tab ?? "");
                break;
            case StatusLinkKind.MenuTab when link.Menu is { } menu:
                Menu.OpenTab(menu, link.Tab ?? "");
                break;
            case StatusLinkKind.Building when link.Id is { } buildingId:
                Menu.ShowBuilding(buildingId);
                break;
            case StatusLinkKind.Site when link.Id is { } siteId:
                Map.CenterOnStructure(siteId);
                Map.Pulse(siteId);
                break;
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
