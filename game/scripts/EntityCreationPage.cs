using System.Collections.Generic;
using System.Linq;
using System.Text;
using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Map;
using Godot;
using Orientation = Demos.Domain.Politics.Orientation;

namespace Demos.Game;

/// <summary>
/// Politique → Création d'entité politique : en haut, quoi créer (une commune ou une préfecture), puis son formulaire.
/// Commune : nom, charte, communes associées (argent, matériaux, habitants) et coût ; le bouton ferme le menu et passe la carte en mode
/// pose (ni l'eau, ni une falaise, ni un glacier, ni trop près d'une autre commune). Préfecture : nom, ce qui la contient,
/// les entités regroupées, le chef-lieu et le pôle payé. Rattacher une entité se fait dans Gestion des entités
/// politiques. Les décisions passent par le bureau du joueur.
/// </summary>
public partial class EntityCreationPage : VBoxContainer, IMenuPage
{
    private readonly GameView _view = null!;
    private readonly PlayerDesk _desk = null!;
    private readonly System.Action<string, IReadOnlyList<FoundingPartner>, Orientation> _chooseCommuneSite = null!;
    private string _shape = "";

    private CheckBox _communeChoice = null!;
    private CheckBox _prefectureChoice = null!;
    private VBoxContainer _communeForm = null!;
    private VBoxContainer _prefectureForm = null!;

    // Commune
    private LineEdit _communeName = null!;
    private GridContainer _partners = null!;
    private readonly List<PartnerRow> _partnerRows = [];
    private bool _filling;
    private OptionButton _communePole = null!;
    private RichTextLabel _communeCost = null!;
    private Button _chooseSite = null!;
    private string _communeCostText = "";

    // Préfecture
    private LineEdit _name = null!;
    private OptionButton _parent = null!;
    private readonly List<string> _parentIds = [];
    private VBoxContainer _members = null!;
    private readonly Dictionary<string, CheckBox> _memberBoxes = [];
    private OptionButton _seat = null!;
    private readonly List<string> _seatIds = [];
    private OptionButton _foundPole = null!;
    private Label _foundCost = null!;
    private Label _foundMessage = null!;

    /// <param name="chooseCommuneSite">Ferme le menu et passe la carte en mode pose (nom, communes associées, charte).</param>
    public EntityCreationPage(GameView view, PlayerDesk desk, System.Action<string, IReadOnlyList<FoundingPartner>, Orientation> chooseCommuneSite)
    {
        _view = view;
        _desk = desk;
        _chooseCommuneSite = chooseCommuneSite;

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        AddChild(scroll);
        var margin = UiTheme.Margin(8);
        scroll.AddChild(margin);
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 8);
        margin.AddChild(column);

        // Quoi créer : deux cases qui s'excluent.
        var kind = Row(column, "Que créer ?");
        var group = new ButtonGroup();
        _communeChoice = new CheckBox { Text = "Commune", ButtonGroup = group, ButtonPressed = true, FocusMode = FocusModeEnum.None, Icon = IconRegistry.GetBuildingIcon("camp-de-base", "Administration", 16) };
        _prefectureChoice = new CheckBox { Text = "Préfecture", ButtonGroup = group, FocusMode = FocusModeEnum.None, Icon = IconRegistry.GetBuildingIcon("prefecture", null, 16) };
        _communeChoice.Toggled += _ => ShowForm();
        _prefectureChoice.Toggled += _ => ShowForm();
        kind.AddChild(_communeChoice);
        kind.AddChild(_prefectureChoice);
        column.AddChild(new HSeparator());

        _communeForm = new VBoxContainer();
        _communeForm.AddThemeConstantOverride("separation", 8);
        column.AddChild(_communeForm);
        BuildCommune(_communeForm);

        _prefectureForm = new VBoxContainer();
        _prefectureForm.AddThemeConstantOverride("separation", 8);
        column.AddChild(_prefectureForm);
        BuildFounding(_prefectureForm);

        ShowForm();
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public EntityCreationPage() { }

    /// <summary>Montre le formulaire de la commune (touche C).</summary>
    public void ShowCommune()
    {
        _communeChoice.ButtonPressed = true;
        ShowForm();
    }

    private void ShowForm()
    {
        _communeForm.Visible = _communeChoice.ButtonPressed;
        _prefectureForm.Visible = !_communeChoice.ButtonPressed;
    }

    public void Refresh()
    {
        var entities = Entities();
        var shape = string.Join(";", entities.Select(e => $"{e.Node.Id}:{e.Node.Name}:{e.Depth}"));
        if (shape != _shape)
        {
            _shape = shape;
            FillChoices(entities);
            FillPartners();
        }

        RefreshCommune();

        var cost = _view.PrefectureCost();
        _foundCost.Text =
            $"Coût : {cost.MaterialQuantity:N0} {cost.MaterialProductId}, payés par le chef-lieu, et {cost.ConstructionDays} jours de chantier ; "
            + $"{cost.FoundingLegitimacy:0.#} de légitimité dans le pôle choisi, plus si les entités regroupées dépassent {Balance.Current.LegitimacyCostReferencePopulation:N0} habitants (au prorata). Au moins {cost.MinimumMembers} entités. "
            + $"Emplois : {cost.BaseJobs} + {cost.JobsPerEntity} par entité regroupée, à {cost.WageBillPerJob:0.##} par emploi et par jour, "
            + "payés par le trésor.";
        FillPoles(_foundPole, cost.FoundingLegitimacy);
    }

    // ---- Commune ---------------------------------------------------------------------------------------------------

    private void BuildCommune(VBoxContainer column)
    {
        column.AddChild(UiTheme.Section("Fonder une commune (camp de base)"));
        _communeName = new LineEdit { Text = _desk.NextCommuneName(), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        Row(column, "Nom").AddChild(_communeName);
        _communePole = Choice(column, "Charte");
        _communePole.ItemSelected += _ => RefreshCommune();
        // Toujours visible (demandé le 28 décembre 2026) : on choisissait un pôle et on lisait un refus sur un autre, sans explication.
        Note(column).Text = "La charte attire les classes de ce pôle et repousse celles du pôle opposé. Elle ne change pas le coût : fonder une commune "
            + "dégrade la terre, la légitimité se paie donc toujours en productivisme (PO).";

        column.AddChild(UiTheme.Section("Communes associées"));
        var note = Note(column);
        note.Text = "L'État paie tout par défaut. Une commune cochée peut réduire sa part, donner des matériaux de sa réserve de chantier et envoyer "
            + "des sans-emploi volontaires, du pôle de la charte, qui arrivent quand le camp de base est fini.";
        _partners = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _partners.AddThemeConstantOverride("h_separation", 12);
        column.AddChild(_partners);

        _communeCost = new HintText
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            SelectionEnabled = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _communeCost.AddThemeColorOverride("default_color", UiTheme.Text);
        column.AddChild(_communeCost);

        _chooseSite = new Button { Text = "Choisir l'emplacement sur la carte", Icon = IconRegistry.GetMenuIcon("Carte", 16), FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        _chooseSite.Pressed += () =>
        {
            if (_communePole.Selected >= 0)
                _chooseCommuneSite(_communeName.Text, Partners(), Orientation.All.ElementAt(_communePole.Selected));
        };
        column.AddChild(_chooseSite);
    }

    /// <summary>Une commune qui peut s'associer : sa case, puis l'argent, les matériaux et les habitants qu'elle apporte.</summary>
    private sealed record PartnerRow(string CommuneId, CheckBox Joins, SpinBox Money, SpinBox Materials, SpinBox Settlers);

    /// <summary>Les communes cochées et leurs apports.</summary>
    private List<FoundingPartner> Partners() => _partnerRows.Where(r => r.Joins.ButtonPressed)
        .Select(r => new FoundingPartner(r.CommuneId, r.Money.Value, r.Materials.Value, (int)r.Settlers.Value)).ToList();

    /// <summary>Une ligne par commune ; les apports déjà choisis restent.</summary>
    private void FillPartners()
    {
        var before = Partners().ToDictionary(p => p.CommuneId);
        foreach (var child in _partners.GetChildren())
        {
            _partners.RemoveChild(child);
            child.QueueFree();
        }
        _partnerRows.Clear();

        foreach (var title in new[] { "Commune", "Argent", "Matériaux", "Habitants" })
            _partners.AddChild(UiTheme.Caption(title));
        foreach (var commune in _view.Communes())
        {
            var kept = before.GetValueOrDefault(commune.Id);
            var joins = new CheckBox
            {
                Text = commune.Name, ButtonPressed = kept is not null, FocusMode = FocusModeEnum.None, ClipText = true,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            joins.Toggled += _ => RefreshCommune();
            _partners.AddChild(joins);
            _partnerRows.Add(new PartnerRow(commune.Id, joins,
                Contribution(100, "Pris dans la caisse de la commune et déduit de la dotation que verse l'État"),
                Contribution(50, "Pris dans la réserve de chantier de la commune"),
                Contribution(10, "Des sans-emploi du pôle de la charte, selon les emplois du camp de base ; ils arrivent à la fin du chantier")));
            if (kept is not null)
            {
                // Les plafonds du jour viennent ensuite (RefreshCommune).
                var row = _partnerRows[^1];
                _filling = true;
                (row.Money.MaxValue, row.Materials.MaxValue, row.Settlers.MaxValue) = (kept.Money, kept.Materials, kept.Settlers);
                (row.Money.Value, row.Materials.Value, row.Settlers.Value) = (kept.Money, kept.Materials, kept.Settlers);
                _filling = false;
            }
        }
        // Un nom proposé pour la prochaine commune, tant que le joueur ne l'a pas changé.
        if (_communeName.Text.StartsWith("Commune ") || _communeName.Text.Length == 0)
            _communeName.Text = _desk.NextCommuneName();
    }

    private SpinBox Contribution(double arrowStep, string hint)
    {
        var spin = new SpinBox
        {
            MinValue = 0, MaxValue = 0, Step = 1, CustomArrowStep = arrowStep, Alignment = HorizontalAlignment.Right,
            CustomMinimumSize = new Vector2(160, 0), TooltipText = hint, Editable = false,
        };
        spin.ValueChanged += _ =>
        {
            if (!_filling)
                RefreshCommune();
        };
        _partners.AddChild(spin);
        return spin;
    }

    /// <summary>Les plafonds du jour de chaque commune, écrits à côté de l'apport ; une commune non cochée n'apporte rien.</summary>
    private void RefreshPartners(Orientation charter)
    {
        _filling = true;
        foreach (var row in _partnerRows)
        {
            var limits = _desk.FoundingLimitsOf(row.CommuneId, charter);
            foreach (var (spin, limit) in new[] { (row.Money, limits.Money), (row.Materials, limits.Materials), (row.Settlers, (double)limits.Settlers) })
            {
                spin.MaxValue = System.Math.Floor(limit);
                spin.Editable = row.Joins.ButtonPressed && spin.MaxValue > 0;
                spin.Suffix = $"/ {spin.MaxValue:N0}";
            }
        }
        _filling = false;
    }

    private void RefreshCommune()
    {
        var settings = Balance.Current;
        // La charte se choisit librement : tous les pôles sont permis.
        FillPoles(_communePole, 0, payer: false);

        if (_communePole.Selected >= 0)
            RefreshPartners(Orientation.All.ElementAt(_communePole.Selected));

        var text = new StringBuilder();
        var blocked = false;
        if (_desk.FoundingOfferWith(Partners()) is { } offer)
        {
            var plan = offer.Plan;
            var po = Simulation.FoundingPole;
            text.Append(SheetText.Section("Coût"));
            text.AppendLine($"{offer.MaterialQuantity:N0} {SheetText.Escape(offer.MaterialName)} · "
                + SheetText.Hint($"{offer.LegitimacyCost:0.#} de légitimité {po.Code}",
                    "Fonder une commune dégrade la terre : la légitimité se paie toujours en productivisme, quelle que soit la charte. "
                    + "La brique « Défrichement » change ce coût (moitié moins cher au plus, ou moitié plus cher).")
                + $" ({offer.LegitimacyAvailable:0.#} disponible) · "
                + SheetText.Hint($"dotation de {offer.Grant:N0}", "Versée à la caisse de la nouvelle commune : de quoi payer les salaires de son camp de base."));
            text.AppendLine($"L'État paie {plan.StateGrant:N0} de dotation (poste Investissements : {offer.InvestmentLeft:N0} disponible) "
                + $"et {plan.Money:N0} de matériaux (poste Chantiers : {offer.WorksLeft:N0} disponible).");
            text.AppendLine(SheetText.Muted($"Matériaux : {plan.FromReserves:N0} donnés par les communes associées, {plan.FromState:N0} du stock de l'État, "
                + $"{plan.Bought:N0} achetés dans les communes qui échangent ou sont associées. "
                + $"Le camp de base accueille {offer.MaxSettlers:N0} habitants au plus."));
            if (offer.Problem is { } problem)
            {
                blocked = true;
                text.AppendLine($"[color=#{UiTheme.Danger.ToHtml(false)}]Fondation impossible : {SheetText.Escape(problem)}.[/color]");
            }
        }
        text.Append(SheetText.Section("Emplacement"));
        text.AppendLine(SheetText.Muted($"N'importe où sur la carte, sauf sur l'eau, une falaise ou un glacier, et à {MapScale.Format(settings.CommuneMinDistance)} "
            + "au moins de toute autre commune. Le bouton ferme le menu ; un clic sur la carte fonde la commune, Échap annule."));
        var noPole = _communePole.Selected < 0 || blocked;

        // Le texte n'est remis que s'il change : sinon sa bulle d'aide clignoterait.
        var bbcode = text.ToString();
        if (bbcode != _communeCostText)
        {
            _communeCostText = bbcode;
            _communeCost.Text = bbcode;
        }
        _chooseSite.Disabled = noPole;
    }

    // ---- Préfecture ------------------------------------------------------------------------------------------------

    private void BuildFounding(VBoxContainer column)
    {
        column.AddChild(UiTheme.Section("Fonder une préfecture"));
        var nameRow = Row(column, "Nom");
        _name = new LineEdit { Text = "Nouvelle préfecture", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        nameRow.AddChild(_name);
        _parent = Choice(column, "Dans");
        _parent.TooltipText = "Ce qui contient la préfecture : l'État ou une autre préfecture";
        _parent.ItemSelected += _ => FillMembers(Entities());

        column.AddChild(UiTheme.Section("Entités regroupées"));
        _members = new VBoxContainer();
        column.AddChild(_members);

        _seat = Choice(column, "Chef-lieu");
        _seat.TooltipText = "Une commune regroupée : elle accueille le bâtiment et paie son chantier";
        _foundPole = Choice(column, "Pôle payé");
        _foundCost = Note(column);
        var found = new Button { Text = "Fonder la préfecture", Icon = IconRegistry.GetBuildingIcon("prefecture", null, 16), FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        found.Pressed += Found;
        column.AddChild(found);
        _foundMessage = Message(column);
    }

    private void Found()
    {
        var members = _memberBoxes.Where(m => m.Value.ButtonPressed).Select(m => m.Key).ToList();
        if (Pick(_parent, _parentIds) is not { } parentId || Pick(_seat, _seatIds) is not { } seatId)
        {
            Show(_foundMessage, "Choisissez ce qui contient la préfecture et son chef-lieu.");
            return;
        }
        Show(_foundMessage, _desk.FoundPrefecture(_name.Text, parentId, members, seatId, Orientation.All.ElementAt(_foundPole.Selected)));
        _shape = "";
    }

    /// <summary>
    /// Les entités qu'on peut regrouper : les communes et préfectures qui ne contiennent pas l'entité choisie comme
    /// parent (une entité ne regroupe pas ce qui la contient). Les cases déjà cochées le restent.
    /// </summary>
    private void FillMembers(List<(StructureNode Node, int Depth)> entities)
    {
        var parentId = Pick(_parent, _parentIds);
        var parentPath = PathTo(parentId);
        var checkedIds = _memberBoxes.Where(m => m.Value.ButtonPressed).Select(m => m.Key).ToHashSet();
        foreach (var child in _members.GetChildren())
        {
            _members.RemoveChild(child);
            child.QueueFree();
        }
        _memberBoxes.Clear();

        foreach (var (node, depth) in entities.Where(e => e.Node.Kind != StructureNodeKind.State && !parentPath.Contains(e.Node.Id)))
        {
            var box = new CheckBox
            {
                Text = new string(' ', 4 * System.Math.Max(0, depth - 1)) + node.Name + (node.Kind == StructureNodeKind.Prefecture ? " (préfecture)" : ""),
                ButtonPressed = checkedIds.Contains(node.Id),
                FocusMode = FocusModeEnum.None,
            };
            box.Toggled += _ => FillSeats();
            _memberBoxes[node.Id] = box;
            _members.AddChild(box);
        }
        FillSeats();
    }

    /// <summary>Le chef-lieu : une commune contenue dans les entités cochées (une commune, ou une commune d'une préfecture).</summary>
    private void FillSeats()
    {
        var selected = Pick(_seat, _seatIds);
        var communes = _memberBoxes.Where(m => m.Value.ButtonPressed)
            .SelectMany(m => CommunesWithin(Find(m.Key)))
            .DistinctBy(c => c.Id)
            .ToList();
        _seatIds.Clear();
        _seat.Clear();
        var icon = IconRegistry.GetBuildingIcon("mairie", null, 16);
        foreach (var commune in communes)
        {
            _seatIds.Add(commune.Id);
            if (icon is not null)
                _seat.AddIconItem(icon, commune.Name);
            else
                _seat.AddItem(commune.Name);
        }
        if (communes.Count == 0)
            _seat.AddItem("Cochez d'abord des entités");
        _seat.Select(System.Math.Max(0, selected is null ? 0 : _seatIds.IndexOf(selected)));
        _seat.Disabled = communes.Count == 0;
    }

    // ---- Remplissage -----------------------------------------------------------------------------------------------

    private void FillChoices(List<(StructureNode Node, int Depth)> entities)
    {
        var parent = Pick(_parent, _parentIds);
        var parents = entities.Where(e => e.Node.Kind is StructureNodeKind.State or StructureNodeKind.Prefecture).ToList();
        Fill(_parent, _parentIds, parents.Select(p => (p.Node.Id, new string(' ', 4 * p.Depth) + p.Node.Name,
            p.Node.Kind == StructureNodeKind.Prefecture ? IconRegistry.GetBuildingIcon("prefecture", null, 16) : IconRegistry.GetMenuIcon("Structure", 16))), parent);
        FillMembers(entities);
    }

    /// <summary>
    /// Les six pôles. Pour le pôle qui paie, avec la légitimité disponible ; ceux qui n'ont pas assez pour le coût sont grisés.
    /// La charte n'est pas un paiement : sans légitimité (22 décembre 2026, pas de doublons : Création d'entité ne garde que le
    /// pôle qui paie).
    /// </summary>
    private void FillPoles(OptionButton menu, double cost, bool payer = true)
    {
        var poles = Orientation.All.ToList();
        if (menu.ItemCount != poles.Count)
        {
            menu.Clear();
            foreach (var pole in poles)
            {
                var icon = IconRegistry.GetPoleIcon(pole, 16) ?? UiTheme.Square(UiTheme.PoleColor(pole), 12, 12);
                menu.AddIconItem(icon, "");
            }
        }
        for (var i = 0; i < poles.Count; i++)
        {
            var available = _view.LegitimacyOf(poles[i]);
            menu.SetItemText(i, payer
                ? $"{poles[i].Code} — {WorldText.PoleName(poles[i])} ({LegitimacyText.Amount(available)} disponible)"
                : $"{poles[i].Code} — {WorldText.PoleName(poles[i])}");
            menu.SetItemDisabled(i, payer && available < cost);
        }
        if (menu.Selected < 0 || menu.IsItemDisabled(menu.Selected))
            menu.Select(Enumerable.Range(0, poles.Count).FirstOrDefault(i => !menu.IsItemDisabled(i), 0));
    }

    // ---- Hiérarchie ------------------------------------------------------------------------------------------------

    /// <summary>Les entités politiques dans l'ordre de la hiérarchie, avec leur profondeur (l'État à 0).</summary>
    private List<(StructureNode Node, int Depth)> Entities()
    {
        var found = new List<(StructureNode, int)>();
        void Visit(StructureNode node, int depth)
        {
            found.Add((node, depth));
            foreach (var child in node.Children.Where(c => c.Kind is StructureNodeKind.Prefecture or StructureNodeKind.Commune))
                Visit(child, depth + 1);
        }
        foreach (var root in _view.StructureTree())
            Visit(root, 0);
        return found;
    }

    private StructureNode? Find(string id) => Entities().FirstOrDefault(e => e.Node.Id == id).Node;

    /// <summary>Les identifiants de l'entité et de tout ce qui la contient, jusqu'à l'État.</summary>
    private HashSet<string> PathTo(string? id)
    {
        var path = new HashSet<string>();
        bool Visit(StructureNode node)
        {
            if (node.Id == id || node.Children.Any(Visit))
            {
                path.Add(node.Id);
                return true;
            }
            return false;
        }
        foreach (var root in _view.StructureTree())
            Visit(root);
        return path;
    }

    private static IEnumerable<StructureNode> CommunesWithin(StructureNode? node) =>
        node is null ? []
        : node.Kind == StructureNodeKind.Commune ? [node]
        : node.Children.Where(c => c.Kind is StructureNodeKind.Commune or StructureNodeKind.Prefecture).SelectMany(CommunesWithin);

    // ---- Petits éléments -------------------------------------------------------------------------------------------

    private static HBoxContainer Row(VBoxContainer column, string label)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(90, 0) });
        column.AddChild(row);
        return row;
    }

    private static OptionButton Choice(VBoxContainer column, string label)
    {
        var menu = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            FocusMode = FocusModeEnum.None,
            FitToLongestItem = false,
            ClipText = true,
        };
        Row(column, label).AddChild(menu);
        return menu;
    }

    private static Label Note(VBoxContainer column)
    {
        var note = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        note.AddThemeColorOverride("font_color", UiTheme.Muted);
        column.AddChild(note);
        return note;
    }

    private static Label Message(VBoxContainer column)
    {
        var message = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        message.AddThemeColorOverride("font_color", UiTheme.Accent);
        column.AddChild(message);
        return message;
    }

    private static void Show(Label message, string text)
    {
        message.Text = text;
        message.Visible = true;
    }

    private static void Fill(OptionButton menu, List<string> ids, IEnumerable<(string Id, string Name, Texture2D? Icon)> items, string? selected)
    {
        ids.Clear();
        menu.Clear();
        foreach (var (id, name, icon) in items)
        {
            ids.Add(id);
            if (icon is not null)
                menu.AddIconItem(icon, name);
            else
                menu.AddItem(name);
        }
        if (ids.Count > 0)
            menu.Select(System.Math.Max(0, selected is null ? 0 : ids.IndexOf(selected)));
    }

    private static string? Pick(OptionButton menu, List<string> ids) =>
        menu.Selected >= 0 && menu.Selected < ids.Count ? ids[menu.Selected] : null;
}
