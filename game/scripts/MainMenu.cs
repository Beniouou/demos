using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Demos.Game.Map;
using Godot;

namespace Demos.Game;

/// <summary>Une page de menu qui suit la partie : le menu l'appelle à chaque image tant qu'elle est affichée.</summary>
public interface IMenuPage
{
    void Refresh();
}

/// <summary>
/// Les menus du joueur, rangés par domaine (Lecture de la nation, étape 3, décidé le 21 décembre 2026 : « rangement 2 ») :
/// une colonne de domaines à gauche ; un clic sur un domaine le déplie (un seul à la fois) et montre ses pages en petits
/// boutons sous lui, celles de la nation sous « Toute la nation », celles de la commune sous la liste des communes (forme
/// des menus, 22 décembre 2026) ; le lieu se choisit dans la pastille à droite de l'en-tête ; la page choisie prend tout le panneau, sans
/// barre d'onglets. Un nouveau clic sur le domaine ouvert (ou Échap) le ferme.
/// </summary>
public partial class MainMenu : HBoxContainer
{
    /// <summary>
    /// Une page : son titre dans la colonne, de quoi la construire, si elle montre la commune choisie (◀ ▶ dans la pastille
    /// de l'en-tête), sa clé quand deux pages d'un domaine ont le même titre, et
    /// pourquoi elle est grisée (null quand elle a un contenu ; pages vides, décidé le 22 décembre 2026, <see cref="PageAvailability"/>).
    /// Une page en plein écran (22 décembre 2026 : peu lisible dans le panneau) cache la carte, ses modes et ses alertes, comme
    /// le Schéma ; une page de toute la nation montre « Toute la nation » dans la pastille de l'en-tête.
    /// </summary>
    private sealed record Page(string Title, System.Func<Control> Create, bool Commune = false, string? Key = null,
        System.Func<string?>? Greyed = null, bool Full = false, bool Nation = false)
    {
        public string Id => Key ?? Title;

        /// <summary>La raison au survol d'une page grisée, ou null si elle s'ouvre.</summary>
        public string? GreyedReason => Greyed?.Invoke();
    }

    /// <summary>
    /// Un domaine et ses pages. Chaque page a un panneau de largeur fixe à côté de la carte, ou tout l'écran
    /// (<see cref="Page.Full"/>). Sa touche l'ouvre ou le ferme.
    /// </summary>
    private sealed record Menu(string Title, Page[] Pages, Key Shortcut = Key.None);

    /// <summary>Le schéma de la nation (ancien Lois → Tableau politique), domaine à lui seul en plein écran depuis le 17 décembre 2026.</summary>
    public const string NationSchemeMenu = "Schéma de la nation";
    public const string PoliticsMenu = "Politique";
    public const string SocietyMenu = "Société";
    public const string EconomyMenu = "Économie";
    public const string KnowledgeMenu = "Savoir";
    public const string JournalMenu = "Journal";
    public const string HelpMenu = "Aide";

    /// <summary>
    /// Les deux pages de la légitimité dans Politique (forme des menus, 22 décembre 2026 : avant, deux pages « Légitimité »).
    /// </summary>
    public const string NationLegitimacyPage = "Légitimité de la nation";
    public const string CommuneLegitimacyPage = "Légitimité de la commune";

    public const string OrganizationPageTitle = "Organisme";
    private const string AthanorPageTitle = "L'Athanor";
    private const string ResearchPageTitle = "Projets de recherche";

    // Aide → Commandes, en tableaux « touche : effet » (forme des menus, 22 décembre 2026 ; avant, un bloc de phrases).
    private static string HelpText() =>
        SheetText.Part("Touches")
        + SheetText.Rows(new (string, string)[]
        {
            ("Espace", "pause ou reprise"),
            ("1 à 4", "vitesse (un jour dure 5 s en ×1)"),
            ("P, S, E, R", "ouvrir ou fermer Politique, Société, Économie, Savoir"),
            ("J", "ouvrir ou fermer le Journal"),
            ("F1", "ouvrir ou fermer l'Aide"),
            ("Tab, Maj+Tab", "page suivante ou précédente du domaine ouvert"),
            ("M", "les calques de la carte (relief, biomes, gisements, politique, production et transport)"),
            ("C", "fonder une commune (Politique → Création d'entité politique), puis choisir l'emplacement sur la carte"),
            ("Retour arrière", "revenir à la page vue juste avant (aussi le bouton « précédent » de la souris)"),
            ("Échap", "fermer le menu ouvert et revenir à la carte"),
        })
        + SheetText.Section("À la souris")
        + SheetText.Rows(new (string, string)[]
        {
            ("Une commune de la carte", "ses pages (Économie → Unités de production)"),
            ("Une préfecture de la carte", "sa fiche dans Politique → Gestion des entités politiques"),
            ("La pastille du lieu", "en haut à droite du panneau : toute la nation ou une commune ; ◀ ▶ passent d'une commune à l'autre et la carte se centre sur elle"),
            ("La liste des communes", "dans la colonne, sous un domaine : la commune de toutes ses pages d'une commune"),
        })
        + SheetText.Section("Où se fait quoi")
        + SheetText.Rows(new (string, string)[]
        {
            ("Construire un bâtiment", "Économie → Construire"),
            ("Gérer un bâtiment", "Économie → Unités de production : vente au privé, nationalisation, postes ouverts, recette et chauffage"),
            ("Confier des bâtiments", "Politique → Organisme : il gère l'eau et le chauffage, ou les écoles, à votre place"),
            ("Changer un impôt", "par une loi, dans Politique → Éditeur de lois ; Économie → Impôts montre ce qu'ils rapportent"),
            ("Les dépenses de l'État", "Économie → Budget, poste par poste"),
        });

    // La largeur du panneau à côté de la carte (forme des menus, 22 décembre 2026 ; proposition : 900 px en 1600 × 900). Les pages
    // qui demandaient plus (deux colonnes, grand tableau, schéma) sont en plein écran ; une page plus longue défile dans le
    // panneau. Dans une fenêtre plus étroite, le panneau rétrécit pour laisser sa place minimale à la carte.
    public const float PanelWidth = 900;
    private const float MapMinWidth = 320;

    // La largeur de la colonne : « Gestion des entités politiques » doit y tenir, en retrait sous son domaine.
    private const float ColumnWidth = 270;

    private Menu[] _menus = [];
    private readonly List<Button> _buttons = [];
    private readonly List<VBoxContainer> _pageLists = [];
    private readonly List<Button[]> _pageButtons = [];
    // La liste des communes de chaque domaine dans la colonne, au-dessus de ses pages de la commune (null sans telles pages).
    private readonly List<FocusMenu?> _columnCommunes = [];
    private int[] _lastPage = [];
    private PanelContainer _panel = null!;
    private Label _panelTitle = null!;
    private Control _host = null!;
    private ScrollContainer _pageScroll = null!;
    private MenuBackdrop _backdrop = null!;
    // Le dessin derrière les pages d'un domaine (28 décembre 2026) ; un domaine absent garde le fond uni.
    private static readonly Dictionary<string, (string Path, float Strength)> MenuDrawings = new()
    {
        [PoliticsMenu] = ("res://assets/menus/politique.webp", UiTheme.WritingStrength),
        [EconomyMenu] = ("res://assets/menus/economie.jpg", UiTheme.DrawingStrength),
        [SocietyMenu] = ("res://assets/menus/societe.webp", UiTheme.DrawingStrength),
    };
    // Le dessin propre à une page, à la place de celui de son domaine (Savoir n'en a pas : chaque page a le sien).
    private static readonly Dictionary<string, (string Path, float Strength)> PageDrawings = new()
    {
        [AthanorPageTitle] = ("res://assets/batiments/athanor.webp", UiTheme.DrawingStrength),
        [ResearchPageTitle] = ("res://assets/menus/projets-de-recherche.webp", UiTheme.DrawingStrength),
    };
    private int _open = -1;
    private int _page = -1;
    // Les pages déjà construites du domaine ouvert, gardées tant qu'il reste ouvert (un brouillon de loi ne se perd pas
    // quand on passe au Code civil et qu'on revient).
    private readonly Dictionary<int, Control> _built = [];
    private bool _onCommunePage;

    // Le retour à la page précédente (21 décembre 2026) : les pages vues, la plus récente à la fin, et la page affichée.
    // Une page de la commune garde sa commune : le retour y revient. Proposition : 30 pages gardées au plus.
    private sealed record Visit(int Menu, int Page, string? CommuneId);
    private const int HistoryLength = 30;
    private readonly List<Visit> _history = [];
    private Visit? _current;
    private bool _goingBack;
    private Button _back = null!;
    private GameView _view = null!;
    private MapCanvas _map = null!;

    // La pastille du lieu, à droite de l'en-tête (forme des menus, 22 décembre 2026 ; avant, une barre ◀ commune ▶ sous
    // l'en-tête pour les pages de la commune).
    private PlacePill _place = null!;

    /// <summary>La commune des pages de la commune, gardée d'une page à l'autre et quand le menu se ferme.</summary>
    public CommuneFocus Focus { get; } = new();

    /// <summary>Un message en notification (le résultat d'une action finie menu fermé, comme un placement sur la carte).</summary>
    public event System.Action<string>? Message;

    /// <summary>
    /// Le domaine ouvert change : son titre, ou null quand le menu se ferme ; la carte est déjà montrée ou cachée (mode de
    /// carte lié au domaine, 21 décembre 2026).
    /// </summary>
    public event System.Action<string?>? DomainChanged;

    /// <summary>Vrai si la colonne de gauche a un domaine de ce titre.</summary>
    public bool HasMenu(string title) => MenuIndex(title) >= 0;

    /// <summary>
    /// Fonder une commune (Politique → Création d'entité politique) : le formulaire est rempli (nom, commune qui paie,
    /// charte) ; reste à choisir l'emplacement sur la carte.
    /// </summary>
    public event System.Action<string, string, Demos.Domain.Politics.Orientation>? CommuneSiteRequested;

    /// <summary>Ouvre Politique → Création d'entité politique sur le formulaire de la commune (touche C).</summary>
    public void ShowCommuneCreation()
    {
        OpenTab(PoliticsMenu, "Création d'entité politique");
        if (CurrentPage is EntityCreationPage page)
            page.ShowCommune();
    }

    /// <summary>Les communes épinglées (Société → Comparatif des communes et onglet « Suivi », 17 décembre 2026).</summary>
    public CommunePins Pins { get; } = new();

    // Le mot que le glossaire montre à son ouverture (un mot lié cliqué), puis null.
    private string? _glossaryId;

    public void Init(GameView view, PlayerDesk desk, MapCanvas map, MessageSettings messages, TrendHistory trends, EventJournal journal)
    {
        _view = view;
        _map = map;
        // Les filtres de l'ancien menu Carte sont dans la barre de la carte, bouton « Calques » (21 décembre 2026).
        _menus =
        [
            // Le schéma de la nation façon Democracy, en lecture seule (Lecture de la nation, étape 2, 17 décembre 2026), en plein
            // écran pour la lisibilité. Sans raccourci (décidé le 17 décembre 2026).
            new(NationSchemeMenu,
            [
                new(NationSchemeMenu, () => new PoliticalBoardPage(view, (menu, tab) => Callable.From(() => OpenTab(menu, tab)).CallDeferred()), Full: true),
            ]),
            // Le pouvoir : La Promesse (maquette du 27 novembre 2026), les lois, la légitimité et les entités politiques.
            new(PoliticsMenu,
            [
                new("La Promesse", () => new PromisePage(view, desk), Greyed: () => PageAvailability.Promise(view)),
                new("Code civil", () => new CivilCodePage(view, desk), Full: true),
                new("Éditeur de lois", () => new LawCommissionPage(view, desk), Full: true),
                new(NationLegitimacyPage, () => new LegitimacyPage(view, LegitimacyHistory), Nation: true),
                new("Gestion des entités politiques", () => new StructurePage(view, desk, ProductionHistory)),
                new("Création d'entité politique", () => new EntityCreationPage(view, desk,
                    (name, payerId, pole) => CommuneSiteRequested?.Invoke(name, payerId, pole))),
                // Les organismes (maquette validée le 27 décembre 2026).
                new(OrganizationPageTitle, () => new OrganizationPage(view, desk, Focus,
                    id => Callable.From(() => ShowBuilding(id)).CallDeferred())),
                new(CommuneLegitimacyPage, () => new CommuneLegitimacyPage(view, Focus), Commune: true),
            ], Shortcut: Key.P),
            // Les habitants : besoins, groupes, évolution, et le comparatif de toutes les communes (épinglées en tête,
            // 17 décembre 2026 ; un double-clic ouvre les pages de la commune).
            new(SocietyMenu,
            [
                new("Besoins", () => new PopulationNeedsPage(view)),
                new("Groupes et attentes", () => new PopulationGroupsPage(view), Full: true),
                new("Évolution", () => new PopulationHistoryPage(view, History)),
                new("Comparatif des communes", () => new CommuneComparisonPage(view, Pins, trends, Focus, ShowCommune), Nation: true, Full: true),
                new("Habitants", () => new PopulationOverviewPage(view, Focus), Commune: true),
            ], Shortcut: Key.S),
            // L'État (budget, impôts, stocks) et la production de la commune choisie (ancien menu Communes, décidé le
            // 20 novembre 2026 : ses pages montrent la commune choisie, la même d'une page à l'autre).
            new(EconomyMenu,
            [
                new("Budget", () => new BudgetPage(view, desk), Nation: true),
                new("Impôts", () => new RevenuePage(view, desk)),
                new(CommonServiceText.PageTitle, () => new CommonServicePage(view, desk), Nation: true),
                new("Stocks", () => new StocksPage(view, ProductionHistory), Nation: true),
                new("Unités de production", () => new BuildingsPage(view, desk, ProductionHistory, Focus, map, Close, message => Message?.Invoke(message),
                    id => Callable.From(() => ShowOrganization(id)).CallDeferred()), Commune: true, Full: true),
                new("Construire", () => new ConstructionPage(view, desk, map, Close, message => Message?.Invoke(message), Focus), Commune: true, Full: true),
                new("Transport", () => new TransportPage(view, desk, Focus), Commune: true),
                new("Chaîne de production", () => new ProductionChainPage(view, ShowBuilding, Focus), Commune: true, Full: true),
                new("Statistiques", () => new ProductionStatsPage(view, ProductionHistory, Focus), Commune: true),
            ], Shortcut: Key.E),
            // Les trois actes (décidé le 30 novembre 2026) : la recherche de l'Athanor (acte II), puis le chantier du Grand Œuvre (acte III).
            new(KnowledgeMenu,
            [
                new(AthanorPageTitle, () => new AthanorPage(view, desk, message => Message?.Invoke(message))),
                Coming(ResearchPageTitle, "Viser un objectif précis, plus cher et plus lent."),
                new("Le chantier du Grand Œuvre", () => new GreatWorkPage(view, desk, message => Message?.Invoke(message)),
                    Greyed: () => PageAvailability.GreatWork(view)),
            ], Shortcut: Key.R),
            // Le journal des événements et le réglage des messages, en bas de la colonne avant l'Aide (17 décembre 2026 ;
            // avant, un bouton de la barre du haut).
            new(JournalMenu,
            [
                new("Événements", () => new JournalPage(journal)),
                new("Réglage des messages", () => new MessageSettingsPage(messages)),
            ], Shortcut: Key.J),
            // Le glossaire, dont les mots liés des fiches ouvrent la page (17 décembre 2026).
            new(HelpMenu,
            [
                Text("Commandes", HelpText),
                new("Glossaire", () => new GlossaryPage(_glossaryId)),
            ], Shortcut: Key.F1),
        ];
        _lastPage = new int[_menus.Length];

        AddThemeConstantOverride("separation", 0);
        MouseFilter = MouseFilterEnum.Ignore;

        // La colonne défile si un domaine déplié la rend plus haute que l'écran.
        var column = new PanelContainer();
        AddChild(column);
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            CustomMinimumSize = new Vector2(ColumnWidth, 0),
        };
        column.AddChild(scroll);
        var buttons = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        buttons.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(buttons);

        var group = new ButtonGroup { AllowUnpress = true };
        var pageGroup = new ButtonGroup();
        for (var index = 0; index < _menus.Length; index++)
        {
            var menu = index;
            var item = _menus[index];
            // Journal et Aide tout en bas de la colonne, sous un filet (17 décembre 2026) : ils informent, ils n'agissent pas
            // sur la partie.
            if (item.Title == JournalMenu)
            {
                buttons.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
                buttons.AddChild(new HSeparator());
            }
            var button = new Button
            {
                Text = $"  {item.Title}",
                Icon = DomainIcon(item.Title),
                ExpandIcon = false,
                ToggleMode = true,
                ButtonGroup = group,
                FocusMode = FocusModeEnum.None,
                Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(0, 44),
                TooltipText = item.Shortcut == Key.None ? "" : $"Touche {OS.GetKeycodeString(item.Shortcut)}",
            };
            button.Pressed += () => Toggle(menu);
            _buttons.Add(button);
            buttons.AddChild(button);

            // Les pages du domaine, sous lui, visibles quand il est déplié (un domaine d'une seule page n'en montre pas).
            var list = new VBoxContainer { Visible = false };
            list.AddThemeConstantOverride("separation", 2);
            var pageButtons = new Button[item.Pages.Length];
            // Forme des menus (22 décembre 2026) : dans un domaine qui a des pages de la commune, celles de la nation sont
            // sous « Toute la nation », celles de la commune sous la liste des communes (la commune choisie, que la liste
            // change dans toutes ses pages ; avant, la légende « Commune choisie » ne disait pas laquelle).
            var hasCommunePages = item.Pages.Any(p => p.Commune);
            var communeCaption = false;
            FocusMenu? focusMenu = null;
            if (hasCommunePages && !item.Pages[0].Commune)
                list.AddChild(Indented(ColumnCaption(PlaceOption.NationName), 8));
            for (var p = 0; p < item.Pages.Length; p++)
            {
                var page = p;
                var entry = item.Pages[p];
                if (entry.Commune && !communeCaption)
                {
                    communeCaption = true;
                    focusMenu = new FocusMenu(Focus);
                    focusMenu.Button.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
                    focusMenu.Button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    list.AddChild(Indented(focusMenu.Button, 8));
                }
                var pageButton = new Button
                {
                    Text = $" {entry.Title}",
                    Icon = GetTabIcon(entry.Title) ?? DomainIcon(item.Title, 16) ?? NoIcon,
                    ExpandIcon = false,
                    ToggleMode = true,
                    ButtonGroup = pageGroup,
                    FocusMode = FocusModeEnum.None,
                    Alignment = HorizontalAlignment.Left,
                    CustomMinimumSize = new Vector2(0, 28),
                };
                pageButton.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
                pageButton.Pressed += () => ShowPage(page);
                pageButtons[p] = pageButton;
                list.AddChild(Indented(pageButton, 12));
            }
            _pageButtons.Add(pageButtons);
            _columnCommunes.Add(focusMenu);
            _pageLists.Add(list);
            buttons.AddChild(list);
        }

        _panel = new PanelContainer { CustomMinimumSize = new Vector2(PanelWidth, 0), Visible = false };
        AddChild(_panel);
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 8);
        _panel.AddChild(content);

        // L'en-tête garde la hauteur de la pastille avec sa liste : le corps de la page ne bouge pas d'une page à l'autre.
        var header = new HBoxContainer { CustomMinimumSize = new Vector2(0, 42) };
        _back = new Button { Text = "◀ Retour", FocusMode = FocusModeEnum.None, Disabled = true };
        _back.Pressed += () => GoBack();
        header.AddChild(_back);
        _panelTitle = UiTheme.Title("");
        _panelTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        // Un titre trop long finit en « … » plutôt que d'élargir le panneau.
        _panelTitle.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _panelTitle.ClipText = true;
        header.AddChild(_panelTitle);
        // Le lieu de la page, à droite de l'en-tête, à côté de « Fermer » (forme des menus, 22 décembre 2026).
        _place = new PlacePill(view, Focus) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        header.AddChild(_place);
        var close = new Button { Text = "Fermer", FocusMode = FocusModeEnum.None, TooltipText = "Échap" };
        close.Pressed += Close;
        header.AddChild(close);
        content.AddChild(header);

        // La page choisie, seule visible ; les autres pages déjà ouvertes du domaine attendent, cachées. Le panneau a une largeur
        // fixe : une page plus longue défile dedans (forme des menus, 22 décembre 2026) ; une page plus large que lui y défile
        // aussi de côté plutôt que de pousser la carte.
        var pageScroll = _pageScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
        };
        // Le dessin du domaine derrière la page (28 décembre 2026) : dans un MarginContainer, les enfants se superposent.
        var pageStack = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        content.AddChild(pageStack);
        _backdrop = new MenuBackdrop();
        pageStack.AddChild(_backdrop);
        pageStack.AddChild(pageScroll);
        _host = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        pageScroll.AddChild(_host);
    }

    public bool IsOpen => _open >= 0;

    /// <summary>La page affichée, ou null quand le menu est fermé.</summary>
    private Control? CurrentPage => _open >= 0 && _built.TryGetValue(_page, out var page) ? page : null;

    /// <summary>Le titre de la page affichée, ou null quand le menu est fermé (essai « --verifier-barre »).</summary>
    public string? ShownPage => _open >= 0 && _page >= 0 ? _menus[_open].Pages[_page].Title : null;

    /// <summary>Le relevé mensuel de la population, montré dans Société → Évolution (pris par <see cref="Main"/>).</summary>
    public PopulationHistory History { get; } = new();

    /// <summary>Le relevé mensuel des produits, montré dans Économie → Statistiques (pris par <see cref="Main"/>).</summary>
    public ProductionHistory ProductionHistory { get; } = new();

    /// <summary>Le relevé du stock de légitimité, montré dans Politique → Légitimité (pris par <see cref="Main"/>).</summary>
    public LegitimacyHistory LegitimacyHistory { get; } = new();

    public void Close()
    {
        var wasOpen = _open >= 0;
        if (_open >= 0)
        {
            _buttons[_open].SetPressedNoSignal(false);
            _pageLists[_open].Visible = false;
        }
        ClearPages();
        _open = -1;
        _page = -1;
        _onCommunePage = false;
        _panel.Visible = false;
        _place.ShowNone();
        SetWidth(open: false, full: false);
        if (wasOpen)
            DomainChanged?.Invoke(null);
    }

    /// <summary>
    /// La largeur du panneau pour une page (forme des menus, 22 décembre 2026) : fixe ; une page en plein écran prend toute
    /// la place et cache la carte, avec ses modes et ses alertes (elle revient à la fermeture ou sur une page du panneau).
    /// </summary>
    private void SetWidth(bool open, bool full)
    {
        _map.Visible = !full;
        SizeFlagsHorizontal = full ? SizeFlags.ExpandFill : SizeFlags.Fill;
        _panel.SizeFlagsHorizontal = full ? SizeFlags.ExpandFill : SizeFlags.Fill;
        var width = !open || full ? 0 : PanelWidthFor(GetViewportRect().Size.X);
        if (!Mathf.IsEqualApprox(_panel.CustomMinimumSize.X, width))
            _panel.CustomMinimumSize = new Vector2(width, 0);
    }

    /// <summary>La largeur du panneau dans une fenêtre de cette largeur : la carte garde au moins 320 px.</summary>
    public static float PanelWidthFor(float windowWidth) =>
        Mathf.Max(0, Mathf.Min(PanelWidth, windowWidth - ColumnWidth - MapMinWidth));

    /// <summary>Met à jour la page affichée (l'état de la partie change chaque jour).</summary>
    public void Refresh()
    {
        // Carte cachée par une page en plein écran : sa largeur n'est pas la bonne, le centrage attend qu'elle revienne.
        if (_centerOn is not null && !_map.Visible)
            _centerOn = Engine.GetProcessFrames();
        else if (_centerOn is { } asked && Engine.GetProcessFrames() > asked + 1)
        {
            _centerOn = null;
            if (Focus.Current(_view.Communes()) is { } centered)
                _map.CenterOnCommune(centered.Id);
        }
        UpdateGreyed();
        if (_open >= 0 && _columnCommunes[_open] is { } focusMenu)
            focusMenu.Refresh(_view.Communes());
        if (_open >= 0 && _page >= 0 && _menus[_open].Pages[_page].GreyedReason is not null
            && OpenPage(_menus[_open], _page, 1) != _page)
            ShowPage(_page);
        if (_open >= 0 && _page >= 0)
            SetWidth(open: true, _menus[_open].Pages[_page].Full);
        _place.Refresh();
        if (_onCommunePage)
        {
            var current = Focus.Current(_view.Communes());
            // La commune peut changer sur la même page (◀ ▶) : le retour reviendra à celle qu'on quitte.
            if (_current is { CommuneId: not null } visit && current is not null && visit.CommuneId != current.Id)
                _current = visit with { CommuneId = current.Id };
        }
        if (CurrentPage is IMenuPage page)
            page.Refresh();
    }

    /// <summary>
    /// Ouvre les pages d'une commune (cliquée sur la carte) : si une page de la commune est déjà affichée, elle reste et
    /// passe à cette commune ; sinon Économie → Unités de production (décidé le 21 décembre 2026).
    /// </summary>
    public void ShowCommune(string communeId)
    {
        Focus.Select(communeId);
        if (!_onCommunePage)
            OpenTab(EconomyMenu, "Unités de production");
    }

    /// <summary>
    /// Un clic sur un sentier ou une route de la carte (5 décembre 2026) : Économie → Transport de la commune qui fait le
    /// chantier, avec le bouton « Faire une route ».
    /// </summary>
    public void ShowRoad(string a, string b)
    {
        if (_view.RoadUpgradeOf(a, b)?.CommuneId is not { } communeId)
            return;
        ShowCommuneTab(communeId, "Transport");
    }

    /// <summary>
    /// Un clic sur la carte : une commune ouvre ses pages ; une préfecture, sa fiche dans Politique → Gestion des entités
    /// politiques.
    /// </summary>
    public void ShowClicked(string structureId)
    {
        if (_view.Communes().Any(c => c.Id == structureId))
            ShowCommune(structureId);
        else
            ShowStructure(structureId);
    }

    /// <summary>Ouvre la fiche d'une structure (une préfecture cliquée sur la carte), sans refermer le menu s'il est déjà ouvert.</summary>
    public void ShowStructure(string structureId)
    {
        OpenTab(PoliticsMenu, "Gestion des entités politiques");
        if (CurrentPage is StructurePage page)
            page.Show(structureId);
    }

    /// <summary>
    /// Ouvre Économie → Unités de production sur un bâtiment (depuis la Chaîne de production ou le petit schéma) : la
    /// commune choisie devient la sienne.
    /// </summary>
    public void ShowBuilding(string buildingId)
    {
        if (_view.CommuneOf(buildingId) is { } communeId)
            Focus.Select(communeId);
        OpenTab(EconomyMenu, "Unités de production");
        if (CurrentPage is BuildingsPage page)
            page.Show(buildingId);
    }

    /// <summary>Ouvre Politique → Organisme sur un organisme (bâtiment confié, message du journal ; 27 décembre 2026).</summary>
    public void ShowOrganization(string organizationId)
    {
        OpenTab(PoliticsMenu, OrganizationPageTitle);
        if (CurrentPage is OrganizationPage page)
            page.Show(organizationId);
    }

    /// <summary>Ouvre un domaine sur sa dernière page vue (essais en ligne de commande : « --menu Politique »).</summary>
    public void OpenMenu(string title)
    {
        var menu = MenuIndex(title);
        if (menu >= 0 && _open != menu)
            Open(menu, _lastPage[menu]);
    }

    /// <summary>
    /// Ouvre un domaine sur la page de ce titre ou de cette clé (alertes, liste du suivi, « Voir » du schéma, « --onglet ») ; une
    /// page inconnue ouvre la première. Une page grisée ne s'ouvre pas (22 décembre 2026) : une notification dit pourquoi ; le
    /// domaine déjà ouvert garde sa page, sinon il s'ouvre sur la page suivante qui a un contenu.
    /// </summary>
    public void OpenTab(string title, string tabTitle)
    {
        var menu = MenuIndex(title);
        if (menu < 0)
            return;
        var pages = _menus[menu].Pages;
        var page = System.Array.FindIndex(pages, p => p.Id == tabTitle);
        if (page < 0)
            page = System.Array.FindIndex(pages, p => p.Title == tabTitle);
        page = System.Math.Max(0, page);
        if (pages[page].GreyedReason is { } reason)
        {
            Message?.Invoke($"{Heading(pages[page])} : {reason}");
            if (_open == menu)
                return;
        }
        Open(menu, page);
    }

    /// <summary>Le bouton du Journal montre le nombre d'événements non lus : « Journal (3) ».</summary>
    public void SetJournalUnread(int unread)
    {
        var index = MenuIndex(JournalMenu);
        if (index >= 0)
            _buttons[index].Text = unread > 0 ? $"  {JournalMenu} ({unread})" : $"  {JournalMenu}";
    }

    /// <summary>Ouvre Aide → Glossaire sur un mot (un mot lié cliqué dans une fiche, 17 décembre 2026).</summary>
    public void ShowGlossary(string id)
    {
        _glossaryId = id;
        OpenTab(HelpMenu, "Glossaire");
        _glossaryId = null;
        if (CurrentPage is GlossaryPage page)
            page.Show(id);
    }

    /// <summary>Ouvre Société → Comparatif des communes, trié par une colonne (barre du haut, 26 décembre 2026).</summary>
    public void ShowComparison(ComparisonColumn column, bool descending)
    {
        OpenTab(SocietyMenu, "Comparatif des communes");
        if (CurrentPage is CommuneComparisonPage page)
            page.SortOn(column, descending);
    }

    /// <summary>Ouvre une page de la commune sur une commune (alerte de faim : « Habitants », 16 décembre 2026).</summary>
    public void ShowCommuneTab(string communeId, string tabTitle)
    {
        Focus.Select(communeId);
        for (var menu = 0; menu < _menus.Length; menu++)
        {
            var page = System.Array.FindIndex(_menus[menu].Pages, p => p.Commune && (p.Id == tabTitle || p.Title == tabTitle));
            if (page >= 0)
            {
                Open(menu, page);
                return;
            }
        }
    }

    /// <summary>
    /// Les touches des domaines (P, S, E, R, J, F1 : ouvrir ou fermer) et Tab / Maj+Tab (page suivante ou précédente du
    /// domaine ouvert). Vrai si la touche a servi.
    /// </summary>
    public bool HandleShortcut(Key key, bool shift)
    {
        if (key == Key.Tab)
        {
            if (_open < 0 || _menus[_open].Pages.Length < 2)
                return false;
            var count = _menus[_open].Pages.Length;
            ShowPage((_page + (shift ? count - 1 : 1)) % count, shift ? -1 : 1);
            return true;
        }
        var menu = System.Array.FindIndex(_menus, m => m.Shortcut == key);
        if (menu < 0)
            return false;
        Toggle(menu);
        return true;
    }

    private int MenuIndex(string title) => System.Array.FindIndex(_menus, m => m.Title == title);

    private void Toggle(int menu)
    {
        if (menu == _open)
            Close();
        else
            Open(menu, _lastPage[menu]);
    }

    /// <summary>Ouvre un domaine (et replie celui d'avant) sur l'une de ses pages.</summary>
    private void Open(int menu, int page)
    {
        if (_open != menu)
        {
            // Un domaine ouvert sans clic sur son bouton (depuis la carte ou une alerte) : celui d'avant se replie aussi.
            if (_open >= 0)
            {
                _buttons[_open].SetPressedNoSignal(false);
                _pageLists[_open].Visible = false;
            }
            ClearPages();
            _open = menu;
            _page = -1;
            _buttons[menu].SetPressedNoSignal(true);
            _pageLists[menu].Visible = _menus[menu].Pages.Length > 1;
            UpdateGreyed();
            // La carte reste montrée jusqu'à la page (ShowPage), sauf pour le Schéma : elle prend le mode du domaine même si sa
            // première page est en plein écran, pour l'avoir en passant à une page du panneau.
            SetWidth(open: false, full: _menus[menu].Pages.All(p => p.Full));
            _panel.Visible = true;
            DomainChanged?.Invoke(_menus[menu].Title);
        }
        ShowPage(page);
    }

    /// <summary>
    /// Affiche une page du domaine ouvert (construite à sa première visite, gardée tant que le domaine reste ouvert). Une page
    /// grisée laisse la place à la suivante qui s'ouvre, dans le sens <paramref name="step"/> (Maj+Tab : en arrière).
    /// </summary>
    private void ShowPage(int page, int step = 1)
    {
        if (_open < 0)
            return;
        var menu = _menus[_open];
        page = OpenPage(menu, System.Math.Clamp(page, 0, menu.Pages.Length - 1), step);
        _page = page;
        _lastPage[_open] = page;
        if (!_built.TryGetValue(page, out var control))
        {
            control = menu.Pages[page].Create();
            control.SizeFlagsVertical = SizeFlags.ExpandFill;
            _built[page] = control;
            _host.AddChild(control);
        }
        foreach (var (index, built) in _built)
            built.Visible = index == page;
        var buttons = _pageButtons[_open];
        for (var index = 0; index < buttons.Length; index++)
            buttons[index].SetPressedNoSignal(index == page);

        var entry = menu.Pages[page];
        _panelTitle.Text = menu.Pages.Length > 1 ? $"{menu.Title} › {Heading(entry)}" : menu.Title;
        SetWidth(open: true, entry.Full);
        // Pas dans Unités de production, dont la fiche a déjà le dessin du bâtiment (choix de l'utilisateur, 28 décembre 2026).
        var (drawing, strength) = control is BuildingsPage ? default
            : PageDrawings.TryGetValue(entry.Title, out var own) ? own : MenuDrawings.GetValueOrDefault(menu.Title);
        _backdrop.SetDrawing(drawing, strength);
        if (entry.Commune)
            _place.ShowCommune();
        else if (control is IPlacePage placePage)
            _place.ShowChoice(placePage);
        else if (entry.Nation)
            _place.ShowNation();
        else
            _place.ShowNone();
        // Une page de la commune ouverte en venant d'ailleurs : la carte se centre sur la commune, à l'image suivante, une
        // fois le menu élargi (avant, la carte a encore toute la largeur et la commune sortirait de sa part visible). Après une
        // page en plein écran, au retour de la carte.
        if (entry.Commune && (!_onCommunePage || entry.Full))
            _centerOn = Engine.GetProcessFrames();
        _onCommunePage = entry.Commune;
        Remember(new Visit(_open, page, entry.Commune ? Focus.Current(_view.Communes())?.Id : null));
        Refresh();
    }

    /// <summary>
    /// Note la page affichée. La page d'avant entre dans l'historique, sauf pendant un retour ou si c'est la même page (une
    /// autre commune sur la même page n'y entre pas : les flèches ◀ ▶ servent à cela).
    /// </summary>
    private void Remember(Visit visit)
    {
        if (_current is { } previous && !_goingBack && (previous.Menu != visit.Menu || previous.Page != visit.Page))
        {
            _history.Add(previous);
            if (_history.Count > HistoryLength)
                _history.RemoveAt(0);
        }
        _current = visit;
        UpdateBack();
    }

    /// <summary>
    /// Revient à la page vue juste avant (bouton « ◀ Retour », Retour arrière, bouton « précédent » de la souris), sur sa
    /// commune pour une page de la commune. Menu fermé, rouvre la dernière page vue. Vrai si une page s'est ouverte.
    /// </summary>
    public bool GoBack()
    {
        Visit target;
        if (_open < 0 && _current is { } last)
            target = last;
        else if (_history.Count > 0)
        {
            target = _history[^1];
            _history.RemoveAt(_history.Count - 1);
        }
        else
            return false;
        if (target.CommuneId is { } communeId && _view.Communes().Any(c => c.Id == communeId))
            Focus.Select(communeId);
        _goingBack = true;
        Open(target.Menu, target.Page);
        _goingBack = false;
        return true;
    }

    // Le bouton « ◀ Retour » dit où il mène ; grisé sans page d'avant.
    private void UpdateBack()
    {
        _back.Disabled = _history.Count == 0;
        _back.TooltipText = _history.Count == 0
            ? "Aucune page avant celle-ci"
            : $"Revenir à {Describe(_history[^1])} (Retour arrière)";
    }

    private string Describe(Visit visit)
    {
        var menu = _menus[visit.Menu];
        var title = menu.Pages.Length > 1 ? $"{menu.Title} › {Heading(menu.Pages[visit.Page])}" : menu.Title;
        var commune = visit.CommuneId is { } id ? _view.Communes().FirstOrDefault(c => c.Id == id)?.Name : null;
        return commune is null ? title : $"{title} ({commune})";
    }

    // La première page qui s'ouvre à partir de celle-ci, dans un sens ; la page elle-même si toutes sont grisées.
    private static int OpenPage(Menu menu, int page, int step)
    {
        var count = menu.Pages.Length;
        for (var i = 0; i < count; i++)
        {
            var candidate = ((page + i * step) % count + count) % count;
            if (menu.Pages[candidate].GreyedReason is null)
                return candidate;
        }
        return page;
    }

    // Les pages du domaine ouvert : grisées sans contenu, leur raison au survol (pages vides, 22 décembre 2026). Relu à chaque
    // image : La Promesse et le chantier du Grand Œuvre s'ouvrent dès qu'ils ont un contenu.
    private void UpdateGreyed()
    {
        if (_open < 0)
            return;
        var pages = _menus[_open].Pages;
        var buttons = _pageButtons[_open];
        for (var index = 0; index < pages.Length; index++)
        {
            var reason = pages[index].GreyedReason;
            buttons[index].Disabled = reason is not null;
            buttons[index].TooltipText = reason ?? "";
        }
    }

    // Le titre de la page dans l'en-tête du panneau : celle de la commune le dit (« Légitimité de la commune »).
    private static string Heading(Page page) => page.Key ?? page.Title;

    private void ClearPages()
    {
        foreach (var page in _built.Values)
        {
            _host.RemoveChild(page);
            page.QueueFree();
        }
        _built.Clear();
    }

    // Une case vide de la taille des icônes : les pages sans icône gardent leur titre aligné sur les autres.
    private static readonly Texture2D NoIcon = UiTheme.Square(Colors.Transparent, 16, 16);

    // L'image où l'on a demandé de centrer la carte sur la commune choisie, ou null.
    private ulong? _centerOn;

    private static Control Indented(Control child, int left)
    {
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", left);
        margin.AddChild(child);
        return margin;
    }

    // L'icône d'un domaine ; elle sert aussi aux pages qui n'ont pas la leur (forme des menus, 22 décembre 2026 : chaque
    // domaine et chaque page ont une icône ; Schéma de la nation et Journal reprennent des icônes existantes).
    private static Texture2D? DomainIcon(string title, int size = 24) => title switch
    {
        PoliticsMenu => IconRegistry.GetMenuIcon("Lois", size),
        SocietyMenu => IconRegistry.GetMenuIcon("Population", size),
        KnowledgeMenu => IconRegistry.GetMenuIcon("Recherche", size),
        _ => IconRegistry.GetMenuIcon(title, size),
    };

    // Une légende de la colonne (« Toute la nation »), en petit.
    private static Label ColumnCaption(string text)
    {
        var caption = UiTheme.Caption(text);
        caption.AddThemeFontSizeOverride("font_size", UiTheme.FontSize - 2);
        return caption;
    }

    private static Texture2D? GetTabIcon(string title) => title switch
    {
        "Code civil" or "Éditeur de lois" => IconRegistry.GetMenuIcon("Lois", 16),
        "Gestion des entités politiques" or "Organisme" => IconRegistry.GetMenuIcon("Structure", 16),
        "Création d'entité politique" => IconRegistry.GetCategoryIcon("Administration", 16),
        "Besoins" or "Évolution" or "Habitants" => IconRegistry.GetMenuIcon("Population", 16),
        "Groupes et attentes" => IconRegistry.GetRankIcon(Demos.Domain.Population.Rank.Executives, 16),
        "Unités de production" or "Chaîne de production" => IconRegistry.GetCategoryIcon("Production", 16),
        "Construire" => IconRegistry.GetCategoryIcon("Extraction", 16),
        "Transport" => IconRegistry.GetCategoryIcon("Logistique", 16),
        "Statistiques" => IconRegistry.GetProductIcon("Blé", 16),
        "Projets de recherche" or "L'Athanor" => IconRegistry.GetMenuIcon("Recherche", 16),
        "Stocks" => IconRegistry.GetMenuIcon("Ressources", 16),
        "Budget" => IconRegistry.GetTreasuryIcon(16),
        "Impôts" => IconRegistry.GetMenuIcon("Lois", 16),
        CommonServiceText.PageTitle => IconRegistry.GetMenuIcon("Population", 16),
        "Commandes" or "Glossaire" => IconRegistry.GetMenuIcon("Aide", 16),
        "Comparatif des communes" => IconRegistry.GetMenuIcon("Population", 16),
        _ => null,
    };

    // Une page pas encore faite : grisée, « À venir » et ce qu'elle contiendra au survol (pages vides, 22 décembre 2026).
    private static Page Coming(string title, string description) =>
        new(title, () => new TextPage(null, $"À venir.\n\n{description}"), Greyed: () => $"{PageAvailability.ComingSoon}. {description}");

    private static Page Text(string title, System.Func<string> describe) =>
        new(title, () => new TextPage(describe));

    /// <summary>
    /// L'essai « --verifier-pages » (forme des menus, 22 décembre 2026) : ouvre l'une après l'autre chaque page qui a un contenu
    /// et écrit en « ERROR » celles plus larges que le panneau, qui défileraient de côté, et celles
    /// en plein écran qui laisseraient voir la carte (ou l'inverse). Il faut une
    /// fenêtre : sans écran, les tailles ne veulent rien dire.
    /// </summary>
    public async void CheckPageWidths()
    {
        if (DisplayServer.GetName() == "headless")
        {
            GD.Print("Pages : pas de fenêtre (--headless), rien à vérifier.");
            return;
        }
        var checkedPages = 0;
        for (var menu = 0; menu < _menus.Length; menu++)
        {
            for (var page = 0; page < _menus[menu].Pages.Length; page++)
            {
                if (_menus[menu].Pages[page].GreyedReason is not null)
                    continue;
                Open(menu, page);
                for (var frame = 0; frame < 4; frame++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                var needed = _host.GetCombinedMinimumSize().X;
                var room = _pageScroll.Size.X;
                checkedPages++;
                var full = _menus[menu].Pages[page].Full;
                if (_map.IsVisibleInTree() == full)
                    GD.PrintErr($"ERROR: {_menus[menu].Title} › {Heading(_menus[menu].Pages[page])} : carte {(full ? "visible en plein écran" : "cachée")}");
                var name = $"{_menus[menu].Title} › {Heading(_menus[menu].Pages[page])}";
                if (needed > room + 0.5f)
                    GD.PrintErr($"ERROR: page plus large que le panneau : {name} demande {needed:0} px pour {room:0}");
                else
                    GD.Print($"Page {name} : {needed:0} px sur {room:0}");
            }
        }
        Close();
        GD.Print($"Pages : {checkedPages} vérifiées.");
    }
}
