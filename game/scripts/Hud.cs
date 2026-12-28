using Demos.Application;
using Godot;

namespace Demos.Game;

/// <summary>
/// Écran de jeu du joueur : barre du haut, menus à gauche (dont le Journal, depuis le 17 décembre 2026), carte au centre, et par-dessus la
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
    private NotificationStack _notifications = null!;
    private TrackerPanel _tracker = null!;

    /// <summary>Largeur minimale de la carte quand un menu est ouvert, en pixels.</summary>
    private const int MapMinWidth = 320;
    private Demos.Game.Map.MapModeBar _modeBar = null!;
    private readonly Demos.Game.Map.DomainMapMode _domainMode = new();
    /// <summary>Le moment (en ms) du dernier relevé de l'état de la nation : au plus deux par seconde.</summary>
    private ulong _statusAt;
    private System.DateOnly _statusDay;

    /// <summary>Le journal des événements de la partie (décidé le 16 décembre 2026).</summary>
    public EventJournal Journal { get; } = new();

    /// <summary>Le réglage des messages (Journal → Réglage des messages, 17 décembre 2026) : ce qui va au journal et en notification.</summary>
    public MessageSettings Messages { get; } = new();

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
        Menu.Init(view, desk, Map, Messages, TopBar.Trends, Journal);
        // Un mot lié au glossaire, cliqué dans une fiche : Aide → Glossaire sur ce mot (17 décembre 2026).
        HintText.GlossaryRequested += Menu.ShowGlossary;
        TreeExiting += () => HintText.GlossaryRequested -= Menu.ShowGlossary;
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
        // Le mode de carte lié au domaine (21 décembre 2026) : ouvrir Politique, Société ou Économie met la carte dans son
        // mode, le fermer rend celui d'avant ; un mode choisi à la main l'emporte jusqu'au retour à « Monde ».
        _modeBar.ChosenByHand += _domainMode.ChooseByHand;
        Menu.DomainChanged += domain =>
        {
            if (_domainMode.DomainChanged(domain, Map.Visible) is { } shown)
                _modeBar.Show(shown);
        };
        foreach (var (domain, linked) in Demos.Game.Map.DomainMapMode.Links)
            if (!Menu.HasMenu(domain) || !Demos.Game.Map.MapModeBar.Has(linked))
                GD.PushError($"Mode de carte lié au domaine : « {domain} » → « {linked} » ne correspond à aucun domaine ou mode.");
        // En haut à droite de la carte : le panneau à onglets Alertes et Suivi (17 décembre 2026), dont le contenu se déroule
        // dessous, par-dessus la carte.
        _tracker = new TrackerPanel();
        _tracker.Opened += Open;
        Map.AddChild(_tracker);
        _tracker.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _tracker.GrowHorizontal = GrowDirection.Begin;
        _tracker.OffsetRight = -8;
        _tracker.OffsetTop = 8;

        // Les notifications, par-dessus la carte, en bas à droite.
        _notifications = new NotificationStack();
        AddChild(_notifications);
        _notifications.PlaceBottomRight(12);

        // Le journal est un menu de la colonne de gauche (17 décembre 2026) : son bouton montre les événements non lus.
        Journal.Changed += () => Menu.SetJournalUnread(Journal.Unread);
    }

    /// <summary>
    /// Les événements de la partie d'une image : au journal et en notification selon le réglage de leur catégorie
    /// (<see cref="MessageSettings"/>, 17 décembre 2026).
    /// </summary>
    public void Report(System.Collections.Generic.IReadOnlyList<JournalEntry> entries)
    {
        foreach (var entry in entries)
            Deliver(entry);
    }

    private void Deliver(JournalEntry entry)
    {
        var (journal, notify) = Messages.Route(entry);
        if (journal)
            Journal.Add(entry);
        if (notify)
            _notifications.Show(entry);
    }

    /// <summary>
    /// Ce qui est posé sur la carte, sans recouvrement (<see cref="OverlayLayout"/>, 17 décembre 2026) : sur une carte étroite
    /// (menu ouvert), la barre des modes passe à la ligne et le coin du suivi descend sous elle ; la liste du suivi s'arrête
    /// au-dessus des notifications, qui sont dans le même coin.
    /// </summary>
    private void PlaceCorners()
    {
        _modeBar.FitWidth(Map.Size.X - 2 * _modeBar.Position.X);
        var map = new Box(0, 0, Map.Size.X, Map.Size.Y);
        var mode = new Box(_modeBar.Position.X, _modeBar.Position.Y, _modeBar.Size.X, _modeBar.Size.Y);
        _tracker.OffsetTop = OverlayLayout.CornerTop(map, mode, _tracker.Size.X);
        Box? stack = null;
        if (_notifications.Size.Y > 0)
        {
            var at = _notifications.GlobalPosition - Map.GlobalPosition;
            stack = new Box(at.X, at.Y, _notifications.Size.X, _notifications.Size.Y);
        }
        _tracker.ListBottom = OverlayLayout.ListBottom(map, stack);

        // Le bandeau de la pose, sous la barre des modes et à côté du suivi, coin et liste dépliée (28 décembre 2026).
        var corner = new Rect2(_tracker.GlobalPosition, _tracker.Size);
        if (_tracker.ShownList is { } list)
            corner = corner.Merge(new Rect2(list.X, list.Y, list.Width, list.Height));
        corner.Position -= Map.GlobalPosition;
        var banner = OverlayLayout.Banner(map, mode, new Box(corner.Position.X, corner.Position.Y, corner.Size.X, corner.Size.Y));
        Map.PlaceBanner(new Vector2(banner.X, banner.Y), banner.Width);
    }

    /// <summary>
    /// L'état de la nation, à chaque image : les logos d'alerte, la liste du suivi et le mode de carte, relevés au plus deux
    /// fois par seconde ou à chaque nouveau jour.
    /// </summary>
    public void RefreshStatus()
    {
        // Page en plein écran (carte cachée) : seules les notifications importantes se montrent, par-dessus la page (décidé le
        // 22 décembre 2026 ; avant, aucune). Les autres vieillissent cachées ; les événements restent au journal.
        _notifications.ImportantOnly = !Map.Visible;
        PlaceCorners();
        var now = Time.GetTicksMsec();
        if (_view.Today == _statusDay && now - _statusAt < 500)
            return;
        _statusAt = now;
        _statusDay = _view.Today;
        var (alerts, items) = WithSamples(NationStatus.Alerts(_view), NationStatus.Tracked(_view, Menu.Pins));
        _tracker.ShowAlerts(alerts);
        _tracker.Show(items);
        Map.RefreshMode(_view);
    }

    /// <summary>Choisit un mode de carte par son nom (essais : « --mode Chômage »).</summary>
    public void SelectMapMode(string name) => _modeBar.Select(name);

    /// <summary>Ouvre la liste des vues du mode Légitimité (essais : « --vues »).</summary>
    public void OpenLegitimacyViews() => _modeBar.OpenViews();

    /// <summary>Ouvre ou ferme les calques de la carte (touche M, essais : « --calques »).</summary>
    public void ToggleMapLayers() => _modeBar.ToggleLayers();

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

    /// <summary>
    /// Le résultat d'une action du joueur menu fermé (pose sur la carte, fondation, placement annulé…) : une notification au
    /// style neutre, et le journal, selon le réglage « Résultat de vos actions » (17 décembre 2026).
    /// </summary>
    public void ShowMessage(string message)
    {
        if (!string.IsNullOrWhiteSpace(message))
            Deliver(new JournalEntry(_view.Today, message, EventWeight.Action, Category: MessageCategory.Actions));
    }
}
