using System.Collections.Generic;
using System.Linq;
using System.Text;
using Demos.Application;
using Demos.Game.Map;
using Godot;

namespace Demos.Game;

/// <summary>
/// Économie → Construire, dans la commune du menu (la pastille de l'en-tête). À gauche, le catalogue des bâtiments
/// constructibles rangé par catégorie (boîtes repliables). À droite, la fiche du type choisi : ce qu'il coûte, ce qui peut le payer dans la
/// commune (réserve de chantier, stock de l'État, achat avec le trésor), ce qu'il apporte ; le bouton pour lancer le
/// chantier, et les chantiers en cours dans la commune. Un bâtiment d'extraction (camp de bûcheron, ferme, carrière, mine)
/// se pose sur la carte : le bouton ferme le menu et passe la carte en mode placement. La construction passe par le
/// bureau du joueur.
/// </summary>
public partial class ConstructionPage : HBoxContainer, IMenuPage
{
    private static readonly Color GroupColor = new("#6b7280");

    private readonly GameView _view = null!;
    private readonly PlayerDesk _desk = null!;
    private readonly TreeSheet _schema = null!;
    private readonly MapCanvas _map = null!;
    private readonly System.Action _closeMenu = null!;
    private readonly System.Action<string> _report = null!;
    private readonly CommuneFocus _focus = null!;
    private string? _shownCommune;
    private Button _build = null!;
    private Label _message = null!;
    private Label _sites = null!;
    private Label _sizeLabel = null!;
    private int _size = 100;
    private OptionButton _owner = null!;
    private bool StateOwned => _owner.Selected == 1;
    private HBoxContainer _grantRow = null!;
    private SpinBox _grant = null!;

    /// <summary>La part du chantier demandée à l'État, si la dotation de projet est proposée (sinon 0).</summary>
    private double GrantShare => _grantRow.Visible ? _grant.Value / 100 : 0;

    // Qui paie la dotation (27 décembre 2026) : l'État (null), ou une préfecture qui contient la commune, avec sa caisse.
    private OptionButton _grantPayer = null!;
    private readonly List<string?> _grantPayerIds = [null];
    private string _grantPayersShown = "\0";
    private string? GrantPayer => _grantRow.Visible && _grantPayer.Selected >= 0 && _grantPayer.Selected < _grantPayerIds.Count
        ? _grantPayerIds[_grantPayer.Selected] : null;
    private string GrantPayerName => GrantPayer is { } id ? _view.NameOf(id) : "l'État";

    private const string GrantPayerHint =
        "Qui paie la dotation : l'État, sur le poste Chantiers, ou une préfecture qui contient la commune et dont le siège est bâti,\n"
        + "avec sa propre caisse.";

    private const string GrantHint =
        "Quand la caisse de la commune ne suffit pas à acheter les matériaux d'un chantier communal, l'État (sur le poste Chantiers)\n"
        + "ou une préfecture (avec sa caisse) peut en payer une part, jusqu'à un plafond. Le bâtiment reste à la commune. Accorder la dotation ne coûte pas de légitimité :\n"
        + "elle se paie au vote du budget, quand on augmente le poste Chantiers ou Préfectures.";

    private const string OwnerHint =
        "La commune (par défaut) paie le chantier avec sa caisse et son stock, puis ses salaires, et touche ses ventes.\n"
        + "L'État le paie avec le poste Chantiers et son stock, puis en achetant au prix du marché au stock de la commune ;\n"
        + "le trésor paie ensuite ses salaires et touche ses ventes.";

    private const string SizeHint =
        "La taille du bâtiment, de 10 % à 100 % de son type : ses emplois, ses places, son stockage et son coût en matériaux "
        + "suivent cette part (au moins 10 emplois ou places et 20 matériaux). La durée du chantier ne change pas.";

    private double BuildingSize => _size / 100.0;

    public ConstructionPage(GameView view, PlayerDesk desk, MapCanvas map, System.Action closeMenu, System.Action<string> report, CommuneFocus focus)
    {
        _view = view;
        _desk = desk;
        _map = map;
        _closeMenu = closeMenu;
        _report = report;
        _focus = focus;
        AddThemeConstantOverride("separation", 12);
        _schema = new TreeSheet { Build = Build, Describe = Describe };

        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        left.AddThemeConstantOverride("separation", 8);
        left.AddChild(_schema.Tree);
        AddChild(left);

        AddChild(new VSeparator());

        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", 8);
        right.AddChild(_schema.Sheet);
        // La taille du bâtiment (décidé le 20 novembre 2026) : de 10 % à 100 % du type, par pas de 10 %.
        var sizeRow = new HBoxContainer();
        sizeRow.AddThemeConstantOverride("separation", 6);
        sizeRow.AddChild(new Label { Text = "Taille", TooltipText = SizeHint, MouseFilter = MouseFilterEnum.Pass });
        var smaller = new Button { Text = "−", FocusMode = FocusModeEnum.None, TooltipText = "10 % de moins" };
        smaller.Pressed += () => _size = System.Math.Max(10, _size - 10);
        sizeRow.AddChild(smaller);
        _sizeLabel = new Label { CustomMinimumSize = new Vector2(48, 0), HorizontalAlignment = HorizontalAlignment.Center };
        sizeRow.AddChild(_sizeLabel);
        var larger = new Button { Text = "+", FocusMode = FocusModeEnum.None, TooltipText = "10 % de plus" };
        larger.Pressed += () => _size = System.Math.Min(100, _size + 10);
        sizeRow.AddChild(larger);
        right.AddChild(sizeRow);
        // Le propriétaire (décidé le 8 décembre 2026) : la commune par défaut, qui paie le chantier avec sa caisse et son stock ;
        // ou l'État, avec le poste Chantiers et son stock, puis en achetant au stock de la commune.
        var ownerRow = new HBoxContainer();
        ownerRow.AddThemeConstantOverride("separation", 6);
        ownerRow.AddChild(new Label { Text = "Propriétaire", TooltipText = OwnerHint, MouseFilter = MouseFilterEnum.Pass });
        _owner = new OptionButton { FocusMode = FocusModeEnum.None, TooltipText = OwnerHint };
        _owner.AddItem("La commune");
        _owner.AddItem("L'État");
        _owner.Selected = 0;
        ownerRow.AddChild(_owner);
        right.AddChild(ownerRow);
        // La dotation de projet (décidé le 8 décembre 2026) : seulement quand la caisse de la commune ne suffit pas.
        _grantRow = new HBoxContainer { Visible = false };
        _grantRow.AddThemeConstantOverride("separation", 6);
        _grantRow.AddChild(new Label { Text = "Dotation de projet", TooltipText = GrantHint, MouseFilter = MouseFilterEnum.Pass });
        _grant = new SpinBox { MinValue = 0, MaxValue = 80, Step = 5, Suffix = "%", TooltipText = GrantHint, CustomMinimumSize = new Vector2(100, 0) };
        _grant.ValueChanged += _ => _schema.Invalidate();
        _grantRow.AddChild(_grant);
        _grantRow.AddChild(new Label { Text = "payée par", TooltipText = GrantPayerHint, MouseFilter = MouseFilterEnum.Pass });
        _grantPayer = new OptionButton
        {
            FocusMode = FocusModeEnum.None, TooltipText = GrantPayerHint, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            FitToLongestItem = false, ClipText = true,
        };
        _grantPayer.ItemSelected += _ => _schema.Invalidate();
        _grantRow.AddChild(_grantPayer);
        right.AddChild(_grantRow);
        _build = new Button { Text = "Lancer le chantier dans cette commune", FocusMode = FocusModeEnum.None };
        _build.Pressed += BuildSelected;
        right.AddChild(_build);
        _message = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _message.AddThemeColorOverride("font_color", UiTheme.Accent);
        right.AddChild(_message);
        right.AddChild(new HSeparator());
        right.AddChild(UiTheme.Section("Chantiers en cours dans la commune"));
        _sites = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        right.AddChild(_sites);
        AddChild(right);
    }

    // Godot recrée les nœuds C# par ce constructeur sans paramètre (rechargement des scripts).
    public ConstructionPage() { }

    public void Refresh()
    {
        FillCommunes();
        var types = _desk.BuildableTypes();
        if (_schema.Selected is null)
        {
            // Au premier affichage, les catégories sont repliées et rien n'est choisi : la fiche invite à choisir.
            _schema.Selected = "aide";
        }

        var sizeText = $"{_size} %";
        if (_sizeLabel.Text != sizeText)
            _sizeLabel.Text = sizeText;
        var needsGrant = SelectedCommune() is { } here && SelectedType() is { } chosen && _view.NeedsProjectGrant(chosen, here, BuildingSize, StateOwned);
        if (_grantRow.Visible != needsGrant)
            _grantRow.Visible = needsGrant;
        FillGrantPayers();
        var maxGrant = System.Math.Round(_view.ProjectGrantMaxShare * 100);
        if (System.Math.Abs(_grant.MaxValue - maxGrant) > 0.01)
            _grant.MaxValue = maxGrant;
        _schema.Refresh($"{SelectedCommune()}|{_size}|{StateOwned}|{GrantShare}|{GrantPayer}|{_view.Today}|{string.Join(";", types.Select(t => t.Id))}");
        _build.Disabled = SelectedCommune() is null || !_schema.Selected!.StartsWith("type:");
        _build.Text = SelectedType() is { } typeId && _view.ExtractionZonesFor(typeId).Count > 0
            ? "Choisir l'emplacement sur la carte"
            : "Lancer le chantier dans cette commune";

        var sites = _view.ConstructionSites().Where(s => s.CommuneId == SelectedCommune()).ToList();
        _sites.Text = sites.Count == 0
            ? "Aucun."
            : string.Join("\n", sites.Select(s => $"{s.Name} : encore {s.DaysLeft} jour(s)"));
    }

    /// <summary>L'État, puis les préfectures qui peuvent aider cette commune, avec leur caisse ; le choix est gardé.</summary>
    private void FillGrantPayers()
    {
        var prefectures = SelectedCommune() is { } communeId ? _view.PrefecturesAiding(communeId) : [];
        var shown = string.Join(";", prefectures.Select(p => $"{p.Id}={p.Name}:{p.Fund:N0}"));
        if (shown == _grantPayersShown)
            return;
        _grantPayersShown = shown;
        var selected = _grantPayer.Selected >= 0 && _grantPayer.Selected < _grantPayerIds.Count ? _grantPayerIds[_grantPayer.Selected] : null;
        _grantPayerIds.Clear();
        _grantPayer.Clear();
        _grantPayerIds.Add(null);
        _grantPayer.AddItem("L'État");
        foreach (var prefecture in prefectures)
        {
            _grantPayerIds.Add(prefecture.Id);
            _grantPayer.AddItem($"{prefecture.Name} (caisse {OrganizationText.Money(prefecture.Fund)})");
        }
        _grantPayer.Select(System.Math.Max(0, _grantPayerIds.IndexOf(selected)));
    }

    /// <summary>Une autre commune choisie dans la pastille de l'en-tête : le message de la précédente s'efface.</summary>
    private void FillCommunes()
    {
        if (SelectedCommune() == _shownCommune)
            return;
        _shownCommune = SelectedCommune();
        _message.Visible = false;
        _schema.Invalidate();
    }

    /// <summary>La commune où bâtir : celle de la pastille de l'en-tête.</summary>
    private string? SelectedCommune() => _focus.Id;

    private string? SelectedType() =>
        _schema.Selected is { } key && key.StartsWith("type:") ? key["type:".Length..] : null;

    /// <summary>
    /// Lance le chantier ; pour un bâtiment d'extraction, ferme le menu et passe la carte en mode placement : le chantier
    /// est lancé au clic sur un emplacement permis, et son résultat s'affiche en notification.
    /// </summary>
    private void BuildSelected()
    {
        if (SelectedCommune() is not { } communeId || SelectedType() is not { } typeId)
            return;

        var zones = _view.ExtractionZonesFor(typeId);
        var size = BuildingSize;
        var stateOwned = StateOwned;
        var grant = GrantShare;
        var payer = GrantPayer;
        if (zones.Count == 0)
        {
            _message.Text = _desk.Build(typeId, communeId, size: size, stateOwned: StateOwned, projectGrantShare: grant, grantPrefectureId: payer);
            _message.Visible = true;
            return;
        }

        var name = _desk.BuildableTypes().FirstOrDefault(t => t.Id == typeId)?.Name ?? typeId;
        var place = string.Join(" ou ", zones.Select(Demos.Domain.Map.ExtractionSites.ZoneName));
        _closeMenu();
        _map.BeginPlacement(new MapCanvas.PlacementRequest(
            $"{name}, sur {place}, à {Demos.Domain.Map.MapScale.Format(_view.ExtractionMaxDistance)} de la commune au plus",
            zones,
            communeId,
            _view.ExtractionMaxDistance,
            // La zone doit aussi avoir la place pour ses emplois, à cette taille.
            position => _view.ExtractionSiteProblem(typeId, communeId, position, size),
            // Avant de poser : extraire au-delà du ressort de la commune peut trahir La Promesse (avertissement, jamais d'interdiction).
            position => PromiseWarning.Check(_map, _view.PromiseBreachesOfConstruction(typeId, null, communeId, position), "Poser",
                "poser ce bâtiment ici", () => _report(_desk.Build(typeId, communeId, position, size, stateOwned, grant, payer)))));
    }

    /// <summary>L'essai « --verifier-organisme » : ce type choisi, sa dotation de projet payée par la première préfecture, et le chantier lancé.</summary>
    public async System.Threading.Tasks.Task CheckPrefectureGrant(string typeId, System.Action<bool, string> expect,
        System.Func<int, System.Threading.Tasks.Task> frames, System.Func<string, System.Threading.Tasks.Task> shot)
    {
        _schema.Selected = $"type:{typeId}";
        await frames(4);
        expect(_grantRow.Visible, "la dotation de projet n'est pas proposée");
        expect(_grantPayerIds.Count == 2, "la préfecture n'est pas proposée comme payeur");
        _grantPayer.Select(_grantPayerIds.Count - 1);
        _grant.Value = _grant.MaxValue;
        _schema.Invalidate();
        await shot("19-dotation-prefecture");
        BuildSelected();
        await shot("20-chantier-aide");
        GD.Print($"Dotation : « {_message.Text} »");
    }

    // ---- Le catalogue ----------------------------------------------------------------------------------------------

    private void Build(TreeItem root)
    {
        foreach (var category in _desk.BuildableTypes().GroupBy(t => t.Category))
        {
            var catIcon = IconRegistry.GetCategoryIcon(category.Key, 20);
            var categoryItem = _schema.Item(root, $"categorie:{category.Key}", $"{category.Key} ({category.Count()})", GroupColor, icon: catIcon);
            foreach (var type in category.OrderBy(t => t.Level).ThenBy(t => t.Name))
            {
                var buildingIcon = IconRegistry.GetBuildingIcon(type.Id, category.Key, 20);
                _schema.Item(categoryItem, $"type:{type.Id}", $"{type.Name}   (niveau {type.Level})", muted: !type.IsFunctional, icon: buildingIcon);
            }
        }
    }

    private string Describe(string key)
    {
        if (key.StartsWith("type:") && _desk.BuildableTypes().FirstOrDefault(t => t.Id == key[5..]) is { } type)
            return DescribeType(type);
        if (key.StartsWith("categorie:"))
            return SheetText.Heading(key["categorie:".Length..])
                + SheetText.Muted("Choisissez un bâtiment de cette catégorie pour voir ce qu'il coûte et ce qu'il apporte.");
        return "Choisissez un bâtiment dans le catalogue : il sera bâti dans la commune de la pastille, en haut à droite du panneau (◀ ▶ pour en changer). Le chantier est payé tout de suite : d'abord la "
            + "réserve de chantier de la commune, puis le stock de l'État, puis des achats avec le trésor ; s'il en manque, la commune "
            + "la plus proche avec laquelle elle échange envoie le reste, et le chantier commence à leur arrivée. Réglez la taille "
            + "du bâtiment (de 10 % à 100 %) sous la fiche. Le bâtiment arrive à la fin du chantier.\n\n"
            + SheetText.Muted("En gris : les bâtiments qui n'ont pas encore d'effet dans le jeu (ni emplois, ni places, ni stockage).");
    }

    private string DescribeType(BuildableType type)
    {
        var text = new StringBuilder(SheetText.Heading(type.Name));
        text.AppendLine($"{SheetText.Escape(type.Category)} · niveau {type.Level} · liste {type.Tier}");
        if (!string.IsNullOrWhiteSpace(type.Description))
            text.AppendLine(SheetText.Muted(type.Description));
        if (!type.IsFunctional)
            text.AppendLine($"[color=#{UiTheme.Danger.ToHtml(false)}]Ce bâtiment n'a pas encore d'effet dans le jeu.[/color]");

        var zones = _view.ExtractionZonesFor(type.Id);
        var sized = _view.SizedOf(type.Id, BuildingSize);
        if (zones.Count > 0)
        {
            text.Append(SheetText.Section("Emplacement"));
            text.AppendLine($"Sur la carte, sur {string.Join(" ou ", zones.Select(Demos.Domain.Map.ExtractionSites.ZoneName))}, "
                + $"à {Demos.Domain.Map.MapScale.Format(_view.ExtractionMaxDistance)} de la commune au plus. Le bouton ouvre la carte pour le choisir.");
            text.AppendLine(SheetText.Muted($"La zone doit avoir la place pour ses {sized.Jobs:N0} emplois : elle en supporte {_view.ZoneDensityText(type.Id)} "
                + $"dans la partie à moins de {_view.ZoneRadius:N0} km, partagés avec les bâtiments déjà posés."));
        }

        text.Append(SheetText.Section("Coût"));
        text.AppendLine($"{SheetText.Escape(sized.MaterialsText)} à {_size} % de la taille, {type.Days} jours de chantier");

        if (SelectedCommune() is { } communeId && _view.PlanConstruction(type.Id, communeId, BuildingSize, StateOwned, GrantShare, GrantPayer) is { } plan)
        {
            // D'où viennent les matériaux : ici, puis la commune la plus proche qui en a (décidé le 20 novembre 2026).
            text.Append(SheetText.Section("D'où viennent les matériaux"));
            text.AppendLine(SheetText.Escape(_view.DescribePlan(plan)) + ".");
            if (plan.TravelDays > 0)
                text.AppendLine(SheetText.Muted($"Le chantier commence à leur arrivée : {type.Days + plan.TravelDays} jours en tout."));
            var verdict = plan.Feasible ? "Le chantier peut être lancé."
                : plan.Missing > 0.5 ? "Pas assez de matériaux, ici comme dans les communes avec lesquelles elle échange."
                : StateOwned ? "Pas assez d'argent au trésor et au poste Chantiers pour acheter les matériaux."
                : GrantShare > 0 && GrantPayer is not null ? "Même avec la dotation de projet, la caisse de la commune ou celle de la préfecture ne suffit pas."
                : GrantShare > 0 ? "Même avec la dotation de projet, la caisse de la commune ou le poste Chantiers ne suffit pas."
                : "Pas assez d'argent dans la caisse de la commune pour acheter les matériaux : demandez une dotation de projet sous la fiche.";
            text.AppendLine($"[color=#{(plan.Feasible ? UiTheme.Accent : UiTheme.Danger).ToHtml(false)}]{verdict}[/color]");
            if (GrantShare > 0)
                text.AppendLine(SheetText.Muted($"Dotation de projet : {GrantPayerName} paie {plan.Money * GrantShare:N0} ({GrantShare:P0} des achats), "
                    + $"la commune {plan.Money * (1 - GrantShare):N0}."));
        }

        text.Append(SheetText.Section("Ce qu'il apporte"));
        var gains = new List<string>();
        if (sized.Jobs > 0)
            gains.Add($"{sized.Jobs:N0} emplois");
        if (sized.HousingPlaces > 0)
            gains.Add($"{sized.HousingPlaces:N0} places de logement");
        if (sized.SchoolPlaces > 0)
            gains.Add($"{sized.SchoolPlaces:N0} places d'élèves");
        if (sized.StorageCapacity > 0)
            gains.Add($"stockage de {sized.StorageCapacity:N0}");
        text.AppendLine(gains.Count == 0 ? SheetText.Muted("Rien pour l'instant.") : string.Join(" · ", gains));
        if (type.Recipes.Count > 0)
            text.AppendLine($"Recettes : {SheetText.Escape(string.Join(" ; ", type.Recipes))}");
        return text.ToString();
    }
}
