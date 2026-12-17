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
/// Les menus du joueur, d'après le schéma de fonctionnement : une colonne de boutons à gauche, et pour le menu
/// ouvert un panneau avec un onglet par sous-menu. Un nouveau clic sur le même bouton (ou Échap) le ferme.
/// </summary>
public partial class MainMenu : HBoxContainer
{
    /// <summary>Un onglet : son titre et de quoi construire sa page à l'ouverture du menu.</summary>
    private sealed record Page(string Title, System.Func<Control> Create);

    /// <summary>
    /// Un menu et ses onglets ; un menu large prend presque toute la place de la carte (deux colonnes), un menu en plein écran
    /// toute la place : la carte est cachée tant qu'il est ouvert.
    /// </summary>
    private sealed record Menu(string Title, Page[] Pages, bool Wide = false, bool Full = false);

    /// <summary>Le schéma de la nation (ancien Lois → Tableau politique), menu à lui seul en plein écran depuis le 17 décembre 2026.</summary>
    public const string NationSchemeMenu = "Schéma de la nation";

    private const string HelpText =
        "Espace : pause ou reprise\n" +
        "1 à 4 : vitesse (un jour dure 5 s en ×1)\n" +
        "C : fonder une commune (Structure → Création d'entité politique), puis choisir l'emplacement sur la carte\n" +
        "Échap : fermer le menu ouvert\n" +
        "Clic sur une commune de la carte : le menu Communes sur elle ; sur une préfecture : sa fiche dans le menu Structure\n" +
        "Menu Communes : ◀ ▶ passent d'une commune à l'autre, la carte se centre sur elle\n\n" +
        "Un bâtiment se construit dans Communes → Construire, et se gère dans Communes → Unités de production : " +
        "vente au privé, nationalisation, " +
        "postes ouverts, recette et chauffage. Les impôts se changent par une loi (menu Lois) ; " +
        "Économie → Impôts montre ce qu'ils rapportent, et Économie → Budget fixe ce que l'État dépense, poste par poste.";

    private const float PanelWidth = 640;

    private Menu[] _menus = [];
    private readonly List<Button> _buttons = [];
    private PanelContainer _panel = null!;
    private Label _panelTitle = null!;
    private TabContainer _tabs = null!;
    private int _open = -1;
    private GameView _view = null!;
    private MapCanvas _map = null!;

    private const string CommunesMenu = "Communes";
    private const string JournalMenu = "Journal";

    // Au-dessus des onglets du menu Communes : ◀, le nom de la commune choisie, ▶.
    private HBoxContainer _communeBar = null!;
    private Label _communeName = null!;
    private Button _previous = null!;
    private Button _next = null!;

    /// <summary>La commune du menu Communes, gardée d'un onglet à l'autre et quand le menu se ferme.</summary>
    public CommuneFocus Focus { get; } = new();

    /// <summary>Un message en notification (le résultat d'une action finie menu fermé, comme un placement sur la carte).</summary>
    public event System.Action<string>? Message;

    /// <summary>
    /// Fonder une commune (Structure → Création d'entité politique) : le formulaire est rempli (nom, commune qui paie,
    /// charte) ; reste à choisir l'emplacement sur la carte.
    /// </summary>
    public event System.Action<string, string, Demos.Domain.Politics.Orientation>? CommuneSiteRequested;

    /// <summary>Ouvre Structure → Création d'entité politique sur le formulaire de la commune (touche C).</summary>
    public void ShowCommuneCreation()
    {
        var structure = System.Array.FindIndex(_menus, m => m.Title == "Structure");
        if (structure < 0)
            return;
        if (_open != structure)
            Toggle(structure);
        _tabs.CurrentTab = 1;
        if (_tabs.GetCurrentTabControl() is EntityCreationPage page)
            page.ShowCommune();
    }

    /// <summary>Les communes épinglées (Population → Comparatif des communes et onglet « Suivi », 17 décembre 2026).</summary>
    public CommunePins Pins { get; } = new();

    // Le mot que le glossaire montre à son ouverture (un mot lié cliqué), puis null.
    private string? _glossaryId;

    public void Init(GameView view, PlayerDesk desk, MapCanvas map, MessageSettings messages, TrendHistory trends, EventJournal journal)
    {
        _view = view;
        _map = map;
        _menus =
        [
            new("Carte",
            [
                new("Filtres", () => new MapPage(map)),
            ]),
            // Le schéma de la nation façon Democracy, en lecture seule (Lecture de la nation, étape 2, 17 décembre 2026) : un menu
            // à lui seul, juste sous Carte, en plein écran pour la lisibilité (décidé le 17 décembre 2026).
            new(NationSchemeMenu,
            [
                new(NationSchemeMenu, () => new PoliticalBoardPage(view, (menu, tab) => Callable.From(() => OpenTab(menu, tab)).CallDeferred())),
            ], Wide: true, Full: true),
            // La Promesse (maquette du 27 novembre 2026) : le texte signé qui s'efface, la jauge, les blessures.
            new("La Promesse",
            [
                new("Le texte signé", () => new PromisePage(view, desk)),
            ], Wide: true),
            new("Lois",
            [
                new("Code civil", () => new CivilCodePage(view, desk)),
                new("Éditeur de lois", () => new LawCommissionPage(view, desk)),
            ], Wide: true),
            new("Structure",
            [
                new("Gestion des entités politiques", () => new StructurePage(view, desk, ProductionHistory)),
                new("Création d'entité politique", () => new EntityCreationPage(view, desk,
                    (name, payerId, pole) => CommuneSiteRequested?.Invoke(name, payerId, pole))),
                Coming("Organisme", "Les organismes : domaine d'application, pouvoir, postes et fonctionnement."),
            ], Wide: true),
            new("Population",
            [
                new("Besoins", () => new PopulationNeedsPage(view)),
                new("Groupes et attentes", () => new PopulationGroupsPage(view)),
                new("Évolution", () => new PopulationHistoryPage(view, History)),
                new("Légitimité", () => new LegitimacyPage(view, LegitimacyHistory)),
                // Le comparatif de toutes les communes, avec les communes épinglées en tête (17 décembre 2026) ; un double-clic
                // ouvre le menu Communes sur la commune.
                new("Comparatif des communes", () => new CommuneComparisonPage(view, Pins, trends, Focus, ShowCommune)),
            ], Wide: true),
            // Le menu d'une commune (décidé le 20 novembre 2026) : tous ses onglets montrent la commune choisie au-dessus d'eux
            // (Focus), la même quand on change d'onglet.
            new(CommunesMenu,
            [
                new("Unités de production", () => new BuildingsPage(view, desk, ProductionHistory, Focus, map, Close, message => Message?.Invoke(message))),
                new("Construire", () => new ConstructionPage(view, desk, map, Close, message => Message?.Invoke(message), Focus)),
                new("Transport", () => new TransportPage(view, desk, Focus)),
                new("Chaîne de production", () => new ProductionChainPage(view, ShowBuilding, Focus)),
                new("Statistiques", () => new ProductionStatsPage(view, ProductionHistory, Focus)),
                new("Habitants", () => new PopulationOverviewPage(view, Focus)),
                new("Légitimité", () => new CommuneLegitimacyPage(view, Focus)),
            ], Wide: true),
            // Les trois actes (décidé le 30 novembre 2026) : la recherche de l'Athanor (acte II), puis le chantier du Grand Œuvre (acte III).
            new("Recherche",
            [
                new("L'Athanor", () => new AthanorPage(view, desk, message => Message?.Invoke(message))),
                Coming("Projets de recherche", "Viser un objectif précis, plus cher et plus lent."),
            ], Wide: true),
            new("Grand Œuvre",
            [
                new("Le chantier", () => new GreatWorkPage(view, desk, message => Message?.Invoke(message))),
            ], Wide: true),
            new("Économie",
            [
                new("Budget", () => new BudgetPage(view, desk)),
                new("Impôts", () => new RevenuePage(view, desk)),
                new("Stocks", () => new StocksPage(view)),
            ], Wide: true),
            // Le journal des événements et le réglage des messages, en bas de la colonne avant l'Aide (17 décembre 2026 ;
            // avant, un bouton de la barre du haut).
            new(JournalMenu,
            [
                new("Événements", () => new JournalPage(journal)),
                new("Réglage des messages", () => new MessageSettingsPage(messages)),
            ]),
            // Le glossaire, dont les mots liés des fiches ouvrent la page (17 décembre 2026).
            new("Aide",
            [
                Text("Commandes", () => HelpText),
                new("Glossaire", () => new GlossaryPage(_glossaryId)),
            ]),
        ];

        AddThemeConstantOverride("separation", 0);
        MouseFilter = MouseFilterEnum.Ignore;

        var column = new PanelContainer();
        AddChild(column);
        var buttons = new VBoxContainer();
        buttons.AddThemeConstantOverride("separation", 4);
        column.AddChild(buttons);

        var group = new ButtonGroup { AllowUnpress = true };
        for (var index = 0; index < _menus.Length; index++)
        {
            var menu = index;
            var title = _menus[index].Title;
            // Journal et Aide tout en bas de la colonne, sous un filet (17 décembre 2026) : ils informent, ils n'agissent pas
            // sur la partie.
            if (title == JournalMenu)
            {
                buttons.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
                buttons.AddChild(new HSeparator());
            }
            var icon = IconRegistry.GetMenuIcon(title, 24);
            var button = new Button
            {
                Text = $"  {title}",
                Icon = icon,
                ExpandIcon = false,
                ToggleMode = true,
                ButtonGroup = group,
                FocusMode = FocusModeEnum.None,
                Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(175, 48),
            };
            button.Pressed += () => Toggle(menu);
            _buttons.Add(button);
            buttons.AddChild(button);
        }

        _panel = new PanelContainer { CustomMinimumSize = new Vector2(PanelWidth, 0), Visible = false };
        AddChild(_panel);
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 8);
        _panel.AddChild(content);

        var header = new HBoxContainer();
        _panelTitle = UiTheme.Title("");
        _panelTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(_panelTitle);
        var close = new Button { Text = "Fermer", FocusMode = FocusModeEnum.None, TooltipText = "Échap" };
        close.Pressed += Close;
        header.AddChild(close);
        content.AddChild(header);

        // Le menu Communes : la commune choisie au-dessus des onglets, et des flèches pour passer à une autre.
        _communeBar = new HBoxContainer { Visible = false };
        _communeBar.AddThemeConstantOverride("separation", 8);
        _previous = new Button { Text = "◀", FocusMode = FocusModeEnum.None, TooltipText = "Commune précédente", CustomMinimumSize = new Vector2(40, 0) };
        _previous.Pressed += () => Focus.Step(_view.Communes(), -1);
        _communeBar.AddChild(_previous);
        _communeName = UiTheme.Title("");
        _communeName.HorizontalAlignment = HorizontalAlignment.Center;
        _communeName.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _communeBar.AddChild(_communeName);
        _next = new Button { Text = "▶", FocusMode = FocusModeEnum.None, TooltipText = "Commune suivante", CustomMinimumSize = new Vector2(40, 0) };
        _next.Pressed += () => Focus.Step(_view.Communes(), 1);
        _communeBar.AddChild(_next);
        content.AddChild(_communeBar);

        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        _tabs.GetTabBar().FocusMode = FocusModeEnum.None;
        content.AddChild(_tabs);
    }

    public bool IsOpen => _open >= 0;

    /// <summary>Le relevé mensuel de la population, montré dans Population → Évolution (pris par <see cref="Main"/>).</summary>
    public PopulationHistory History { get; } = new();

    /// <summary>Le relevé mensuel des produits, montré dans Communes → Statistiques (pris par <see cref="Main"/>).</summary>
    public ProductionHistory ProductionHistory { get; } = new();

    /// <summary>Le relevé du stock de légitimité, montré dans Population → Légitimité (pris par <see cref="Main"/>).</summary>
    public LegitimacyHistory LegitimacyHistory { get; } = new();

    public void Close()
    {
        if (_open >= 0)
            _buttons[_open].SetPressedNoSignal(false);
        _open = -1;
        _panel.Visible = false;
        _communeBar.Visible = false;
        SetWide(false);
    }

    /// <summary>
    /// Un menu large s'étend sur la place de la carte, dont il laisse un quart visible ; un menu en plein écran la cache
    /// (la carte revient à sa fermeture ou à l'ouverture d'un autre menu).
    /// </summary>
    private void SetWide(bool wide, bool full = false)
    {
        _map.Visible = !full;
        SizeFlagsHorizontal = wide ? SizeFlags.ExpandFill : SizeFlags.Fill;
        SizeFlagsStretchRatio = wide ? 3 : 1;
        _panel.SizeFlagsHorizontal = wide ? SizeFlags.ExpandFill : SizeFlags.Fill;
    }

    /// <summary>Met à jour la page affichée (l'état de la partie change chaque jour).</summary>
    public void Refresh()
    {
        if (_centerOn is { } pending && Engine.GetProcessFrames() > pending.Frame + 1)
        {
            _centerOn = null;
            _map.CenterOnCommune(pending.Id);
        }
        if (_communeBar.Visible)
        {
            // La commune choisie (la première tant qu'aucune ne l'est), et les flèches s'il y en a plusieurs.
            var communes = _view.Communes();
            var current = Focus.Current(communes);
            _communeName.Text = current?.Name ?? "Aucune commune";
            _previous.Disabled = _next.Disabled = communes.Count < 2;
        }
        if (_open >= 0 && _tabs.GetCurrentTabControl() is IMenuPage page)
            page.Refresh();
    }

    /// <summary>
    /// Ouvre le menu Communes sur une commune (cliquée sur la carte) ; s'il est déjà ouvert, il garde son onglet et passe
    /// à cette commune.
    /// </summary>
    public void ShowCommune(string communeId)
    {
        Focus.Select(communeId);
        var communes = System.Array.FindIndex(_menus, m => m.Title == CommunesMenu);
        if (communes >= 0 && _open != communes)
            Toggle(communes);
    }

    /// <summary>
    /// Un clic sur un sentier ou une route de la carte (5 décembre 2026) : le menu Communes s'ouvre sur l'onglet Transport de
    /// la commune qui fait le chantier, avec le bouton « Faire une route ».
    /// </summary>
    public void ShowRoad(string a, string b)
    {
        if (_view.RoadUpgradeOf(a, b)?.CommuneId is not { } communeId)
            return;
        ShowCommune(communeId);
        var communes = System.Array.FindIndex(_menus, m => m.Title == CommunesMenu);
        var transport = communes < 0 ? -1 : System.Array.FindIndex(_menus[communes].Pages, p => p.Title == "Transport");
        if (transport >= 0)
            _tabs.CurrentTab = transport;
    }

    /// <summary>
    /// Un clic sur la carte : une commune ouvre le menu Communes sur elle ; une préfecture, sa fiche dans le menu
    /// Structure.
    /// </summary>
    public void ShowClicked(string structureId)
    {
        if (_view.Communes().Any(c => c.Id == structureId))
            ShowCommune(structureId);
        else
            ShowStructure(structureId);
    }

    /// <summary>
    /// Ouvre le menu Structure sur la fiche d'une structure (une commune ou une préfecture cliquée sur la carte), sans le
    /// refermer s'il est déjà ouvert.
    /// </summary>
    public void ShowStructure(string structureId)
    {
        var structure = System.Array.FindIndex(_menus, m => m.Title == "Structure");
        if (structure < 0)
            return;
        if (_open != structure)
            Toggle(structure);
        _tabs.CurrentTab = 0;
        if (_tabs.GetCurrentTabControl() is StructurePage page)
            page.Show(structureId);
    }

    /// <summary>
    /// Ouvre Communes → Unités de production sur un bâtiment (depuis la Chaîne de production ou le petit schéma) : la
    /// commune du menu devient la sienne.
    /// </summary>
    public void ShowBuilding(string buildingId)
    {
        if (_view.CommuneOf(buildingId) is { } communeId)
            Focus.Select(communeId);
        var production = System.Array.FindIndex(_menus, m => m.Title == CommunesMenu);
        if (production < 0)
            return;
        if (_open != production)
            Toggle(production);
        _tabs.CurrentTab = 0;
        if (_tabs.GetCurrentTabControl() is BuildingsPage page)
            page.Show(buildingId);
    }

    /// <summary>Ouvre un menu par son titre (essais en ligne de commande : « --menu "La Promesse" »).</summary>
    public void OpenMenu(string title)
    {
        var menu = System.Array.FindIndex(_menus, m => m.Title == title);
        if (menu >= 0 && _open != menu)
            Toggle(menu);
    }

    /// <summary>Ouvre un menu sur l'onglet de ce titre (alertes et liste du suivi, 16 décembre 2026).</summary>
    public void OpenTab(string title, string tabTitle)
    {
        var menu = System.Array.FindIndex(_menus, m => m.Title == title);
        if (menu < 0)
            return;
        OpenTab(title, System.Math.Max(0, System.Array.FindIndex(_menus[menu].Pages, p => p.Title == tabTitle)));
    }

    /// <summary>Le bouton du Journal montre le nombre d'événements non lus : « Journal (3) ».</summary>
    public void SetJournalUnread(int unread)
    {
        var index = System.Array.FindIndex(_menus, m => m.Title == JournalMenu);
        if (index >= 0)
            _buttons[index].Text = unread > 0 ? $"  {JournalMenu} ({unread})" : $"  {JournalMenu}";
    }

    /// <summary>Ouvre Aide → Glossaire sur un mot (un mot lié cliqué dans une fiche, 17 décembre 2026).</summary>
    public void ShowGlossary(string id)
    {
        _glossaryId = id;
        OpenTab("Aide", "Glossaire");
        _glossaryId = null;
        if (_tabs.GetCurrentTabControl() is GlossaryPage page)
            page.Show(id);
    }

    /// <summary>Ouvre un onglet du menu Communes sur une commune (alerte de faim, 16 décembre 2026).</summary>
    public void ShowCommuneTab(string communeId, string tabTitle)
    {
        Focus.Select(communeId);
        OpenTab(CommunesMenu, tabTitle);
    }

    /// <summary>Ouvre un menu sur l'un de ses onglets (le rang de l'onglet).</summary>
    public void OpenTab(string title, int tab)
    {
        OpenMenu(title);
        if (tab < _tabs.GetTabCount())
            _tabs.CurrentTab = tab;
    }

    private void Toggle(int menu)
    {
        if (menu == _open)
        {
            Close();
            return;
        }

        // Un menu ouvert sans clic sur son bouton (depuis la carte) : le bouton du menu d'avant se relève aussi.
        if (_open >= 0)
            _buttons[_open].SetPressedNoSignal(false);
        _open = menu;
        _buttons[menu].SetPressedNoSignal(true);
        _panelTitle.Text = _menus[menu].Title;
        _communeBar.Visible = _menus[menu].Title == CommunesMenu;
        SetWide(_menus[menu].Wide, _menus[menu].Full);
        BuildPages(_menus[menu]);
        _panel.Visible = true;
        // Le menu Communes s'ouvre sur sa commune (la dernière choisie) : la carte se centre sur elle, à l'image suivante,
        // une fois le menu élargi (avant, la carte a encore toute la largeur et la commune sortirait de sa part visible).
        if (_communeBar.Visible && Focus.Current(_view.Communes()) is { } commune)
            _centerOn = (commune.Id, Engine.GetProcessFrames());
        Refresh();
    }

    // Une commune sur laquelle centrer la carte, et l'image où on l'a demandé.
    private (string Id, ulong Frame)? _centerOn;

    private void BuildPages(Menu menu)
    {
        foreach (var child in _tabs.GetChildren())
        {
            _tabs.RemoveChild(child);
            child.QueueFree();
        }

        for (var i = 0; i < menu.Pages.Length; i++)
        {
            var page = menu.Pages[i];
            _tabs.AddChild(page.Create());
            // Le titre est posé à part : un nom de nœud ne peut pas contenir de point.
            _tabs.SetTabTitle(i, page.Title);
            var icon = GetTabIcon(page.Title);
            if (icon is not null)
                _tabs.SetTabIcon(i, icon);
        }

        // Un menu sans sous-menu n'affiche pas de barre d'onglets.
        _tabs.TabsVisible = menu.Pages.Length > 1;
        _tabs.CurrentTab = 0;
    }

    private static Texture2D? GetTabIcon(string title) => title switch
    {
        "Filtres" => IconRegistry.GetMenuIcon("Carte", 16),
        "Code civil" or "Éditeur de lois" => IconRegistry.GetMenuIcon("Lois", 16),
        "Gestion des entités politiques" or "Organisme" => IconRegistry.GetMenuIcon("Structure", 16),
        "Création d'entité politique" => IconRegistry.GetCategoryIcon("Administration", 16),
        "Besoins" or "Évolution" or "Habitants" => IconRegistry.GetMenuIcon("Population", 16),
        "Groupes et attentes" => IconRegistry.GetRankIcon(Demos.Domain.Population.Rank.Executives, 16),
        "Unités de production" or "Chaîne de production" => IconRegistry.GetCategoryIcon("Production", 16),
        "Construire" => IconRegistry.GetCategoryIcon("Extraction", 16),
        "Transport" => IconRegistry.GetCategoryIcon("Logistique", 16),
        "Statistiques" => IconRegistry.GetProductIcon("Blé", 16),
        "Projets de recherche" or "Unités de recherche" => IconRegistry.GetMenuIcon("Recherche", 16),
        "Stocks" => IconRegistry.GetMenuIcon("Ressources", 16),
        "Budget" => IconRegistry.GetTreasuryIcon(16),
        "Impôts" => IconRegistry.GetMenuIcon("Lois", 16),
        "Commandes" or "Glossaire" => IconRegistry.GetMenuIcon("Aide", 16),
        "Comparatif des communes" => IconRegistry.GetMenuIcon("Population", 16),
        _ => null,
    };

    private static Page Coming(string title, string description) =>
        new(title, () => new TextPage(null, $"À venir.\n\n{description}"));

    private static Page Text(string title, System.Func<string> describe) =>
        new(title, () => new TextPage(describe));
}
