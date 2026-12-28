using System.Collections.Generic;
using System.Linq;
using System.Text;
using Demos.Application;
using Demos.Domain.Politics;
using Godot;

namespace Demos.Game;

/// <summary>
/// Politique → Organisme (maquette validée le 27 décembre 2026) : en haut, un bouton par organisme et « Créer un organisme » ;
/// dessous, le formulaire de création ou la fiche de l'organisme choisi (caisse, bâtiments, réglages, dernières décisions,
/// dissolution). Les chiffres et les refus viennent de <see cref="GameView"/>, les actions passent par le bureau du joueur.
/// </summary>
public partial class OrganizationPage : ScrollContainer, IMenuPage
{
    private readonly GameView _view = null!;
    private readonly PlayerDesk _desk = null!;
    private readonly CommuneFocus _focus = null!;
    private readonly System.Action<string> _showBuilding = null!;

    private HFlowContainer _list = null!;
    private Label _message = null!;
    private VBoxContainer _empty = null!;
    private Button _firstCreate = null!;
    private VBoxContainer _creation = null!;
    private VBoxContainer _sheet = null!;
    private string _listShape = "";
    private string? _selected;
    private bool _creating;

    // Création
    private OrganizationDraft _draft = new();
    private OptionButton _domain = null!;
    private OptionButton _territory = null!;
    private readonly List<string> _territoryIds = [];
    private string _territoryShape = "";
    private LineEdit _name = null!;
    private VBoxContainer _candidates = null!;
    private string _candidatesShape = "\0";
    private SettingsForm _creationForm = null!;
    private RichTextLabel _plan = null!;
    private Label _closing = null!;
    private Label _creationWarning = null!;
    private Label _problem = null!;
    private Button _create = null!;
    private string _planKey = "";

    // Fiche
    private OrganizationDraft _edit = new();
    private Label _sheetName = null!;
    private Label _sheetTerritory = null!;
    private Label _warning = null!;
    private RichTextLabel _figures = null!;
    private VBoxContainer _buildings = null!;
    private string _buildingsShape = "\0";
    private HBoxContainer _addRow = null!;
    private OptionButton _addable = null!;
    private readonly List<string> _addableIds = [];
    private string _addableShape = "\0";
    private SettingsForm _sheetForm = null!;
    private Button _apply = null!;
    private RichTextLabel _decisions = null!;
    private string _suggestedKey = "";
    private double _suggestedInForce;
    private Button _dissolve = null!;

    public OrganizationPage(GameView view, PlayerDesk desk, CommuneFocus focus, System.Action<string> showBuilding)
    {
        _view = view;
        _desk = desk;
        _focus = focus;
        _showBuilding = showBuilding;
        HorizontalScrollMode = ScrollMode.Disabled;
        var margin = UiTheme.Margin(8);
        // À droite, la place de la barre de défilement.
        margin.AddThemeConstantOverride("margin_right", 18);
        AddChild(margin);
        var column = Column(margin);

        _list = new HFlowContainer();
        _list.AddThemeConstantOverride("h_separation", 8);
        _list.AddThemeConstantOverride("v_separation", 6);
        column.AddChild(_list);
        _message = Wrapped(column, UiTheme.Accent);
        _message.Visible = false;

        _empty = Column(column);
        _empty.AddChild(new Label { Text = OrganizationText.None });
        Wrapped(_empty, UiTheme.Muted).Text = OrganizationText.Intro;
        _firstCreate = Command("Créer un organisme", ShowCreation);
        _empty.AddChild(_firstCreate);

        _creation = Column(column);
        BuildCreation(_creation);
        _sheet = Column(column);
        BuildSheet(_sheet);
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public OrganizationPage() { }

    /// <summary>Montre la fiche d'un organisme (lien d'un bâtiment confié, message du journal) ; dissous, la page reste sur la liste.</summary>
    public void Show(string organizationId)
    {
        if (_view.OrganizationOf(organizationId) is not { } organization)
            return;
        _message.Visible = false;
        Select(organization);
        Refresh();
    }

    public void Refresh()
    {
        var organizations = _view.OrganizationList();
        // Un organisme dissous n'a plus de fiche ; sans choix, la première s'ouvre.
        if (!_creating && organizations.All(o => o.Id != _selected))
        {
            if (organizations.Count > 0)
                Select(organizations[0]);
            else
                _selected = null;
        }

        RefreshList(organizations);
        var shown = _creating ? null : organizations.FirstOrDefault(o => o.Id == _selected);
        _empty.Visible = !_creating && shown is null;
        _creation.Visible = _creating;
        _sheet.Visible = shown is not null;
        if (_creating)
            RefreshCreation();
        else if (shown is not null)
            RefreshSheet(shown);
    }

    private void Select(OrganizationView organization)
    {
        _creating = false;
        _selected = organization.Id;
        _edit = OrganizationDraft.Of(organization.Domain, organization.Settings);
        Fill(_sheetForm, _edit);
        _listShape = _suggestedKey = "";
    }

    /// <summary>Montre un brouillon dans un formulaire, avec les choix de son domaine.</summary>
    private void Fill(SettingsForm form, OrganizationDraft draft)
    {
        form.Fill(draft, _view.ObjectivesFor(draft.Domain), _view.PrioritiesFor(draft.Domain));
    }

    /// <summary>La Promesse, gagnée ou perdue page ouverte, change les objectifs possibles.</summary>
    private void FollowChoices(SettingsForm form, OrganizationDraft draft)
    {
        if (!form.Objectives.SequenceEqual(_view.ObjectivesFor(draft.Domain)))
            Fill(form, draft);
    }

    private void ShowCreation()
    {
        _creating = true;
        _selected = null;
        _message.Visible = false;
        _draft = new OrganizationDraft();
        _domain.Select(_domain.GetItemIndex((int)_draft.Domain));
        Fill(_creationForm, _draft);
        _listShape = _territoryShape = _planKey = "";
        _candidatesShape = "\0";
        Refresh();
    }

    private void Say(string message)
    {
        _message.Text = message;
        _message.Visible = true;
        _planKey = _suggestedKey = "";
        Refresh();
    }

    /// <summary>Un bouton par organisme, puis « Créer un organisme » ; refaits seulement quand la liste ou le choix change.</summary>
    private void RefreshList(IReadOnlyList<OrganizationView> organizations)
    {
        var shape = $"{_creating}|{_selected}|{string.Join(";", organizations.Select(o => $"{o.Id}:{o.Name}"))}";
        if (shape == _listShape)
            return;
        _listShape = shape;
        Clear(_list);
        _list.Visible = organizations.Count > 0 || _creating;
        foreach (var organization in organizations)
        {
            var id = organization.Id;
            var button = Command(organization.Name, () => Show(id));
            button.ToggleMode = true;
            button.SetPressedNoSignal(id == _selected);
            _list.AddChild(button);
        }
        var create = Command("+ Créer un organisme", ShowCreation);
        create.ToggleMode = true;
        create.SetPressedNoSignal(_creating);
        _list.AddChild(create);
    }

    // ---- Création ----------------------------------------------------------------------------------------------------

    private void BuildCreation(VBoxContainer column)
    {
        column.AddChild(UiTheme.Section("Création"));
        _domain = Menu(Row(column, "Domaine"));
        _domain.TooltipText = "Ce qu'il gère. Une entité peut avoir un organisme par domaine.";
        foreach (var domain in System.Enum.GetValues<OrganizationDomain>())
            _domain.AddItem(OrganizationText.Domain(domain), (int)domain);
        _domain.ItemSelected += index => ChooseDomain((OrganizationDomain)_domain.GetItemId((int)index));
        _territory = Menu(Row(column, "Territoire"));
        _territory.TooltipText = "L'entité qui le crée : ses bâtiments peuvent lui être confiés, et sa caisse verse le budget (le trésor pour tout le pays).";
        _territory.ItemSelected += index =>
        {
            if (index >= 0 && index < _territoryIds.Count)
                ChooseTerritory(_territoryIds[(int)index]);
        };
        _name = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _name.TextChanged += text => _draft.SetName(text);
        Row(column, "Nom").AddChild(_name);

        column.AddChild(UiTheme.Section("Bâtiments à confier"));
        _candidates = Column(column, 2);

        column.AddChild(UiTheme.Section("Réglages"));
        _creationForm = new SettingsForm(column, () => _planKey = "");
        _creationWarning = Wrapped(column, UiTheme.Danger);

        column.AddChild(UiTheme.Section("Avant de valider"));
        _plan = Text(column);
        _closing = Wrapped(column, UiTheme.Muted);
        _problem = Wrapped(column, UiTheme.Danger);
        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        _create = Command("Créer l'organisme", Create);
        buttons.AddChild(_create);
        buttons.AddChild(Command("Annuler", () =>
        {
            _creating = false;
            _message.Visible = false;
            Refresh();
        }));
        column.AddChild(buttons);
    }

    private void ChooseDomain(OrganizationDomain domain)
    {
        _draft.SetDomain(domain);
        Fill(_creationForm, _draft);
        ShowName();
        Refresh();
    }

    private void ChooseTerritory(string id)
    {
        _draft.SetManager(id, _view.NameOf(id));
        ShowName();
    }

    private void ShowName()
    {
        if (_name.Text != _draft.Name)
            _name.Text = _draft.Name;
        _planKey = "";
    }

    private void RefreshCreation()
    {
        FillTerritories();
        if (_draft.ManagerId is not { } managerId)
            return;

        var available = _view.BuildingsForOrganization(_draft.Domain, managerId);
        _draft.KeepOnly(available.Select(b => b.Id));
        FillCandidates(managerId, available);

        // Le plan est redemandé au moteur à chaque changement du formulaire, et une fois par jour.
        var key = $"{_draft.Domain}|{managerId}|{string.Join(",", _draft.Buildings.Order())}|{_draft.Objective}|{_view.Today}";
        if (key != _planKey)
        {
            _planKey = key;
            var plan = _view.PlanOrganization(_draft.Domain, managerId, _draft.Buildings, _draft.Objective);
            _draft.Suggest(plan.SuggestedBudget);
            Set(_plan, SheetText.Rows(new (string, string)[]
            {
                ("Coût", $"{plan.LegitimacyCost:0.#} de légitimité {plan.LegitimacyPole.Code} ({LegitimacyText.Amount(_view.LegitimacyOf(plan.LegitimacyPole))} disponible)"),
                ("Direction", OrganizationText.Directors(plan.Directors)),
                ("Salaires par mois", OrganizationText.Money(plan.MonthlyWages)),
                ("Ventes par mois", OrganizationText.Money(plan.MonthlySales)),
            }));
            _closing.Text = OrganizationText.ClosesPosts(_draft.Domain, plan) ?? "";
            _closing.Visible = _closing.Text.Length > 0;
            _problem.Text = plan.Problem is { } problem ? OrganizationText.Refusal(problem) : "";
            _problem.Visible = plan.Problem is not null;
            _create.Disabled = plan.Problem is not null;
            _create.TooltipText = _problem.Text;
        }
        FollowChoices(_creationForm, _draft);
        _creationForm.Refresh();
        Warn(_creationWarning, OrganizationText.LowBudget(_draft.Budget, _draft.Suggested,
            available.Any(b => IsWater(b) && _draft.Buildings.Contains(b.Id))));
    }

    /// <summary>Le pays, les préfectures et les communes, en retrait sous ce qui les contient ; d'abord la commune des menus.</summary>
    private void FillTerritories()
    {
        var entities = new List<(StructureNode Node, int Depth)>();
        void Visit(StructureNode node, int depth)
        {
            entities.Add((node, depth));
            foreach (var child in node.Children.Where(c => c.Kind is StructureNodeKind.Prefecture or StructureNodeKind.Commune))
                Visit(child, depth + 1);
        }
        foreach (var root in _view.StructureTree())
            Visit(root, 0);
        var shape = string.Join(";", entities.Select(e => $"{e.Node.Id}:{e.Node.Name}:{e.Depth}"));
        if (shape == _territoryShape)
            return;
        _territoryShape = shape;
        _territoryIds.Clear();
        _territory.Clear();
        foreach (var (node, depth) in entities)
        {
            _territoryIds.Add(node.Id);
            _territory.AddItem(new string(' ', 4 * depth) + node.Name + node.Kind switch
            {
                StructureNodeKind.State => " (tout le pays)",
                StructureNodeKind.Prefecture => " (préfecture)",
                _ => "",
            });
        }
        var wanted = _draft.ManagerId is { } current && _territoryIds.Contains(current) ? current : _focus.Current(_view.Communes())?.Id;
        var index = wanted is null ? -1 : _territoryIds.IndexOf(wanted);
        if (index < 0 && _territoryIds.Count > 0)
            index = 0;
        if (index < 0)
            return;
        _territory.Select(index);
        ChooseTerritory(_territoryIds[index]);
    }

    private void FillCandidates(string managerId, IReadOnlyList<OrganizationBuildingView> available)
    {
        // Les chiffres suivent la partie une fois par jour ; les cases cochées le restent.
        var shape = $"{_draft.Domain}|{managerId}|{_view.Today}|{string.Join(";", available.Select(b => b.Id))}";
        if (shape == _candidatesShape)
            return;
        _candidatesShape = shape;
        Clear(_candidates);
        if (available.Count == 0)
            Wrapped(_candidates, UiTheme.Muted).Text = "Aucun bâtiment public à confier dans ce territoire.";
        foreach (var building in available)
        {
            var id = building.Id;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            var box = new CheckBox
            {
                Text = NameIn(managerId, building),
                ButtonPressed = _draft.Buildings.Contains(id),
                FocusMode = FocusModeEnum.None,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            };
            box.Toggled += chosen =>
            {
                _draft.Toggle(id, chosen);
                _planKey = "";
            };
            row.AddChild(box);
            row.AddChild(UiTheme.Caption($"{building.Jobs:N0} postes · salaires {OrganizationText.Money(building.MonthlyWages)}, "
                + $"ventes {OrganizationText.Money(building.MonthlySales)} par mois"));
            _candidates.AddChild(row);
        }
    }

    private void Create()
    {
        if (_draft.ManagerId is not { } managerId)
            return;
        _creationForm.Commit();
        var (id, message) = _desk.CreateOrganization(_draft.Domain, managerId, _draft.Name, _draft.Buildings.ToList(), _draft.Settings);
        if (id is not null && _view.OrganizationOf(id) is { } organization)
            Select(organization);
        Say(message);
    }

    // ---- Fiche -------------------------------------------------------------------------------------------------------

    private void BuildSheet(VBoxContainer column)
    {
        _sheetName = UiTheme.ElementName("");
        column.AddChild(_sheetName);
        _sheetTerritory = UiTheme.Caption("");
        column.AddChild(_sheetTerritory);
        _warning = Wrapped(column, UiTheme.Danger);
        _figures = Text(column);

        column.AddChild(UiTheme.Section("Bâtiments"));
        _buildings = Column(column, 4);
        _addRow = new HBoxContainer();
        _addRow.AddThemeConstantOverride("separation", 8);
        _addable = Menu(_addRow);
        _addRow.AddChild(Command("Confier", () =>
        {
            if (_selected is { } id && _addable.Selected >= 0 && _addable.Selected < _addableIds.Count)
                Say(_desk.AddToOrganization(id, _addableIds[_addable.Selected]));
        }));
        column.AddChild(_addRow);

        column.AddChild(UiTheme.Section("Réglages"));
        Wrapped(column, UiTheme.Muted).Text = OrganizationText.SettingsNote;
        _sheetForm = new SettingsForm(column, () => _suggestedKey = "");
        _apply = Command("Appliquer les réglages", () =>
        {
            _sheetForm.Commit();
            if (_selected is { } id)
                Say(_desk.SetOrganizationSettings(id, _edit.Settings));
        });
        column.AddChild(_apply);

        column.AddChild(UiTheme.Section("Dernières décisions"));
        _decisions = Text(column);

        column.AddChild(new HSeparator());
        _dissolve = Command("Dissoudre l'organisme", AskDissolve);
        _dissolve.AddThemeColorOverride("font_color", UiTheme.Danger);
        column.AddChild(_dissolve);
    }

    private void RefreshSheet(OrganizationView organization)
    {
        _sheetName.Text = organization.Name;
        _sheetTerritory.Text = $"{OrganizationText.Domain(organization.Domain)} · territoire : {organization.ManagerName}";

        // Le budget proposé, pour l'objectif en vigueur (l'alerte) et pour celui du formulaire.
        var ids = organization.Buildings.Select(b => b.Id).ToList();
        var key = $"{organization.Id}|{string.Join(",", ids)}|{organization.Settings.Objective}|{_edit.Objective}|{_view.Today}";
        if (key != _suggestedKey)
        {
            _suggestedKey = key;
            double SuggestedFor(OrganizationObjective objective) =>
                _view.PlanOrganization(organization.Domain, organization.ManagerId, ids, objective).SuggestedBudget;
            _suggestedInForce = SuggestedFor(organization.Settings.Objective);
            _edit.Suggest(_edit.Objective == organization.Settings.Objective ? _suggestedInForce : SuggestedFor(_edit.Objective));
        }
        Warn(_warning, OrganizationText.LowBudget(organization.Settings.MonthlyBudget, _suggestedInForce, organization.Buildings.Any(IsWater)));

        var staffing = organization.Staffing <= 0
            ? $"[color=#{UiTheme.Danger.ToHtml(false)}]aucun cadre en poste : il ne décide rien[/color]"
            : $"{organization.Staffing:P0} des postes pourvus";
        var now = organization.CoverageThisMonth is { } share ? $" Depuis le début de ce mois : {share:P0}." : "";
        Set(_figures, Table(
            ("Caisse", $"{OrganizationText.Money(organization.Fund)} sur {OrganizationText.Money(organization.FundCeiling)}", OrganizationText.FundHint),
            ("Ventes du mois fini", OrganizationText.Money(organization.SalesLastMonth), OrganizationText.SalesHint),
            ("Direction", $"{OrganizationText.Directors(organization.Directors)}, {staffing}", OrganizationText.StaffingHint),
            (OrganizationText.CoverageLabel(organization.Domain), OrganizationText.Coverage(organization.Domain, organization.CoverageLastMonth),
                OrganizationText.CoverageHint(organization.Domain) + now)));

        FillBuildings(organization);
        FillAddable(organization);
        FollowChoices(_sheetForm, _edit);
        _sheetForm.Refresh();
        _sheetForm.ImposeHousingFirst(organization.HousingFirstLaw);
        _apply.Disabled = _edit.Settings == organization.Settings;
        _apply.TooltipText = _apply.Disabled ? "Aucun réglage changé" : "";

        Set(_decisions, organization.Decisions.Count == 0
            ? SheetText.Muted(OrganizationText.NoDecision)
            : string.Join("\n", organization.Decisions.Select(DecisionLine)));
    }

    private static string DecisionLine(OrganizationDecision decision)
    {
        var text = SheetText.Escape(decision.Text);
        return $"{SheetText.Muted(WorldText.DayLabel(decision.Date))}  "
            + (OrganizationText.IsAlert(decision.Kind) ? $"[color=#{UiTheme.Danger.ToHtml(false)}]{text}[/color]" : text);
    }

    private void FillBuildings(OrganizationView organization)
    {
        var shape = $"{organization.Id}|{string.Join(";", organization.Buildings.Select(b => $"{b.Id}:{b.Name}:{b.Jobs}:{b.JobCapacity}"))}";
        if (shape == _buildingsShape)
            return;
        _buildingsShape = shape;
        Clear(_buildings);
        if (organization.Buildings.Count == 0)
            Wrapped(_buildings, UiTheme.Muted).Text = "Aucun bâtiment confié.";
        foreach (var building in organization.Buildings)
        {
            var id = building.Id;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            row.AddChild(new Label
            {
                Text = NameIn(organization.ManagerId, building),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            });
            if (building.JobCapacity > 0)
                row.AddChild(UiTheme.Caption($"{building.Jobs:N0} postes ouverts sur {building.JobCapacity:N0}"));
            row.AddChild(Command("Voir", () => _showBuilding(id)));
            var take = Command("Reprendre", () => Say(_desk.RemoveFromOrganization(id)));
            take.TooltipText = "Le bâtiment revient à son propriétaire. On peut le confier de nouveau, gratuitement.";
            row.AddChild(take);
            _buildings.AddChild(row);
        }
    }

    private void FillAddable(OrganizationView organization)
    {
        var available = _view.BuildingsForOrganization(organization.Domain, organization.ManagerId);
        _addRow.Visible = available.Count > 0;
        var shape = $"{organization.Id}|{string.Join(";", available.Select(b => $"{b.Id}:{b.Name}"))}";
        if (shape == _addableShape)
            return;
        _addableShape = shape;
        _addableIds.Clear();
        _addable.Clear();
        foreach (var building in available)
        {
            _addableIds.Add(building.Id);
            _addable.AddItem(NameIn(organization.ManagerId, building));
        }
    }

    private void AskDissolve()
    {
        if (_selected is not { } id || _view.OrganizationOf(id) is not { } organization)
            return;
        var cost = _view.PlanOrganization(organization.Domain, organization.ManagerId, []).LegitimacyCost;
        var dialog = new ConfirmationDialog
        {
            Theme = UiTheme.Create(),
            Title = "Dissoudre l'organisme",
            OkButtonText = "Dissoudre",
            CancelButtonText = "Revenir",
            DialogAutowrap = true,
            DialogText = OrganizationText.Dissolve(organization, cost),
            MinSize = new Vector2I(520, 0),
        };
        GetTree().Root.AddChild(dialog);
        dialog.Confirmed += () =>
        {
            var message = _desk.DissolveOrganization(id);
            // La page peut avoir été fermée pendant que la fenêtre était ouverte.
            if (IsInstanceValid(this) && IsInsideTree())
                Say(message);
        };
        dialog.VisibilityChanged += () =>
        {
            if (!dialog.Visible)
                dialog.QueueFree();
        };
        dialog.PopupCentered();
        dialog.GetCancelButton().CallDeferred(Control.MethodName.GrabFocus);
    }

    // ---- Petits éléments ---------------------------------------------------------------------------------------------

    private static bool IsWater(OrganizationBuildingView building) => building.ProductId == Demos.Domain.Economy.Energy.Water;

    /// <summary>Le nom d'un bâtiment, avec sa commune quand le territoire en a plusieurs.</summary>
    private string NameIn(string managerId, OrganizationBuildingView building) =>
        building.CommuneId == managerId ? building.Name : $"{building.Name} — {_view.NameOf(building.CommuneId)}";

    private static void Warn(Label label, string? text)
    {
        label.Text = text is null ? "" : $"⚠ {text}";
        label.Visible = text is not null;
    }

    /// <summary>Des lignes « libellé, valeur » dont le libellé a une bulle ; la valeur est déjà en BBCode.</summary>
    private static string Table(params (string Label, string Value, string Hint)[] rows)
    {
        var text = new StringBuilder("[table=2]");
        foreach (var (label, value, hint) in rows)
            text.Append($"[cell padding=0,2,18,2]{SheetText.Muted(label, hint)}[/cell][cell expand=1 padding=0,2,0,2]{value}[/cell]");
        return text.Append("[/table]").ToString();
    }

    // Le texte n'est remis que s'il change : sinon sa bulle d'aide clignoterait.
    private static void Set(RichTextLabel label, string text)
    {
        if (label.Text != text)
            label.Text = text;
    }

    private static void Clear(Container container)
    {
        foreach (var child in container.GetChildren())
        {
            container.RemoveChild(child);
            child.QueueFree();
        }
    }

    private static Button Command(string text, System.Action act)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        button.Pressed += act;
        return button;
    }

    private static VBoxContainer Column(Container parent, int separation = 8)
    {
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", separation);
        parent.AddChild(column);
        return column;
    }

    private static HBoxContainer Row(VBoxContainer column, string label, string hint = "")
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(130, 0), TooltipText = hint, MouseFilter = MouseFilterEnum.Pass });
        column.AddChild(row);
        return row;
    }

    private static OptionButton Menu(HBoxContainer row)
    {
        var menu = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None, FitToLongestItem = false, ClipText = true };
        row.AddChild(menu);
        return menu;
    }

    private static Label Wrapped(Container column, Color color)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        label.AddThemeColorOverride("font_color", color);
        column.AddChild(label);
        return label;
    }

    private static RichTextLabel Text(Container column)
    {
        var text = new HintText { BbcodeEnabled = true, FitContent = true, ScrollActive = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        text.AddThemeColorOverride("default_color", UiTheme.Text);
        column.AddChild(text);
        return text;
    }

    /// <summary>
    /// Les réglages d'un organisme (objectif, budget, règles), les mêmes à la création et sur la fiche : ils écrivent dans un
    /// brouillon, que la page envoie au moteur.
    /// </summary>
    private sealed class SettingsForm
    {
        private readonly Dictionary<OrganizationObjective, Button> _objectives = [];
        private readonly HBoxContainer _objectiveRow;
        private readonly System.Action _changed;
        private readonly OptionButton _serveFirst;
        private readonly Label _serveFirstLabel;
        private readonly Label _housingLaw;
        private readonly HBoxContainer _housingRow;
        private readonly Dictionary<OrganizationHeating, Button> _heatings = [];
        private readonly HBoxContainer _heatingRow;
        private readonly CheckBox _canBuild;
        private readonly CheckBox _choosesFuels;
        private readonly Label _suggested;
        private OrganizationDraft _draft = new();
        private bool _filling;

        public SettingsForm(VBoxContainer column, System.Action changed)
        {
            _changed = changed;
            _objectiveRow = Row(column, "Objectif");

            var budget = Row(column, "Budget par mois", OrganizationText.BudgetHint);
            Budget = new SpinBox
            {
                MinValue = 0, MaxValue = 10_000_000, Step = 1, CustomArrowStep = 100, AllowGreater = true, Suffix = "¤", CustomMinimumSize = new Vector2(150, 0),
                Alignment = HorizontalAlignment.Right,
            };
            Budget.ValueChanged += value =>
            {
                if (!_filling)
                    _draft.SetBudget(value);
            };
            budget.AddChild(Budget);
            _suggested = UiTheme.Caption("");
            _suggested.TooltipText = OrganizationText.BudgetHint;
            _suggested.MouseFilter = MouseFilterEnum.Pass;
            budget.AddChild(_suggested);
            UseSuggested = Command("Reprendre le budget proposé", () =>
            {
                _draft.UseSuggested();
                ShowBudget();
            });
            budget.AddChild(UseSuggested);

            var serveFirst = Row(column, "Servir d'abord");
            _serveFirstLabel = serveFirst.GetChild<Label>(0);
            _serveFirst = Menu(serveFirst);
            _serveFirst.ItemSelected += index => _draft.ServeFirst = (OrganizationPriority)_serveFirst.GetItemId((int)index);
            _housingLaw = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _housingLaw.AddThemeColorOverride("font_color", UiTheme.Muted);
            _housingRow = Row(column, "");
            _housingRow.AddChild(_housingLaw);
            _housingRow.Visible = false;
            _heatingRow = Row(column, "Chauffage", OrganizationText.HeatingHint);
            var heatings = new ButtonGroup();
            foreach (var heating in System.Enum.GetValues<OrganizationHeating>())
            {
                var button = new Button
                {
                    Text = OrganizationText.Heating(heating), TooltipText = OrganizationText.HeatingChoiceHint(heating),
                    ToggleMode = true, ButtonGroup = heatings, FocusMode = FocusModeEnum.None,
                };
                button.Pressed += () => _draft.Heating = heating;
                _heatings[heating] = button;
                _heatingRow.AddChild(button);
            }
            _canBuild = Check(column, "Peut construire seul, avec sa caisse", "", value => _draft.CanBuild = value);
            _choosesFuels = Check(column, "Choisit aussi le combustible des autres bâtiments publics", OrganizationText.FuelsHint,
                value => _draft.ChoosesFuels = value);
        }

        public SpinBox Budget { get; }

        public Button UseSuggested { get; }

        public IReadOnlyCollection<OrganizationObjective> Objectives => _objectives.Keys;

        public Button ObjectiveButton(OrganizationObjective objective) => _objectives[objective];

        public Button HeatingButton(OrganizationHeating heating) => _heatings[heating];

        /// <summary>Une loi qui sert les logements d'abord remplace ce réglage : il est grisé, avec le nom de la loi (27 décembre 2026).</summary>
        public void ImposeHousingFirst(string? law)
        {
            _serveFirst.Disabled = law is not null;
            _serveFirst.TooltipText = law is null ? "" : EnergyLawText.HousingFirst(law);
            _housingRow.Visible = law is not null;
            _housingLaw.Text = law is null ? "" : EnergyLawText.HousingFirst(law);
        }

        /// <summary>Montre un brouillon, avec les objectifs et les priorités que le moteur propose pour son domaine.</summary>
        public void Fill(OrganizationDraft draft, IReadOnlyList<OrganizationObjective> objectives, IReadOnlyList<OrganizationPriority> priorities)
        {
            _draft = draft;
            draft.Offer(objectives, priorities);
            foreach (var button in _objectives.Values)
            {
                _objectiveRow.RemoveChild(button);
                button.QueueFree();
            }
            _objectives.Clear();
            var group = new ButtonGroup();
            foreach (var objective in objectives)
            {
                var button = new Button
                {
                    Text = OrganizationText.Objective(objective), TooltipText = OrganizationText.ObjectiveHint(objective),
                    ToggleMode = true, ButtonGroup = group, FocusMode = FocusModeEnum.None,
                };
                button.SetPressedNoSignal(objective == draft.Objective);
                button.Pressed += () =>
                {
                    _draft.Objective = objective;
                    _changed();
                };
                _objectives[objective] = button;
                _objectiveRow.AddChild(button);
            }
            _serveFirst.Clear();
            foreach (var priority in priorities)
                _serveFirst.AddItem(OrganizationText.Priority(priority), (int)priority);
            _serveFirstLabel.TooltipText = OrganizationText.PriorityHint(draft.Domain);
            _canBuild.TooltipText = OrganizationText.BuildHint(draft.Domain);
            // Chaque organisme choisit le combustible de ses bâtiments : celui de l'énergie selon son objectif (il peut aussi choisir celui des
            // autres bâtiments publics), les autres selon « Chauffage » (28 décembre 2026).
            _heatingRow.Visible = draft.Domain != OrganizationDomain.Energy;
            foreach (var (heating, button) in _heatings)
                button.SetPressedNoSignal(heating == draft.Heating);
            _choosesFuels.GetParent<Control>().Visible = draft.Domain == OrganizationDomain.Energy;
            _serveFirst.Select(_serveFirst.GetItemIndex((int)draft.ServeFirst));
            _canBuild.SetPressedNoSignal(draft.CanBuild);
            _choosesFuels.SetPressedNoSignal(draft.ChoosesFuels);
            ShowBudget();
        }

        /// <summary>Prend le chiffre encore en cours de saisie dans la case du budget (sans Entrée), avant une action.</summary>
        public void Commit() => Budget.Apply();

        /// <summary>Suit la proposition du moteur, sans toucher au chiffre que le joueur est en train d'écrire.</summary>
        public void Refresh()
        {
            _suggested.Text = $"proposé : {OrganizationText.Money(_draft.Suggested)}";
            UseSuggested.Disabled = System.Math.Abs(_draft.Budget - _draft.Suggested) < 0.5;
            if (!Budget.GetLineEdit().HasFocus() && System.Math.Abs(Budget.Value - _draft.Budget) > 0.5)
                ShowBudget();
        }

        private void ShowBudget()
        {
            _filling = true;
            Budget.Value = _draft.Budget;
            _filling = false;
        }

        private static CheckBox Check(VBoxContainer column, string text, string hint, System.Action<bool> set)
        {
            var box = new CheckBox { Text = text, TooltipText = hint, FocusMode = FocusModeEnum.None };
            box.Toggled += value => set(value);
            Row(column, "").AddChild(box);
            return box;
        }
    }
}
