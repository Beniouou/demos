using Demos.Domain.Economy;
using Demos.Domain.Map;
using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Application;

/// <summary>
/// État complet d'une partie. Il n'y a pas de régime : le joueur est l'esprit de la nation,
/// et chaque classe juge les lois qui s'appliquent à elle.
/// </summary>
public sealed partial class World
{
    private readonly Dictionary<string, Structure> _structures;
    private readonly List<SocialClass> _classes;
    private readonly Dictionary<string, SocialClass> _classesById;
    private readonly Dictionary<string, Market> _markets = [];
    private readonly Dictionary<string, double> _priceOverrides = [];

    public World(
        IReadOnlyList<ProductDefinition> products,
        IReadOnlyList<BuildingType> buildingTypes,
        IReadOnlyList<Structure> structures,
        IReadOnlyList<SocialClass> classes,
        IReadOnlyList<Law> laws,
        LawCatalogue? lawCatalogue = null)
    {
        Products = products;
        BuildingTypes = buildingTypes.ToDictionary(t => t.Id);
        _structures = structures.ToDictionary(s => s.Id);
        _classes = classes.ToList();
        _classesById = _classes.ToDictionary(c => c.Id);
        _laws = laws.ToList();
        LawCatalogue = lawCatalogue ?? LawCatalogue.Empty;
        _needOfProduct = products.ToDictionary(p => p.Id, p => p.Need?.Id);
    }

    public IReadOnlyList<ProductDefinition> Products { get; }

    /// <summary>Catalogue des types de bâtiments, par identifiant.</summary>
    public IReadOnlyDictionary<string, BuildingType> BuildingTypes { get; }

    public IReadOnlyDictionary<string, Structure> Structures => _structures;
    public IReadOnlyList<SocialClass> Classes => _classes;
    public IReadOnlyDictionary<string, SocialClass> ClassesById => _classesById;
    public IReadOnlyList<Law> Laws => _laws;

    private readonly List<Law> _laws;

    public void AddLaw(Law law) => _laws.Add(law);

    public void RemoveLaw(string lawId) => _laws.RemoveAll(l => l.Id == lawId);

    /// <summary>Remplace une loi en vigueur par sa nouvelle version (mêmes identifiant et niveau).</summary>
    public void ReplaceLaw(Law law)
    {
        var index = _laws.FindIndex(l => l.Id == law.Id);
        if (index >= 0)
            _laws[index] = law;
    }

    /// <summary>Le catalogue des lois : domaines, briques et modèles.</summary>
    public LawCatalogue LawCatalogue { get; }

    /// <summary>La commission des lois : brouillons et changements votés en attente du 1er du mois.</summary>
    public LawCommission LawCommission { get; } = new();

    /// <summary>Les lois en vigueur, lues avec le catalogue : valeur d'une brique à un endroit, valeur héritée, membres touchés.</summary>
    public LawBook LawBook => LawBookWith(_laws);

    /// <summary>Le même livre avec d'autres lois : pour estimer ce que changerait un brouillon.</summary>
    public LawBook LawBookWith(IReadOnlyList<Law> laws) => new(LawCatalogue, laws, _structures,
        building => building.TypeId is { } typeId ? BuildingTypes.GetValueOrDefault(typeId)?.Category : null,
        building => building.Production is { } production ? _needOfProduct.GetValueOrDefault(production.ProductId) : null,
        Extension);

    private readonly Dictionary<string, string?> _needOfProduct;

    private Extension? _extension;
    private readonly Dictionary<string, Point2D> _communePositions = [];

    /// <summary>Coordonnées cartographiques des communes.</summary>
    public IReadOnlyDictionary<string, Point2D> CommunePositions => _communePositions;

    /// <summary>La capitale : le chef-lieu de l'État, ou null s'il n'en a pas.</summary>
    public string? CapitalId => _structures.Values.FirstOrDefault(s => s.IsNational)?.SeatId;

    /// <summary>Enregistre ou met à jour la position géographique d'une commune.</summary>
    public void SetCommunePosition(string communeId, Point2D position)
    {
        _communePositions[communeId] = position;
        UpdateExtension();
    }

    private readonly Dictionary<string, Point2D> _buildingPositions = [];

    /// <summary>
    /// Coordonnées cartographiques des bâtiments posés sur la carte (les bâtiments d'extraction), y compris ceux en
    /// chantier.
    /// </summary>
    public IReadOnlyDictionary<string, Point2D> BuildingPositions => _buildingPositions;

    public void SetBuildingPosition(string buildingId, Point2D position) => _buildingPositions[buildingId] = position;

    /// <summary>
    /// Les zones de la carte où se posent les bâtiments d'extraction (forêts, terres fertiles, gisements) ; vide sans
    /// carte, et alors leur emplacement n'est pas contrôlé.
    /// </summary>
    public IReadOnlyList<PolygonArea> MapZones { get; private set; } = [];

    public void SetMapZones(IReadOnlyList<PolygonArea> zones) => MapZones = zones;

    /// <summary>
    /// Ce qui empêche de poser un bâtiment de ce type, avec cette recette, à cette position pour cette commune, ou null
    /// si c'est permis (aussi quand le type ne demande pas de zone, ou sans carte).
    /// </summary>
    public string? ExtractionSiteProblem(string? typeId, string? productId, string communeId, Point2D position,
        string? exceptBuildingId = null)
    {
        var kinds = ExtractionSites.ZonesFor(typeId, productId);
        if (kinds.Count == 0 || MapZones.Count == 0)
            return null;
        if (!_communePositions.TryGetValue(communeId, out var commune))
            return "la commune n'a pas de position sur la carte";
        if (ExtractionSites.ProblemWith(kinds, position, commune, Balance.Current.ExtractionMaxDistance, MapZones) is { } problem)
            return problem;
        // Ni sur une commune ni sur un autre bâtiment : son icône serait cachée sur la carte (décidé le 8 décembre 2026).
        if (ExtractionSites.CrowdingProblem(position, MapNeighbours(exceptBuildingId), Balance.Current.ExtractionMinDistance) is { } crowded)
            return crowded;

        // Au-delà du ressort de la commune, il faut une loi d'extension (décidé le 23 novembre 2026).
        var radius = Balance.Current.CommuneJurisdictionRadius;
        return MapScale.KmBetween(commune, position) > radius && !LawBook.AllowsExtension(communeId)
            ? $"au-delà de {MapScale.Format(radius)} de la commune, il faut une loi d'extension"
            : null;
    }

    /// <summary>
    /// Ce qui est déjà marqué sur la carte, avec son nom : les communes, puis les bâtiments posés (en chantier compris),
    /// sauf <paramref name="exceptBuildingId"/> (le bâtiment qu'on déplace).
    /// </summary>
    public IEnumerable<(string Name, Point2D Position)> MapNeighbours(string? exceptBuildingId = null)
    {
        foreach (var (id, position) in _communePositions)
            yield return (_structures.TryGetValue(id, out var c) ? $"la commune {c.Name}" : "une commune", position);
        foreach (var (id, position) in _buildingPositions)
        {
            if (id == exceptBuildingId)
                continue;
            var name = _structures.TryGetValue(id, out var b) ? b.Name
                : _constructionSites.FirstOrDefault(s => s.Building.Id == id)?.Building.Name ?? "un autre bâtiment";
            yield return (name, position);
        }
    }

    /// <summary>
    /// Ce qui empêche de fonder une commune à cette position (l'eau, une falaise, un glacier, une autre commune trop
    /// proche), ou null si c'est permis.
    /// </summary>
    public string? CommuneSiteProblem(Point2D position) =>
        CommuneSites.ProblemWith(position, MapZones, Relief,
            _communePositions.Where(p => _structures.ContainsKey(p.Key)).Select(p => (_structures[p.Key].Name, p.Value)),
            Balance.Current.CommuneMinDistance);

    /// <summary>
    /// Les emplois déjà posés autour de cette position sur sa sorte de zone, et ceux que la zone y supporte (décidé le 20
    /// novembre 2026, voir <see cref="ZoneCapacity"/>) ; null si le type ne se pose pas sur une zone, ou sans carte. Les
    /// bâtiments en chantier comptent.
    /// </summary>
    public (double Used, double Capacity)? ZoneUsage(string? typeId, string? productId, Point2D position, string? exceptBuildingId = null)
    {
        var kinds = ExtractionSites.ZonesFor(typeId, productId);
        if (kinds.Count == 0 || MapZones.Count == 0)
            return null;

        var placed = _structures.Values.Concat(_constructionSites.Select(s => s.Building))
            .Where(b => b.Kind == StructureKind.Building && _buildingPositions.ContainsKey(b.Id) && b.Id != exceptBuildingId)
            .Select(b => (_buildingPositions[b.Id], b.JobCapacity, ExtractionSites.ZonesFor(b.TypeId, b.Production?.ProductId)));
        return (ZoneCapacity.UsedAt(kinds, position, placed), ZoneCapacity.CapacityAt(kinds, position, MapZones));
    }

    /// <summary>
    /// Ce qui empêche de poser autant d'emplois à cette position (la zone est pleine), ou null si c'est permis ; un bâtiment
    /// qu'on déplace (<paramref name="exceptBuildingId"/>) ne compte pas sa propre place actuelle.
    /// </summary>
    public string? ZoneProblem(string? typeId, string? productId, Point2D position, int jobs, string? exceptBuildingId = null)
    {
        if (ZoneUsage(typeId, productId, position, exceptBuildingId) is not { } usage || usage.Used + jobs <= usage.Capacity + 1e-6)
            return null;
        return $"zone pleine : {usage.Used:N0} emplois sur {usage.Capacity:N0} possibles à moins de {Balance.Current.ZoneRadius:N0} km "
            + $"(ce bâtiment en demande {jobs:N0}) ; choisissez une taille plus petite ou un autre emplacement";
    }

    /// <summary>Vrai si ce type de bâtiment, avec cette recette, doit être posé sur une zone de la carte (une carte chargée).</summary>
    public bool NeedsExtractionSite(string? typeId, string? productId) =>
        MapZones.Count > 0 && ExtractionSites.ZonesFor(typeId, productId).Count > 0;

    /// <summary>
    /// Charge et efficacité de chaque entité politique (extension et bureaucratie), recalculées chaque jour ;
    /// calculées à la première lecture avant la première journée.
    /// </summary>
    public Extension Extension => _extension ??= ComputeExtension();

    /// <summary>Recalcule la charge et l'efficacité de chaque entité politique.</summary>
    public void UpdateExtension() => _extension = ComputeExtension();

    private Extension ComputeExtension() =>
        Extension.Compute(_structures, Residents, Balance.Current,
            _communePositions.Count > 0 ? entityId => AdministrativeDistance.LoadOf(entityId, _structures, _communePositions) : null,
            id => _organizations.ContainsKey(id) ? OrganizationStaffingOf(id) : PrefectureStaffingOf(id));

    /// <summary>Le siège bâti d'une préfecture ; null tant qu'il est en chantier.</summary>
    public Structure? PrefectureSeatOf(string prefectureId) =>
        _structures.Values.FirstOrDefault(s => s.ParentId == prefectureId && s.TypeId == Simulation.PrefectureTypeId);

    /// <summary>
    /// Part des postes productifs pourvus au siège d'une préfecture, d'après la dernière journée de travail (décidé le 27
    /// décembre 2026) : 0 en chantier ou sans employés. Les postes fermés comptent comme vides.
    /// </summary>
    public double PrefectureStaffingOf(string prefectureId) =>
        PrefectureSeatOf(prefectureId) is { JobCapacity: > 0 } seat
            ? Math.Clamp(Workers.GetValueOrDefault(seat.Id) / seat.JobCapacity, 0, 1)
            : 0;

    /// <summary>Les habitants des communes d'une préfecture, à toute profondeur.</summary>
    public double PrefectureResidents(string prefectureId) =>
        _structures.TryGetValue(prefectureId, out var prefecture)
            ? Domain.Politics.Communes.Within(prefecture, _structures).Sum(c => Residents(c.Id))
            : 0;

    /// <summary>
    /// Caisse d'une préfecture (décidé le 27 décembre 2026) : la dotation du poste Préfectures y arrive ; elle paie ses routes
    /// et peut aider les chantiers de ses communes. Les salaires de son siège restent payés par le trésor.
    /// </summary>
    public Treasury PrefectureFundOf(string prefectureId)
    {
        if (!_prefectureFunds.TryGetValue(prefectureId, out var fund))
            _prefectureFunds[prefectureId] = fund = new Treasury();
        return fund;
    }

    private readonly Dictionary<string, Treasury> _prefectureFunds = [];

    /// <summary>Solde de la caisse d'une préfecture, sans la créer (0 si elle n'existe pas encore).</summary>
    public double PrefectureFundBalanceOf(string prefectureId) =>
        _prefectureFunds.TryGetValue(prefectureId, out var fund) ? fund.Balance : 0;

    /// <summary>Le dernier mois (année × 12 + mois) dont chaque préfecture a reçu la dotation.</summary>
    public Dictionary<string, int> PrefectureGrantsPaidFor { get; } = [];

    /// <summary>Part de l'impôt d'État collectée dans une commune : efficacité de l'État et préfectures traversées.</summary>
    public double StateCollectionIn(string communeId) =>
        _structures.TryGetValue(communeId, out var commune) && _structures.Values.FirstOrDefault(s => s.IsNational) is { } state
            ? Extension.EfficiencyFor(state.Id, commune)
            : 1;

    /// <summary>Part de l'impôt communal collectée : efficacité de la commune.</summary>
    public double CommuneCollectionIn(string communeId) => Extension.EfficiencyOf(communeId);

    /// <summary>
    /// Efficacité d'un bâtiment public : celle de l'entité qui le gère en direct ; 1 pour un bâtiment autonome
    /// (SCOP, privé), qui se gère lui-même.
    /// </summary>
    public double PublicEfficiencyOf(Structure building) =>
        building.Ownership == Ownership.Public && Extension.ManagerOf(building, _structures) is { } managerId
            ? Extension.EfficiencyOf(managerId)
            : 1;

    /// <summary>Recalcule ce que les lois en vigueur imposent à chaque bâtiment (salaires, production, loyer…).</summary>
    public void ApplyLaws(LawBook laws)
    {
        foreach (var building in _structures.Values.Where(s => s.Kind == StructureKind.Building).ToList())
        {
            var rules = laws.RulesFor(building);
            _structures[building.Id] = building with { Laws = rules == AppliedLaws.None ? null : rules };
        }
    }

    /// <summary>
    /// Charte de fondation d'une commune : le pôle payé pour la fonder. Elle attire les classes de ce pôle et repousse
    /// celles du pôle opposé dans la migration ; ce n'est pas une loi.
    /// </summary>
    public Orientation? CharterOf(string communeId) => _charters.TryGetValue(communeId, out var pole) ? pole : null;

    public void SetCharter(string communeId, Orientation pole) => _charters[communeId] = pole;

    private readonly Dictionary<string, Orientation> _charters = [];

    /// <summary>Salaires dus et versés par chaque bâtiment sur les derniers jours.</summary>
    public WageLedger Wages { get; } = new();

    /// <summary>Ressource « légitimité » du joueur, un stock par pôle.</summary>
    public LegitimacyPool Legitimacy { get; } = new();

    /// <summary>
    /// La Promesse de la partie, ses engagements et sa jauge (mode avec promesse) ; nulle en bac à sable. Après un pacte
    /// déchiré, elle reste (déchirée) jusqu'à ce que le joueur choisisse la suite.
    /// </summary>
    public PromiseState? PromiseState { get; set; }

    /// <summary>Où en est la partie dans ses trois actes (décidé le 30 novembre 2026).</summary>
    public Demos.Domain.Acts.ActsState Acts { get; } = new();

    /// <summary>Le contenu des trois actes (Œuvres, questions, épreuves) ; vide tant qu'il n'est pas chargé.</summary>
    public Demos.Domain.Acts.GreatWorkCatalogue GreatWorks { get; set; } = Demos.Domain.Acts.GreatWorkCatalogue.Empty;

    /// <summary>La Promesse en vigueur (pour l'école qui l'enseigne) : nulle en bac à sable ou une fois le pacte déchiré.</summary>
    public PromiseDefinition? Promise => PromiseState is { Torn: false } state ? state.Promise : null;

    /// <summary>Ressources financières du joueur.</summary>
    public LedgerTreasury Treasury { get; } = new();

    /// <summary>
    /// Le budget de l'État (décidé le 25 novembre 2026) : l'enveloppe de chaque poste. Il part du budget de départ des
    /// réglages, lus à la première demande.
    /// </summary>
    public StateBudget Budget => _budget ??= new StateBudget(BudgetPlan.Initial(Balance.Current));

    private StateBudget? _budget;

    /// <summary>L'enveloppe d'un poste du budget, vue comme une caisse : ce qui reste au poste et au trésor.</summary>
    public BudgetEnvelope EnvelopeOf(BudgetItem item) => new(Treasury.Under(TreasuryLedger.FlowOf(item)), Budget, item);

    /// <summary>L'aide de l'État aux communes pauvres : rallonges de dotation et prêts (décidé le 8 décembre 2026).</summary>
    public CommuneAid CommuneAid { get; } = new();

    /// <summary>
    /// Caisse d'une commune : la dotation versée par l'État à sa fondation. Elle paie d'abord les salaires des
    /// bâtiments publics de la commune ; plus tard, elle pourra devenir un budget communal.
    /// </summary>
    public Treasury CommuneFundOf(string communeId)
    {
        if (!_communeFunds.TryGetValue(communeId, out var fund))
            _communeFunds[communeId] = fund = new Treasury();
        return fund;
    }

    /// <summary>
    /// Les habitants promis à une commune neuve par ses communes associées (décidé le 28 décembre 2026), jusqu'à la fin de
    /// son camp de base.
    /// </summary>
    public Dictionary<string, IReadOnlyList<SettlerPledge>> PledgedSettlers { get; } = [];

    private readonly Dictionary<string, Treasury> _communeFunds = [];

    // ---- Routes -------------------------------------------------------------------------------------------------------

    /// <summary>La carte d'altitude (pour le tracé des routes) ; nulle sans carte, et alors les tracés sont droits.</summary>
    public ReliefGrid? Relief { get; private set; }

    public void SetRelief(ReliefGrid? relief)
    {
        Relief = relief;
        _roadPlanner = null;
    }

    /// <summary>Les sentiers et routes de la partie.</summary>
    public RoadNetwork Roads { get; } = new();

    private readonly List<RoadWork> _roadWorks = [];

    /// <summary>Les chantiers de route en cours : la liaison reste un sentier jusqu'à leur fin.</summary>
    public IReadOnlyList<RoadWork> RoadWorks => _roadWorks;

    public void AddRoadWork(RoadWork work) => _roadWorks.Add(work);

    /// <summary>
    /// Avance chaque chantier de route d'un jour ; ceux qui finissent font de leur sentier une route, payée ensuite par
    /// leur payeur. Renvoie les routes terminées.
    /// </summary>
    public IReadOnlyList<RoadLink> AdvanceRoadWorks()
    {
        var finished = new List<RoadLink>();
        for (var i = 0; i < _roadWorks.Count; i++)
        {
            var work = _roadWorks[i] with { DaysLeft = _roadWorks[i].DaysLeft - 1 };
            _roadWorks[i] = work;
            if (work.DaysLeft > 0 || Roads.Between(work.A, work.B) is not { } link)
                continue;
            var road = link with { Level = RoadLevel.Road, PayerId = work.PayerId };
            Roads.Set(road);
            finished.Add(road);
        }

        _roadWorks.RemoveAll(w => w.DaysLeft <= 0);
        return finished;
    }

    /// <summary>Le trafic entre communes : ce qu'elles s'échangent, compté sur le mois.</summary>
    public RoadTraffic RoadTraffic { get; } = new();

    /// <summary>Le tracé des routes sur la carte d'altitude (sa grille est calculée une fois).</summary>
    public RoadPlanner RoadPlanner => _roadPlanner ??= new RoadPlanner(Relief, Balance.Current);

    private RoadPlanner? _roadPlanner;

    /// <summary>La plus petite structure qui contient deux lieux : celle qui paie la liaison entre eux.</summary>
    public string? RoadPayerOf(string a, string b) => Domain.Map.Roads.PayerOf(a, b, _structures);

    /// <summary>
    /// La caisse d'une structure qui paie une route : la caisse de la commune, celle de la préfecture (décidé le 27 décembre
    /// 2026), ou pour l'État l'enveloppe Routes de son budget. Tant que le siège d'une préfecture n'est pas bâti, elle n'a pas
    /// de dotation : l'État paie pour elle.
    /// </summary>
    public Treasury FundOf(string structureId) =>
        _structures.TryGetValue(structureId, out var structure) && structure.IsCommune ? CommuneFundOf(structureId)
        : PaysFromPrefectureFund(structureId) ? PrefectureFundOf(structureId)
        : EnvelopeOf(BudgetItem.Roads);

    /// <summary>Vrai pour une préfecture dont le siège est bâti : elle paie avec sa propre caisse.</summary>
    public bool PaysFromPrefectureFund(string structureId) =>
        _structures.TryGetValue(structureId, out var structure) && structure.IsPrefecture && PrefectureSeatOf(structureId) is not null;

    /// <summary>
    /// Remet le payeur de chaque liaison (et de chaque chantier de route) à la plus petite structure qui contient ses deux
    /// lieux, après une fondation de préfecture ou un rattachement.
    /// </summary>
    public void RefreshRoadPayers()
    {
        foreach (var link in Roads.Links.ToList())
            if (RoadPayerOf(link.A, link.B) is { } payerId && payerId != link.PayerId)
                Roads.Set(link with { PayerId = payerId });
        for (var i = 0; i < _roadWorks.Count; i++)
            if (RoadPayerOf(_roadWorks[i].A, _roadWorks[i].B) is { } payerId)
                _roadWorks[i] = _roadWorks[i] with { PayerId = payerId };
    }

    /// <summary>Solde de la caisse d'une commune, sans la créer si elle n'existe pas encore (0 dans ce cas).</summary>
    public double CommuneFundBalanceOf(string communeId) => _communeFunds.TryGetValue(communeId, out var fund) ? fund.Balance : 0;

    /// <summary>
    /// Caisse d'une entreprise privée ou coopérative, distincte de la richesse de sa classe propriétaire : ventes,
    /// loyers et frais y arrivent, salaires et bénéfices versés aux propriétaires en sortent.
    /// </summary>
    /// <remarks>Pour un bâtiment public confié à un organisme (et pour l'organisme lui-même), c'est la caisse de l'organisme.</remarks>
    public Treasury CompanyFundOf(Structure building) =>
        building.OrganizationId is { } organizationId && _organizations.TryGetValue(organizationId, out var organization)
            ? organization.Fund : CompanyFundOf(building.Id);

    public Treasury CompanyFundOf(string buildingId)
    {
        if (!_companyFunds.TryGetValue(buildingId, out var fund))
            _companyFunds[buildingId] = fund = new Treasury();
        return fund;
    }

    /// <summary>Ferme la caisse d'une entreprise (quand elle devient publique) et renvoie ce qu'il y restait.</summary>
    public double CloseCompanyFund(string buildingId)
    {
        var balance = _companyFunds.TryGetValue(buildingId, out var fund) ? fund.Balance : 0;
        _companyFunds.Remove(buildingId);
        return balance;
    }

    private readonly Dictionary<string, Treasury> _companyFunds = [];

    /// <summary>
    /// Le stock de l'État dans une commune : ce que ses bâtiments ont produit (et les provisions du départ), rangé dans le
    /// stockage de la commune et en vente au nom de l'État. Les habitants peuvent l'acheter ; l'État peut le reprendre.
    /// </summary>
    public IReadOnlyDictionary<string, double> StateHoldingsOf(string communeId) =>
        _markets.TryGetValue(communeId, out var market) ? market.ContentsOf(Market.StateSellerId(communeId)) : NoProducts;

    public double StateQuantityOf(string communeId, string productId) =>
        _markets.TryGetValue(communeId, out var market) ? market.QuantityOf(productId, Market.StateSellerId(communeId)) : 0;

    /// <summary>
    /// Le stock de la commune (décidé le 8 décembre 2026) : ce que ses bâtiments communaux ont produit, en vente à son nom.
    /// La commune peut le reprendre pour ses chantiers ; l'État l'achète au prix du marché.
    /// </summary>
    public IReadOnlyDictionary<string, double> CommuneHoldingsOf(string communeId) =>
        _markets.TryGetValue(communeId, out var market) ? market.ContentsOf(Market.CommuneSellerId(communeId)) : NoProducts;

    public double CommuneQuantityOf(string communeId, string productId) =>
        _markets.TryGetValue(communeId, out var market) ? market.QuantityOf(productId, Market.CommuneSellerId(communeId)) : 0;

    /// <summary>Tout ce qui est en vente dans une commune, sans créer son marché s'il n'existe pas encore.</summary>
    public IReadOnlyDictionary<string, double> StockOf(string communeId) =>
        _markets.TryGetValue(communeId, out var market) ? market.Contents : NoProducts;

    private static readonly IReadOnlyDictionary<string, double> NoProducts = new Dictionary<string, double>();

    /// <summary>Marché d'une commune : on vend et on achète là où l'on est.</summary>
    public Market MarketOf(string communeId)
    {
        if (_markets.TryGetValue(communeId, out var market))
            return market;

        market = new Market(Products);
        foreach (var (productId, price) in _priceOverrides)
            market.SetPrice(productId, price);
        return _markets[communeId] = market;
    }

    public IReadOnlyDictionary<string, Market> Markets => _markets;

    /// <summary>Fixe le prix d'un produit à la main, dans toutes les communes (en attendant la formation des prix).</summary>
    public void SetPrice(string productId, double price)
    {
        _priceOverrides[productId] = price;
        foreach (var market in _markets.Values)
            market.SetPrice(productId, price);
    }

    public double PriceOf(string productId) =>
        _priceOverrides.TryGetValue(productId, out var price) ? price : Products.FirstOrDefault(p => p.Id == productId)?.BasePrice ?? 0;

    /// <summary>Commune où se trouve une structure (la sienne si c'est une commune).</summary>
    public string? CommuneOf(Structure structure) => Domain.Politics.Communes.CommuneOf(structure, _structures);

    /// <summary>
    /// Le nom affiché d'une structure (décidé le 19 novembre 2026). Un bâtiment n'a pas de nom propre : son type, puis
    /// entre parenthèses le produit de sa recette en cours (« Atelier (Farine) ») ; sans produit, son type seul
    /// (« Logements »). Si plusieurs bâtiments de la même commune portent ce nom, ceux qui suivent le premier (par ordre
    /// de création) prennent un numéro : « Atelier (Farine) 2 ». Une commune, une préfecture ou un organisme garde son nom.
    /// </summary>
    public string DisplayNameOf(Structure structure)
    {
        if (structure.Kind != StructureKind.Building)
            return structure.Name;

        var name = BaseNameOf(structure);
        var commune = CommuneOf(structure);
        var rank = 1;
        foreach (var other in _structures.Values)
        {
            if (other.Id == structure.Id)
                break;
            if (other.Kind == StructureKind.Building && CommuneOf(other) == commune && BaseNameOf(other) == name)
                rank++;
        }
        return rank == 1 ? name : $"{name} {rank}";
    }

    private string BaseNameOf(Structure building)
    {
        var type = building.TypeId is { } typeId ? BuildingTypes.GetValueOrDefault(typeId)?.Name : null;
        var productId = building.Production?.ProductId;
        var product = productId is null ? null : Products.FirstOrDefault(p => p.Id == productId)?.Name ?? productId;
        return product is null ? type ?? building.Name : $"{type ?? building.Name} ({product})";
    }

    /// <summary>Capacité de stockage d'une commune : la somme de ses bâtiments de stockage.</summary>
    public int StorageCapacity(string communeId) => Storage.CapacityOf(communeId, _structures, Products);

    /// <summary>Rangement actuel des produits de la commune dans ses bâtiments de stockage.</summary>
    public StorageAllocation StorageOf(string communeId) =>
        Storage.Allocate(communeId, _structures, Products, StockOf(communeId));

    /// <summary>
    /// Impôt d'État : part de sa richesse que chaque groupe verse chaque jour au trésor. À l'essai : 0,3 %, soit avec
    /// l'impôt communal 0,5 % en tout. Les lois peuvent le plafonner ou l'augmenter.
    /// </summary>
    public double StateTaxRate { get; set; } = Balance.Current.StateTaxRate;

    /// <summary>Impôt communal de départ de chaque commune (0,2 % par jour, à l'essai), versé à sa caisse.</summary>
    public double DefaultCommuneTaxRate { get; set; } = Balance.Current.CommuneTaxRate;

    private readonly Dictionary<string, double> _communeTaxRates = [];

    /// <summary>Impôt communal d'une commune, réglé commune par commune.</summary>
    public double CommuneTaxRateOf(string communeId) => _communeTaxRates.GetValueOrDefault(communeId, DefaultCommuneTaxRate);

    public void SetCommuneTaxRate(string communeId, double rate) => _communeTaxRates[communeId] = rate;

    /// <summary>Nombre de travailleurs de production de chaque structure, recalculé chaque jour.</summary>
    public IReadOnlyDictionary<string, double> Workers { get; set; } = new Dictionary<string, double>();

    /// <summary>Ce que chaque lieu de travail a produit le dernier jour (après le manque d'énergie et de matières).</summary>
    public IReadOnlyDictionary<string, double> Produced { get; set; } = new Dictionary<string, double>();

    /// <summary>
    /// Part de sa production que chaque lieu de travail à recette a pu faire avec ses matières le dernier jour (1 sans
    /// manque). Retenue pour l'interface ; la journée de travail l'a déjà appliquée.
    /// </summary>
    public IReadOnlyDictionary<string, double> SupplyShares { get; set; } = new Dictionary<string, double>();

    // Les lignes d'approvisionnement, dans l'ordre où elles passent (la plus ancienne d'abord, sauf si le joueur change la
    // priorité des lignes d'un client), et la réserve de chaque bâtiment client.
    private readonly List<SupplyLine> _supplyLines = [];
    private readonly Dictionary<string, Inventory> _reserves = [];
    private int _nextSupplyLine = 1;

    public IReadOnlyList<SupplyLine> SupplyLines => _supplyLines;

    /// <summary>Ce que chaque ligne a livré le dernier jour (arrivé chez le client).</summary>
    public IReadOnlyDictionary<string, double> SupplyLineDeliveries { get; set; } = new Dictionary<string, double>();

    public SupplyLine AddSupplyLine(string supplierId, string clientId, double share)
    {
        var line = new SupplyLine($"ligne-{_nextSupplyLine++}", supplierId, clientId, share);
        _supplyLines.Add(line);
        return line;
    }

    public bool RemoveSupplyLine(string lineId) => _supplyLines.RemoveAll(l => l.Id == lineId) > 0;

    /// <summary>
    /// Fait passer une ligne avant (ou après) la ligne précédente (ou suivante) du même client : l'ordre des lignes d'un
    /// client est sa priorité d'achat. Faux si elle est déjà en tête (ou en queue).
    /// </summary>
    public bool MoveSupplyLine(string lineId, bool earlier)
    {
        var index = _supplyLines.FindIndex(l => l.Id == lineId);
        if (index < 0)
            return false;
        var client = _supplyLines[index].ClientId;
        var other = earlier
            ? _supplyLines.FindLastIndex(index - 1 < 0 ? 0 : index - 1, index, l => l.ClientId == client)
            : _supplyLines.FindIndex(index + 1, l => l.ClientId == client);
        if (other < 0 || other == index)
            return false;
        (_supplyLines[index], _supplyLines[other]) = (_supplyLines[other], _supplyLines[index]);
        return true;
    }

    // Les réglages d'achat et de vente des bâtiments publics (absent : aucun réglage), et les couples (commune, produit)
    // dont la réserve ou le refus d'envoi ont été appliqués au marché le dernier jour.
    private readonly Dictionary<string, SupplySettings> _supplySettings = [];

    public IReadOnlySet<(string Seller, string Commune, string Product)> AppliedSales { get; set; } = new HashSet<(string, string, string)>();

    public SupplySettings SupplySettingsOf(string buildingId) => _supplySettings.GetValueOrDefault(buildingId, SupplySettings.None);

    public bool HasSupplySettings => _supplySettings.Count > 0;

    public void SetSupplySettings(string buildingId, SupplySettings settings)
    {
        if (settings.IsNone)
            _supplySettings.Remove(buildingId);
        else
            _supplySettings[buildingId] = settings;
    }

    public bool SetSupplyLineShare(string lineId, double share)
    {
        var index = _supplyLines.FindIndex(l => l.Id == lineId);
        if (index < 0)
            return false;
        _supplyLines[index] = _supplyLines[index] with { Share = share };
        return true;
    }

    /// <summary>La réserve d'un bâtiment (ce que ses lignes lui ont livré), créée au besoin.</summary>
    public Inventory ReserveOf(string buildingId)
    {
        if (!_reserves.TryGetValue(buildingId, out var reserve))
            _reserves[buildingId] = reserve = new Inventory();
        return reserve;
    }

    /// <summary>La réserve d'un bâtiment, sans la créer (vide s'il n'en a pas).</summary>
    public IReadOnlyDictionary<string, double> ReserveContentsOf(string buildingId) =>
        _reserves.TryGetValue(buildingId, out var reserve) ? reserve.Contents : new Dictionary<string, double>();

    // Commune → produit → quantité produite depuis le début de la partie (statistiques).
    private readonly Dictionary<string, Dictionary<string, double>> _producedTotals = [];

    public void CountProduced(string communeId, string productId, double quantity)
    {
        if (!_producedTotals.TryGetValue(communeId, out var totals))
            _producedTotals[communeId] = totals = [];
        totals[productId] = totals.GetValueOrDefault(productId) + quantity;
    }

    /// <summary>Ce qu'une commune a produit de chaque produit depuis le début de la partie (paiement en nature compris).</summary>
    public IReadOnlyDictionary<string, double> ProducedTotalsOf(string communeId) =>
        _producedTotals.TryGetValue(communeId, out var totals) ? totals : new Dictionary<string, double>();

    /// <summary>
    /// Part de ses besoins en énergie que chaque bâtiment a couverte le dernier jour (1 s'il n'en a pas besoin).
    /// </summary>
    /// <summary>
    /// Part du chauffage du jour prise au combustible de secours, pour chaque bâtiment à qui une loi demande de l'éviter.
    /// </summary>
    public Dictionary<string, double> BackupHeatingShares { get; } = [];

    /// <summary>L'eau gratuite payée ce jour par chaque entité dont une loi la donne.</summary>
    public Dictionary<string, double> FreeWaterPaid { get; } = [];

    /// <summary>Le Service commun du dernier jour, par commune (statistiques ; vide sans la loi).</summary>
    public Dictionary<string, CommonServiceDay> CommonServiceDays { get; } = [];

    private readonly Dictionary<string, double> _commonServiceSurplus = [];

    /// <summary>Ce que le public d'une entité produit en plus des besoins de son Service commun (0,1 = +10 %).</summary>
    public double CommonServiceSurplusOf(string payerId) => _commonServiceSurplus.GetValueOrDefault(payerId, Balance.Current.CommonServiceSurplus);

    /// <summary>Le joueur choisit le strict nécessaire (0) ou un surplus, jusqu'au maximum des réglages.</summary>
    public void SetCommonServiceSurplus(string payerId, double surplus) =>
        _commonServiceSurplus[payerId] = Math.Clamp(surplus, 0, Balance.Current.CommonServiceSurplusMax);

    public IReadOnlyDictionary<string, double> EnergyShares { get; set; } = new Dictionary<string, double>();

    public double EnergyShareOf(Structure building) => EnergyShares.GetValueOrDefault(building.Id, 1);

    /// <summary>Réserve de combustible de chaque bâtiment (voir <see cref="Energy.FuelReserveDays"/>).</summary>
    public Inventory FuelStockOf(Structure building)
    {
        if (!_fuelStocks.TryGetValue(building.Id, out var stock))
            _fuelStocks[building.Id] = stock = new Inventory();
        return stock;
    }

    private readonly Dictionary<string, Inventory> _fuelStocks = [];

    /// <summary>Le stock d'outils d'un bâtiment (décidé le 20 novembre 2026, voir <see cref="Tools"/>), créé au besoin.</summary>
    public Inventory ToolStockOf(Structure building)
    {
        if (!_toolStocks.TryGetValue(building.Id, out var stock))
            _toolStocks[building.Id] = stock = new Inventory();
        return stock;
    }

    private readonly Dictionary<string, Inventory> _toolStocks = [];

    /// <summary>Les outils qu'un bâtiment possède, sans créer son stock.</summary>
    public double ToolsOf(Structure building) =>
        _toolStocks.TryGetValue(building.Id, out var stock) ? stock.QuantityOf(Tools.ProductId) : 0;

    /// <summary>Effet de ses outils sur la production d'un bâtiment : 1 s'il a tous ceux qu'il vise.</summary>
    public double ToolEffectOf(Structure building) => Tools.EffectOf(building, ToolsOf(building));

    /// <summary>Effet de son énergie sur un bâtiment : 1 s'il a tout, la moitié s'il n'a rien.</summary>
    public double EnergyEffectOf(Structure building) => Energy.EffectOf(EnergyShareOf(building));

    /// <summary>
    /// Part des postes d'un établissement d'enseignement pourvus à la dernière journée de travail (décidé le 27 décembre 2026) :
    /// elle fixe la part de ses places ouvertes. Les postes fermés comptent comme vides ; sans aucun poste prévu, tout est ouvert.
    /// </summary>
    public double SchoolStaffingOf(Structure building)
    {
        var posts = building.JobCapacity > 0 ? building.JobCapacity
            : building.TypeId is { } typeId && BuildingTypes.TryGetValue(typeId, out var type) ? type.Jobs : 0;
        return posts > 0 ? Math.Clamp(Workers.GetValueOrDefault(building.Id) / posts, 0, 1) : 1;
    }

    /// <summary>La « liste » d'un bâtiment, d'après son type du catalogue ; 0 (pas d'énergie) hors catalogue.</summary>
    public int TierOf(Structure building) =>
        building.TypeId is { } typeId && BuildingTypes.TryGetValue(typeId, out var type) ? type.Tier : 0;

    /// <summary>Vrai pour un bâtiment qui chauffe autant toute l'année (la forge).</summary>
    public bool HeatsAllYear(Structure building) =>
        building.TypeId is { } typeId && BuildingTypes.TryGetValue(typeId, out var type) && type.ConstantHeating;

    /// <summary>Pollution de chaque commune par habitant et par jour, recalculée chaque jour.</summary>
    public IReadOnlyDictionary<string, double> PollutionByCommune { get; set; } = new Dictionary<string, double>();

    public IEnumerable<Structure> Communes => Domain.Politics.Communes.All(_structures);

    public double Residents(string communeId) => Classes.Sum(c => c.MembersLivingIn(communeId));

    public int HousingPlaces(string communeId) => _structures.Values
        .Where(s => s.HousingPlaces > 0 && Domain.Politics.Communes.CommuneOf(s, _structures) == communeId)
        .Sum(s => s.HousingPlaces);

    /// <summary>Une commune sans habitants est une ville fantôme ; ses bâtiments sont des ruines.</summary>
    public bool IsGhostTown(string communeId) => Residents(communeId) < 1;

    public void AddStructure(Structure structure) => _structures.Add(structure.Id, structure);

    private readonly Dictionary<string, Inventory> _constructionReserves = [];

    /// <summary>
    /// Réserve de chantier d'une commune : les matériaux reçus à sa fondation. Hors du stockage, elle ne se perd ni ne
    /// se vend ; ses chantiers la prennent avant le stock de l'État et le marché.
    /// </summary>
    public Inventory ConstructionReserveOf(string communeId)
    {
        if (!_constructionReserves.TryGetValue(communeId, out var reserve))
            _constructionReserves[communeId] = reserve = new Inventory();
        return reserve;
    }

    /// <summary>
    /// Vrai si la commune a au moins un bâtiment logistique en service (catégorie Logistique du catalogue : entrepôt,
    /// grenier, silo, dépôt logistique). Un bâtiment en chantier n'est pas encore dans la partie.
    /// </summary>
    public bool HasLogisticsBuilding(string communeId) => _structures.Values.Any(s =>
        s.Kind == StructureKind.Building
        && s.TypeId is { } typeId && BuildingTypes.TryGetValue(typeId, out var type) && type.Category == Trade.LogisticsCategory
        && CommuneOf(s) == communeId);

    /// <summary>
    /// Ce qu'une commune peut envoyer par jour vers les autres communes (décidé le 20 novembre 2026) : la somme de ses
    /// bâtiments logistiques, selon leur niveau (réglages <c>shippingCapacityLevel1</c> et <c>shippingCapacityLevel2</c>).
    /// </summary>
    public double ShippingCapacity(string communeId) => _structures.Values
        .Where(s => s.Kind == StructureKind.Building && s.TypeId is { } typeId && BuildingTypes.TryGetValue(typeId, out var type)
            && type.Category == Trade.LogisticsCategory && CommuneOf(s) == communeId)
        .Sum(s => BuildingTypes[s.TypeId!].Level >= 2 ? Balance.Current.ShippingCapacityLevel2 : Balance.Current.ShippingCapacityLevel1)
        + CartsOf(communeId) * Balance.Current.CartCapacity;

    private readonly Dictionary<string, Inventory> _carts = [];
    private readonly Dictionary<string, int> _wantedCarts = [];

    /// <summary>Les charrettes d'une commune (décidé le 20 novembre 2026, voir <see cref="Carts"/>), créées au besoin.</summary>
    public Inventory CartStockOf(string communeId)
    {
        if (!_carts.TryGetValue(communeId, out var stock))
            _carts[communeId] = stock = new Inventory();
        return stock;
    }

    /// <summary>Les charrettes en service dans une commune (une charrette usée en partie compte pour sa part).</summary>
    public double CartsOf(string communeId) => _carts.TryGetValue(communeId, out var stock) ? stock.QuantityOf(Carts.ProductId) : 0;

    /// <summary>Le nombre de charrettes que le joueur veut pour une commune.</summary>
    public int WantedCartsOf(string communeId) => _wantedCarts.GetValueOrDefault(communeId);

    public void SetWantedCarts(string communeId, int wanted)
    {
        if (wanted <= 0)
            _wantedCarts.Remove(communeId);
        else
            _wantedCarts[communeId] = wanted;
    }

    /// <summary>La capacité d'envoi que chaque commune a utilisée le dernier jour (échanges et lignes).</summary>
    public IReadOnlyDictionary<string, double> ShippingCapacityUsed { get; set; } = new Dictionary<string, double>();

    /// <summary>Les chargements partis hier vers une autre commune, qui arrivent au début de la journée.</summary>
    public List<Shipment> ShipmentsInTransit { get; } = [];

    /// <summary>Les accords entre communes en vigueur, dans l'ordre de signature (décidé le 8 décembre 2026).</summary>
    public List<CommuneAccord> CommuneAccords { get; } = [];

    /// <summary>Ce que chaque accord a envoyé le dernier jour.</summary>
    public IReadOnlyDictionary<string, double> AccordDeliveries { get; set; } = new Dictionary<string, double>();

    /// <summary>
    /// Les stocks gardés hors des bâtiments de stockage, avec la commune où ils sont (null si on ne la connaît plus) :
    /// réserves des lignes d'approvisionnement, réserves de combustible, réserves de chantier, produits des habitants.
    /// </summary>
    public IEnumerable<(string? CommuneId, Inventory Stock)> StocksOutsideStorage()
    {
        string? CommuneOfBuilding(string buildingId) => _structures.TryGetValue(buildingId, out var building) ? CommuneOf(building) : null;

        foreach (var (buildingId, reserve) in _reserves)
            yield return (CommuneOfBuilding(buildingId), reserve);
        foreach (var (buildingId, stock) in _fuelStocks)
            yield return (CommuneOfBuilding(buildingId), stock);
        foreach (var (buildingId, stock) in _toolStocks)
            yield return (CommuneOfBuilding(buildingId), stock);
        foreach (var (communeId, reserve) in _constructionReserves)
            yield return (communeId, reserve);
        foreach (var socialClass in Classes)
            yield return (socialClass.CommuneId, socialClass.Goods);
    }

    private readonly List<ConstructionSite> _constructionSites = [];

    /// <summary>Bâtiments en chantier : ils ne sont pas encore dans <see cref="Structures"/>.</summary>
    public IReadOnlyList<ConstructionSite> ConstructionSites => _constructionSites;

    public void AddConstructionSite(ConstructionSite site) => _constructionSites.Add(site);

    /// <summary>Un identifiant est pris par une structure ou par un bâtiment en chantier.</summary>
    public bool IsIdTaken(string id) => _structures.ContainsKey(id) || _constructionSites.Any(s => s.Building.Id == id);

    /// <summary>
    /// Avance chaque chantier d'un jour ; les bâtiments dont le chantier est fini rejoignent la partie. Renvoie ces
    /// bâtiments.
    /// </summary>
    public IReadOnlyList<Structure> AdvanceConstructionSites()
    {
        var finished = new List<Structure>();
        for (var i = _constructionSites.Count - 1; i >= 0; i--)
        {
            var site = _constructionSites[i] with { DaysLeft = _constructionSites[i].DaysLeft - 1 };
            if (site.DaysLeft > 0)
            {
                _constructionSites[i] = site;
                continue;
            }

            _constructionSites.RemoveAt(i);
            AddStructure(site.Building);
            finished.Insert(0, site.Building);
        }

        return finished;
    }

    private readonly Dictionary<string, int> _moves = [];

    /// <summary>
    /// Les bâtiments d'extraction en déménagement (décidé le 29 novembre 2026) et les jours qu'il leur reste : ils ne
    /// produisent pas, mais leurs salaires sont payés ; leur position est déjà la nouvelle.
    /// </summary>
    public IReadOnlyDictionary<string, int> Moves => _moves;

    public bool IsMoving(string buildingId) => _moves.ContainsKey(buildingId);

    public void StartMove(string buildingId, int days) => _moves[buildingId] = Math.Max(1, days);

    /// <summary>Avance chaque déménagement d'un jour ; renvoie les bâtiments qui ont fini (ils produisent dès le lendemain).</summary>
    public IReadOnlyList<string> AdvanceMoves()
    {
        var finished = new List<string>();
        foreach (var (id, days) in _moves.ToList())
        {
            if (days > 1)
                _moves[id] = days - 1;
            else
            {
                _moves.Remove(id);
                finished.Add(id);
            }
        }
        return finished;
    }

    /// <summary>Ajoute une classe née en cours de partie (par exemple d'un passage entre classes).</summary>
    public void AddClass(SocialClass socialClass)
    {
        _classesById.Add(socialClass.Id, socialClass);
        _classes.Add(socialClass);
    }

    /// <summary>Remplace une structure existante par sa version modifiée (même identifiant).</summary>
    public void UpdateStructure(Structure structure)
    {
        if (!_structures.ContainsKey(structure.Id))
            throw new KeyNotFoundException($"Structure inconnue : {structure.Id}");
        // Un bâtiment qui n'est plus public quitte son organisme.
        if (structure.OrganizationId is not null && structure.Kind == StructureKind.Building && structure.Ownership != Ownership.Public)
            structure = structure with { OrganizationId = null, JobsSetByPlayer = false };
        _structures[structure.Id] = structure;
    }

    // ---- Organismes (décidé le 27 décembre 2026) ------------------------------------------------------------------------

    private readonly Dictionary<string, Organization> _organizations = [];

    /// <summary>Les organismes de la partie, par identifiant ; aucun au départ, c'est le joueur qui les crée.</summary>
    public IReadOnlyDictionary<string, Organization> Organizations => _organizations;

    public void AddOrganization(Structure structure, Organization organization)
    {
        AddStructure(structure);
        _organizations[structure.Id] = organization;
    }

    /// <summary>Retire un organisme dissous ; ses bâtiments doivent déjà l'avoir quitté.</summary>
    public void RemoveOrganization(string organizationId)
    {
        _organizations.Remove(organizationId);
        _structures.Remove(organizationId);
        Wages.Forget(organizationId);
    }

    // Bâtiment public → ventes par jour, en moyenne sur une trentaine de jours (relevé, sans effet sur la partie sans organisme).
    private readonly Dictionary<string, (double PerDay, int Days)> _buildingSales = [];

    public void RecordBuildingSales(string buildingId, double amount)
    {
        var (perDay, days) = _buildingSales.GetValueOrDefault(buildingId);
        days = Math.Min(days + 1, 30);
        _buildingSales[buildingId] = (perDay + (amount - perDay) / days, days);
    }

    /// <summary>Ce que les ventes d'un bâtiment public rapportent pour 30 jours, d'après les 30 derniers jours environ.</summary>
    public double MonthlySalesOf(string buildingId) => 30 * _buildingSales.GetValueOrDefault(buildingId).PerDay;

    /// <summary>Les bâtiments confiés à un organisme.</summary>
    public IEnumerable<Structure> BuildingsOfOrganization(string organizationId) =>
        _structures.Values.Where(s => s.Kind == StructureKind.Building && s.OrganizationId == organizationId);

    /// <summary>Part des postes de cadres pourvus à la direction d'un organisme, d'après la dernière journée de travail.</summary>
    public double OrganizationStaffingOf(string organizationId) =>
        _structures.TryGetValue(organizationId, out var organization) && organization.Jobs > 0
            ? Math.Clamp(Workers.GetValueOrDefault(organizationId) / organization.Jobs, 0, 1)
            : 0;

    /// <summary>
    /// L'organisme de ce domaine qui sert une commune : le sien, sinon celui de l'entité la plus proche au-dessus d'elle. Un
    /// organisme sans bâtiment ne sert personne.
    /// </summary>
    public Organization? OrganizationServing(string communeId, OrganizationDomain domain)
    {
        if (_organizations.Count == 0)
            return null;
        for (var current = _structures.GetValueOrDefault(communeId); current is not null;
             current = current.ParentId is { } parentId ? _structures.GetValueOrDefault(parentId) : null)
        {
            var own = _organizations.Values.FirstOrDefault(o => o.ManagerId == current.Id && o.Domain == domain);
            if (own is not null && BuildingsOfOrganization(own.Id).Any())
                return own;
        }

        return null;
    }
}
