using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Demos.Game.Map;
using Godot;

namespace Demos.Game;

/// <summary>
/// Économie → Unités de production, en deux boîtes comme le menu Structure. À gauche, les réglages : en haut le choix
/// du bâtiment en descendant la hiérarchie (entité politique → organisme → bâtiment), et en dessous les décisions du
/// joueur sur ce bâtiment (postes ouverts d'un bâtiment public, recette, lignes d'approvisionnement, achats et ventes
/// d'un bâtiment public, chauffage, vente au privé, nationalisation).
/// À droite, un petit schéma (d'où viennent ses matières, où part sa production ; cadre en pointillés ou plein hors de la commune ;
/// un clic sur un autre bâtiment le choisit), puis les informations du bâtiment, en direct. Derrière, le dessin du bâtiment.
/// </summary>
public partial class BuildingsPage : HBoxContainer, IMenuPage
{
    private readonly GameView _view = null!;
    private readonly PlayerDesk _desk = null!;
    private readonly StructurePicker _picker = null!;
    private readonly ProductionHistory _history = null!;
    private readonly CommuneFocus _focus = null!;
    private BuildingBackdrop _backdrop = null!;
    private FlowDiagram _flows = null!;
    private SupplyLinesPanel _supply = null!;
    private PurchaseSalePanel _purchase = null!;
    private string _flowsKey = "";
    // Le bâtiment dont les réglages sont remplis ; au départ, aucun (même pas « aucun bâtiment »).
    private string? _shownId = "\0";
    private Label _name = null!;
    private RichTextLabel _info = null!;
    private Label _message = null!;

    // Un bâtiment confié à un organisme (27 décembre 2026) : ses postes et son combustible sont grisés, le moteur ignorerait le changement.
    private readonly System.Action<string>? _showOrganization;
    private VBoxContainer _managedSection = null!;
    private Label _managedNote = null!;
    private Button _managedLink = null!;
    private readonly List<Button> _lockedButtons = [];

    private VBoxContainer _jobsSection = null!;
    private SpinBox _jobs = null!;
    private Label _jobsNote = null!;
    private VBoxContainer _recipeSection = null!;
    private OptionButton _recipe = null!;
    private VBoxContainer _heatingSection = null!;
    private OptionButton _heating = null!;
    private Label _heatingNote = null!;
    // Ce que les lois faisaient du chauffage au dernier remplissage du menu : il est refait quand elles changent.
    private string _heatingKey = "";
    private VBoxContainer _saleSection = null!;
    private OptionButton _buyer = null!;
    private SpinBox _salePrice = null!;
    private Button _sell = null!;
    private Label _saleNote = null!;
    private readonly List<string> _buyerIds = [];
    private VBoxContainer _nationalizationSection = null!;
    // Le propriétaire d'un bâtiment public : la commune ou l'État (décidé le 8 décembre 2026).
    private VBoxContainer _ownerSection = null!;
    private Label _ownerNote = null!;
    private Button _ownerButton = null!;
    private bool _ownerToState;
    private VBoxContainer _moveSection = null!;
    private Label _moveNote = null!;
    private Button _move = null!;
    // L'état de la terre exploitée et sa régénération (28 décembre 2026).
    private VBoxContainer _landSection = null!;
    private Label _landNote = null!;
    private Button _regenerate = null!;
    // Pour déplacer un bâtiment d'extraction : la carte en mode pose, fermer le menu, dire le résultat (29 novembre 2026).
    private readonly MapCanvas? _map;
    private readonly System.Action? _closeMenu;
    private readonly System.Action<string>? _report;
    private Label _nationalizationNote = null!;
    private Label _noDecision = null!;

    public BuildingsPage(GameView view, PlayerDesk desk, ProductionHistory history, CommuneFocus focus,
        MapCanvas? map = null, System.Action? closeMenu = null, System.Action<string>? report = null,
        System.Action<string>? showOrganization = null)
    {
        _showOrganization = showOrganization;
        _map = map;
        _closeMenu = closeMenu;
        _report = report;
        _view = view;
        _desk = desk;
        _history = history;
        _focus = focus;
        AddThemeConstantOverride("separation", 12);

        // Boîte de gauche : le choix du bâtiment, de l'entité politique au bâtiment, puis les réglages.
        var settings = Column(this);
        _picker = new StructurePicker(settings, allowAll: false);
        _picker.Changed += ShowSheet;
        // Sous le choix du bâtiment, la légende des carrés de couleur de son propriétaire.
        var legendRow = Row(settings);
        legendRow.AddChild(new Control { CustomMinimumSize = new Vector2(90, 0) });
        legendRow.AddChild(UiTheme.OwnershipLegend());
        _message = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _message.AddThemeColorOverride("font_color", UiTheme.Accent);
        settings.AddChild(_message);

        BuildManaged(settings);
        BuildJobs(settings);
        BuildRecipe(settings);
        BuildLand(settings);
        BuildMove(settings);
        _supply = new SupplyLinesPanel(view, desk);
        _supply.Message += message =>
        {
            _message.Text = message;
            _message.Visible = true;
            _flowsKey = "";
        };
        settings.AddChild(_supply);
        _purchase = new PurchaseSalePanel(view, desk);
        _purchase.Message += message =>
        {
            _message.Text = message;
            _message.Visible = true;
            _flowsKey = "";
        };
        settings.AddChild(_purchase);
        BuildHeating(settings);
        BuildOwner(settings);
        BuildSale(settings);
        BuildNationalization(settings);
        _noDecision = new Label { Text = "Aucun réglage pour ce bâtiment.", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _noDecision.AddThemeColorOverride("font_color", UiTheme.Muted);
        settings.AddChild(_noDecision);

        AddChild(new VSeparator());

        // Boîte de droite : les informations du bâtiment choisi.
        // Dans un MarginContainer, les enfants se superposent : le dessin du bâtiment, puis la fiche qui défile par-dessus.
        var sheetBox = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        AddChild(sheetBox);
        _backdrop = new BuildingBackdrop();
        sheetBox.AddChild(_backdrop);
        var information = Column(sheetBox);
        _name = UiTheme.ElementName("");
        information.AddChild(_name);
        // Le petit schéma : d'où viennent ses matières, où part sa production ; un clic sur un autre bâtiment le choisit.
        _flows = new FlowDiagram();
        _flows.BuildingChosen += Show;
        information.AddChild(_flows);
        information.AddChild(UiTheme.RelationLegend());
        // Les informations en lignes « libellé : valeur », en tableau (forme des menus, 22 décembre 2026).
        _info = new HintText { BbcodeEnabled = true, FitContent = true, SizeFlagsHorizontal = SizeFlags.ExpandFill, SelectionEnabled = false };
        _info.AddThemeColorOverride("default_color", UiTheme.Text);
        information.AddChild(_info);
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public BuildingsPage() { }

    // Le texte n'est remis que s'il change : un tableau refait à chaque image clignoterait.
    private void SetInfo(string text)
    {
        if (_info.Text != text)
            _info.Text = text;
    }

    /// <summary>Choisit un bâtiment et montre ses réglages (depuis Économie → Chaîne de production).</summary>
    public void Show(string buildingId)
    {
        // Un bâtiment d'une autre commune (cliqué dans le petit schéma) : le menu passe à sa commune.
        if (_view.CommuneOf(buildingId) is { } communeId)
            _focus.Select(communeId);
        _picker.Refresh(_view.StructureTree());
        _picker.FixEntity(_focus.Id);
        _picker.SelectBuilding(buildingId);
        ShowSheet();
    }

    public void Refresh()
    {
        // Une commune fondée ou un bâtiment construit : les menus déroulants sont refaits, le choix en cours gardé.
        _picker.Refresh(_view.StructureTree());
        // La commune est celle du menu Communes (la pastille de l'en-tête) : seuls ses bâtiments se choisissent ici.
        _picker.FixEntity(_focus.Id);
        if (SelectedId() != _shownId)
            ShowSheet();

        // Le petit schéma suit la partie une fois par jour ; les lignes d'approvisionnement se refont quand elles changent.
        var selected = SelectedId();
        _supply.Refresh(selected);
        _purchase.Refresh(selected);
        var flowsKey = $"{selected}|{_view.Today}";
        if (flowsKey != _flowsKey)
        {
            _flowsKey = flowsKey;
            _flows.SetFlows(_view, _history, selected is null ? null : _view.BuildingFlows(selected));
        }

        if (SelectedId() is not { } id || _desk.SheetOf(id) is not { } sheet)
        {
            _name.Text = "";
            SetInfo("Aucun bâtiment ici.");
            return;
        }

        // Seules les informations suivent la partie ; les réglages en cours de saisie ne bougent pas.
        SetInfo(SheetText.Rows(sheet.Info));
        _jobsNote.Text = $"Capacité {sheet.JobCapacity:N0}. Aujourd'hui {sheet.Jobs:N0} postes ouverts"
            + (sheet.OrganizationId is not null ? ", fixés par l'organisme." : sheet.JobsSetByPlayer ? ", fixés à la main." : sheet.FollowsNeeds ? ", réglés chaque mois selon les besoins du Service commun." : ", réglés automatiquement (licenciements et embauches chaque mois).");
        _saleNote.Text =
            $"Au plus {sheet.MaximumSalePrice:N0} (un an de bénéfice attendu). Coûte {sheet.SaleLegitimacyCost:0.#} de légitimité LI, selon ses emplois " +
            $"(disponible : {sheet.SaleLegitimacyAvailable:F1}).";
        _sell.Disabled = _buyerIds.Count == 0;
        ApplyManaged(sheet);
        RefreshHeating(id, sheet);
        if (sheet.IsPublic)
            RefreshOwner(sheet);
        if (_moveSection.Visible)
            RefreshMove(id);
        if (_landSection.Visible)
            RefreshLand(id);
        if (sheet is { Buyout: { } buyout, Expropriation: { } expropriation })
            _nationalizationNote.Text =
                $"Entreprise {(sheet.IsStruggling ? "en difficulté" : "qui paie ses salaires")}.\n" +
                $"Rachat : {buyout.Price:N0} du trésor et {buyout.LegitimacyCost:0.#} de légitimité CO.\n" +
                $"Expropriation : sans payer, {expropriation.LegitimacyCost:0.#} de légitimité CO.\n" +
                $"(Légitimité CO disponible : {sheet.NationalizationLegitimacyAvailable:F1})";
    }

    private string? SelectedId() => _picker.BuildingId;

    /// <summary>Remplit les réglages pour le bâtiment choisi (à la sélection, et après chaque décision).</summary>
    private void ShowSheet()
    {
        _message.Visible = false;
        _flowsKey = "";
        _shownId = SelectedId();
        var sheet = _shownId is { } id ? _desk.SheetOf(id) : null;
        _name.Text = sheet?.Name ?? "";
        _backdrop.SetBuildingType(_shownId is { } drawn ? _view.MoveOf(drawn).TypeId : null);

        _jobsSection.Visible = sheet is { IsPublic: true, JobCapacity: > 0 };
        _recipeSection.Visible = sheet?.Recipes.Count > 1;
        _heatingSection.Visible = sheet?.HeatingFuels.Count > 0;
        _saleSection.Visible = sheet?.IsPublic == true;
        _ownerSection.Visible = sheet?.IsPublic == true;
        _nationalizationSection.Visible = sheet?.IsPublic == false;
        var move = _shownId is { } shown ? _view.MoveOf(shown) : null;
        _moveSection.Visible = sheet?.IsPublic == true && move is { OnMap: true } && _map is not null;
        _landSection.Visible = _shownId is { } onLand && _view.LandOf(onLand) is not null;
        _noDecision.Visible = sheet is not null && !_jobsSection.Visible && !_recipeSection.Visible
            && !_heatingSection.Visible && !_saleSection.Visible && !_nationalizationSection.Visible && !_moveSection.Visible && !_landSection.Visible;
        _managedSection.Visible = sheet?.OrganizationId is not null;
        if (sheet is null)
            return;
        if (sheet.IsPublic)
            RefreshOwner(sheet);

        _jobs.MaxValue = sheet.JobCapacity;
        _jobs.Value = sheet.Jobs;
        Fill(_recipe, sheet.Recipes, sheet.RecipeIndex);
        _heatingKey = "";
        _buyerIds.Clear();
        _buyerIds.AddRange(sheet.Buyers.Select(b => b.ClassId));
        Fill(_buyer, sheet.Buyers.Select(b => b.Label).ToList(), 0);
        _salePrice.MaxValue = System.Math.Max(0, sheet.MaximumSalePrice);
        _salePrice.Value = sheet.MaximumSalePrice;
        Refresh();
    }

    /// <summary>Après une décision : la fiche reprend l'état du bâtiment, et le résultat s'affiche sous le choix.</summary>
    private void Report(string message)
    {
        ShowSheet();
        _message.Text = message;
        _message.Visible = true;
    }

    private void BuildJobs(VBoxContainer settings)
    {
        _jobsSection = Section(settings, "Postes ouverts (bâtiment public)");
        _jobsNote = Note(_jobsSection);
        var row = Row(_jobsSection);
        _jobs = new SpinBox { MinValue = 0, Step = 1, CustomArrowStep = 10, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddChild(_jobs);
        row.AddChild(Lockable(Action("Fixer à la main", id => _desk.SetJobs(id, (int)_jobs.Value))));
        row.AddChild(Lockable(Action("Revenir à l'automatique", _desk.AutomaticJobs)));
    }

    /// <summary>« Géré par … », avec un lien vers la fiche de l'organisme (27 décembre 2026).</summary>
    private void BuildManaged(VBoxContainer settings)
    {
        _managedSection = Section(settings, "Organisme");
        _managedNote = Note(_managedSection);
        _managedLink = new Button { FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        _managedLink.Pressed += () =>
        {
            if (SelectedId() is { } id && _desk.SheetOf(id)?.OrganizationId is { } organizationId)
                _showOrganization?.Invoke(organizationId);
        };
        _managedSection.AddChild(_managedLink);
    }

    /// <summary>Un bouton grisé quand un organisme gère le bâtiment.</summary>
    private Button Lockable(Button button)
    {
        _lockedButtons.Add(button);
        return button;
    }

    /// <summary>Grise les postes et le combustible d'un bâtiment confié, avec la raison au survol.</summary>
    private void ApplyManaged(BuildingSheet sheet)
    {
        var managed = sheet.OrganizationId is not null;
        var reason = sheet.OrganizationName is { } name ? OrganizationText.LockedReason(name) : "";
        _managedSection.Visible = managed;
        _managedLink.Text = managed ? $"{OrganizationText.ManagedBy(sheet.OrganizationName ?? "")} ▸" : "";
        _managedNote.Text = managed ? OrganizationText.ManagedNote : "";
        foreach (var button in _lockedButtons)
        {
            button.Disabled = managed;
            button.TooltipText = reason;
        }
        _heating.Disabled = managed;
        _heating.TooltipText = reason;
        _jobs.Editable = !managed;
        _jobs.TooltipText = _jobs.GetLineEdit().TooltipText = reason;
        // Les postes que l'organisme change chaque mois se lisent aussi dans la case grisée.
        if (managed && (int)_jobs.Value != sheet.Jobs)
            _jobs.Value = sheet.Jobs;
    }

    private void BuildRecipe(VBoxContainer settings)
    {
        _recipeSection = Section(settings, "Recette");
        var row = Row(_recipeSection);
        _recipe = Option(row);
        row.AddChild(Action("Changer de recette", id => _desk.SetRecipe(id, _recipe.Selected)));
    }

    private void BuildHeating(VBoxContainer settings)
    {
        _heatingSection = Section(settings, "Chauffage");
        var row = Row(_heatingSection);
        _heating = Option(row);
        row.AddChild(Lockable(Action("Changer de combustible", id => _desk.SetHeating(id, _heating.Selected))));
        _heatingNote = Note(_heatingSection);
    }

    /// <summary>
    /// Le combustible vraiment utilisé, lois comprises, et ce qu'elles en disent (27 décembre 2026) : un combustible interdit est grisé, un
    /// combustible à éviter reste au choix (il servira de secours).
    /// </summary>
    private void RefreshHeating(string id, BuildingSheet sheet)
    {
        if (sheet.HeatingFuels.Count == 0 || _view.EnergyRulesOf(id) is not { } rules)
            return;
        var key = $"{id}|{rules.Fuel}|{rules.BannedFuel}|{rules.BannedFuelLaw}|{rules.AvoidedFuel}";
        if (key != _heatingKey)
        {
            _heatingKey = key;
            Fill(_heating, sheet.HeatingFuels, sheet.HeatingFuels.ToList().IndexOf(rules.Fuel));
            for (var index = 0; index < sheet.HeatingFuels.Count; index++)
            {
                var banned = sheet.HeatingFuels[index] == rules.BannedFuel;
                _heating.SetItemDisabled(index, banned);
                _heating.SetItemTooltip(index, banned ? EnergyLawText.Banned(rules) : "");
            }
        }
        _heatingNote.Text = EnergyLawText.Heating(rules);
        _heatingNote.Visible = _heatingNote.Text.Length > 0;
    }

    private void BuildSale(VBoxContainer settings)
    {
        _saleSection = Section(settings, "Vente au privé");
        _saleNote = Note(_saleSection);
        var buyerRow = Row(_saleSection);
        buyerRow.AddChild(new Label { Text = "Acheteur", CustomMinimumSize = new Vector2(80, 0) });
        _buyer = Option(buyerRow);
        var priceRow = Row(_saleSection);
        priceRow.AddChild(new Label { Text = "Prix", CustomMinimumSize = new Vector2(80, 0) });
        _salePrice = new SpinBox { MinValue = 0, Step = 100, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        priceRow.AddChild(_salePrice);
        _sell = Action("Vendre", id =>
        {
            if (_buyer.Selected < 0 || _buyer.Selected >= _buyerIds.Count)
                return null;
            var buyer = _buyerIds[_buyer.Selected];
            var price = _salePrice.Value;
            // Avant de vendre : le jeu prévient si la vente trahit La Promesse, sans l'interdire.
            PromiseWarning.Check(this, _view.PromiseBreachesOfSale(id), "Vendre", "vendre ce bâtiment", () => Report(_desk.Sell(id, buyer, price)));
            return null;
        });
        priceRow.AddChild(_sell);
    }

    /// <summary>
    /// Le propriétaire d'un bâtiment public (décidé le 8 décembre 2026) : la commune par défaut, ou l'État. Le passer à
    /// l'État coûte de la légitimité CO, comme une nationalisation ; le rendre à la commune est gratuit.
    /// </summary>
    private void BuildOwner(VBoxContainer settings)
    {
        _ownerSection = Section(settings, "Propriétaire");
        _ownerNote = Note(_ownerSection);
        _ownerButton = Action("", id => _desk.SetOwner(id, _ownerToState));
        _ownerSection.AddChild(_ownerButton);
    }

    /// <summary>La note et le bouton de la section Propriétaire, selon le propriétaire actuel.</summary>
    private void RefreshOwner(BuildingSheet sheet)
    {
        _ownerToState = !sheet.StateOwned;
        var toState = $"Le passer à l'État coûte {sheet.OwnerChangeLegitimacyCost:0.#} de légitimité CO (disponible : {sheet.OwnerChangeLegitimacyAvailable:F1}).";
        _ownerNote.Text = sheet.OrganizationId is not null
            ? $"Appartient à {(sheet.StateOwned ? "l'État" : "la commune")}, qui reçoit sa production dans son stock ; son organisme paie ses salaires et touche ses ventes.\n"
              + (sheet.StateOwned ? "Le rendre à la commune est gratuit." : toState)
            : sheet.StateOwned
            ? "Appartient à l'État : le trésor paie ses salaires et touche ses ventes ; sa production va au stock de l'État.\n"
              + "Le rendre à la commune est gratuit."
            : "Appartient à la commune : sa caisse paie ses salaires et touche ses ventes ; sa production va au stock de la commune.\n"
              + toState;
        _ownerButton.Text = sheet.StateOwned ? "Rendre à la commune" : "Passer à l'État";
        _ownerButton.Disabled = !sheet.StateOwned && sheet.OwnerChangeLegitimacyAvailable < sheet.OwnerChangeLegitimacyCost;
    }

    private void BuildNationalization(VBoxContainer settings)
    {
        _nationalizationSection = Section(settings, "Nationalisation");
        _nationalizationNote = Note(_nationalizationSection);
        var row = Row(_nationalizationSection);
        var buyout = Action("Racheter", id => Nationalize(id, expropriate: false));
        var expropriate = Action("Exproprier", id => Nationalize(id, expropriate: true));
        buyout.SizeFlagsHorizontal = expropriate.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(buyout);
        row.AddChild(expropriate);
    }

    /// <summary>
    /// Déplacer un bâtiment d'extraction public (décidé le 29 novembre 2026) : coût de transfert (une part des matériaux de
    /// sa construction) et jours d'arrêt ; « Déplacer… » ferme le menu et ouvre la carte en mode pose.
    /// </summary>
    private void BuildMove(VBoxContainer settings)
    {
        _moveSection = Section(settings, "Déplacer (bâtiment d'extraction)");
        _moveNote = Note(_moveSection);
        _move = Action("Déplacer…", BeginMove);
        _moveSection.AddChild(_move);
    }

    /// <summary>La note de la section Déplacer : le coût et l'arrêt, ou pourquoi il ne se déplace pas.</summary>
    private void RefreshMove(string id)
    {
        var move = _view.MoveOf(id);
        var (share, _) = _view.MoveRule;
        _moveNote.Text = move.DaysLeft > 0
            ? $"En déménagement : encore {move.DaysLeft} jours sans production (salaires payés)."
            : move.CanMove
                ? $"Coût de transfert ({share:P0} des matériaux de sa construction) : {move.Cost}.\nArrêt : {move.Days} jours sans production, salaires payés."
                  + (move.Feasible ? "" : "\nMatériaux ou argent insuffisants pour l'instant.")
                : $"Ne se déplace pas : {move.Problem}.";
        _move.Disabled = !move.CanMove || !move.Feasible;
    }

    /// <summary>Régénérer la terre exploitée (décidé le 28 décembre 2026) : payé en légitimité EC, quel que soit le propriétaire.</summary>
    private void BuildLand(VBoxContainer settings)
    {
        _landSection = Section(settings, "Terre exploitée");
        _landNote = Note(_landSection);
        _regenerate = Action("Régénérer la terre", _desk.RegenerateLand);
        _landSection.AddChild(_regenerate);
    }

    /// <summary>La règle, le coût, et la raison d'un refus ; le bouton est grisé quand c'est impossible.</summary>
    private void RefreshLand(string id)
    {
        if (_view.LandOf(id) is not { } land)
            return;
        var problem = _view.LandRegenerationProblem(id);
        _landNote.Text = LandText.Note(land, _view.LandRegenerationRule, _view.LegitimacyOf(Demos.Application.Simulation.LandPole), problem);
        _regenerate.Disabled = problem is not null;
        _regenerate.TooltipText = problem is null ? "" : LandText.Refused(problem);
    }

    /// <summary>Ferme le menu et passe la carte en mode pose ; un clic sur un emplacement permis lance le déménagement.</summary>
    private string? BeginMove(string id)
    {
        var move = _view.MoveOf(id);
        if (_map is null || !move.CanMove || move.CommuneId is not { } communeId || move.TypeId is not { } typeId)
            return null;
        var place = string.Join(" ou ", move.Zones.Select(Demos.Domain.Map.ExtractionSites.ZoneName));
        _closeMenu?.Invoke();
        _map.BeginPlacement(new MapCanvas.PlacementRequest(
            $"déplacer {_view.NameOf(id)}, sur {place}, à {Demos.Domain.Map.MapScale.Format(_view.ExtractionMaxDistance)} de la commune au plus ({move.Days} jours d'arrêt)",
            move.Zones,
            communeId,
            _view.ExtractionMaxDistance,
            position => _view.MoveSiteProblem(id, position),
            // Exploiter au-delà du ressort de la commune peut trahir La Promesse, comme à la construction (avertissement).
            position => PromiseWarning.Check(_map, _view.PromiseBreachesOfConstruction(typeId, move.ProductId, communeId, position), "Déplacer",
                "déplacer ce bâtiment ici", () => (_report ?? Report)(_desk.Move(id, position)))));
        return null;
    }

    /// <summary>Nationaliser, après l'avertissement si l'acte trahit La Promesse.</summary>
    private string? Nationalize(string id, bool expropriate)
    {
        var mode = expropriate ? Demos.Domain.Economy.NationalizationMode.Expropriation : Demos.Domain.Economy.NationalizationMode.Buyout;
        PromiseWarning.Check(this, _view.PromiseBreachesOfNationalization(mode), expropriate ? "Exproprier" : "Racheter",
            expropriate ? "exproprier ce bâtiment" : "racheter ce bâtiment", () => Report(_desk.Nationalize(id, expropriate)));
        return null;
    }

    /// <summary>Un bouton de décision sur le bâtiment choisi : il appelle le bureau du joueur, puis affiche le résultat.</summary>
    private Button Action(string text, System.Func<string, string?> decide)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None };
        button.Pressed += () =>
        {
            if (SelectedId() is { } id && decide(id) is { } message)
                Report(message);
        };
        return button;
    }

    /// <summary>Une des deux boîtes : elle défile si son contenu dépasse la hauteur du menu.</summary>
    private static VBoxContainer Column(Container page)
    {
        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        page.AddChild(scroll);
        var margin = UiTheme.Margin(8);
        scroll.AddChild(margin);
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 8);
        margin.AddChild(column);
        return column;
    }

    /// <summary>Un menu déroulant de choix, avec son intitulé à gauche.</summary>
    private static OptionButton Choice(VBoxContainer column, string label)
    {
        var row = Row(column);
        row.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(80, 0) });
        return Option(row);
    }

    private static VBoxContainer Section(VBoxContainer column, string title)
    {
        // Le séparateur est dans la section : il disparaît avec elle.
        var section = new VBoxContainer();
        section.AddThemeConstantOverride("separation", 6);
        section.AddChild(new HSeparator());
        section.AddChild(UiTheme.Section(title));
        column.AddChild(section);
        return section;
    }

    private static HBoxContainer Row(VBoxContainer section)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        section.AddChild(row);
        return row;
    }

    private static Label Note(VBoxContainer section)
    {
        var note = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        note.AddThemeColorOverride("font_color", UiTheme.Muted);
        section.AddChild(note);
        return note;
    }

    private static OptionButton Option(HBoxContainer row)
    {
        // Le menu ne prend pas la largeur de son plus long choix, et coupe le texte s'il le faut : sinon un long nom de
        // recette élargirait sa boîte aux dépens de l'autre.
        var option = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            FocusMode = FocusModeEnum.None,
            FitToLongestItem = false,
            ClipText = true,
        };
        row.AddChild(option);
        return option;
    }

    private static void Fill(OptionButton option, IReadOnlyList<string> items, int selected)
    {
        option.Clear();
        foreach (var item in items)
        {
            var icon = IconRegistry.GetProductIcon(item, 18);
            if (icon != null)
                option.AddIconItem(icon, item);
            else
                option.AddItem(item);
        }
        if (items.Count > 0)
            option.Select(System.Math.Clamp(selected, 0, items.Count - 1));
    }
}
