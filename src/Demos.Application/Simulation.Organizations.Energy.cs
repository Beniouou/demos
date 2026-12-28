using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Shared;

namespace Demos.Application;

/// <summary>
/// Ce qu'un organisme de l'énergie décide seul, une fois par mois (décidé le 27 décembre 2026) : les postes de ses puits, mines
/// et camps, le combustible, et la construction d'un puits ou d'une pompe. Une direction au complet décide chaque mois et prévoit
/// les deux mois à venir ; une direction incomplète décide tous les deux mois, et seulement après un manque ; sans cadre, rien.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Part des postes de direction à partir de laquelle un organisme décide chaque mois et prévoit (proposition).</summary>
    private const double FullDirection = 0.75;

    /// <summary>Sous cette part de besoins couverts, l'énergie manque (proposition).</summary>
    private const double Shortage = 0.98;

    /// <summary>Jours sur lesquels un organisme refait ou écoule ses réserves de combustible (proposition).</summary>
    private const double StockCorrectionDays = 90;

    /// <summary>Jours que son stock doit tenir sans production pour qu'un organisme n'ait rien à craindre avant sa prochaine décision.</summary>
    private const double DaysBetweenDecisions = 30;

    /// <summary>La plus grande part des postes d'un bâtiment qu'un organisme ferme en un mois (proposition).</summary>
    private const double MaxClosedPerMonth = 0.25;

    /// <summary>Un combustible manque à un bâtiment quand il en reste moins que ces jours d'hiver (proposition).</summary>
    private const double FuelShortageDays = 15;

    /// <summary>Un écart plus petit que cette part ne lui fait changer ni les postes, ni construire (proposition).</summary>
    private const double SmallChange = 0.05;

    /// <summary>Ce que coûtent l'énergie et les outils de ses bâtiments, par rapport aux salaires, pour le budget proposé (proposition).</summary>
    private const double OtherCosts = 0.1;

    /// <summary>La plus grande part de son argent du mois, direction payée, qu'un organisme garde pour le combustible avant d'ouvrir des postes (proposition).</summary>
    private const double MaxHeatingShare = 0.5;

    /// <summary>Marge au-dessus des besoins, selon l'objectif (proposition).</summary>
    private static double MarginOf(OrganizationObjective objective) => objective == OrganizationObjective.Security ? 0.2 : 0.05;

    /// <summary>Jours de besoins (ceux de la saison la plus dure) gardés en stock pour un combustible, selon l'objectif (proposition).</summary>
    private static double StockDaysOf(OrganizationObjective objective) => objective == OrganizationObjective.Security ? 60 : 30;

    private void Decide(Organization organization, int month)
    {
        var staffing = World.OrganizationStaffingOf(organization.Id);
        if (staffing <= 0)
        {
            if (organization.Decisions.FirstOrDefault()?.Kind != OrganizationDecisionKind.NoDirection)
                Record(organization, OrganizationDecisionKind.NoDirection, "Aucune décision : la direction n'a pas de cadre");
            return;
        }

        var full = staffing >= FullDirection;
        if (!full && (month - organization.DecidedFor < 2 || (organization.CoverageLastMonth ?? 1) >= Shortage))
            return;
        organization.DecidedFor = month;
        if (organization.Domain == OrganizationDomain.Education)
        {
            DecideEducation(organization);
            return;
        }

        // Le combustible d'abord : il change les besoins en bois et en charbon.
        ChooseFuels(organization);
        var seasons = full ? new HashSet<Season> { Clock.Season, GameClock.SeasonOf(Clock.Today.AddMonths(2)) } : [Clock.Season];
        var demand = DemandIn(seasons);
        Construct(organization, demand);
        // Une direction au complet remplit ses réserves pour la saison la plus dure de l'année ; sinon, pour celle en cours.
        SetPosts(organization, demand, full ? DemandIn(Enum.GetValues<Season>()) : demand);
    }

    /// <summary>
    /// Les besoins par jour des bâtiments de chaque commune, par produit : les plus forts de ces saisons.
    /// </summary>
    private Dictionary<(string CommuneId, string ProductId), double> DemandIn(IEnumerable<Season> seasons)
    {
        var demand = new Dictionary<(string, string), double>();
        foreach (var season in seasons)
            foreach (var (communeId, byProduct) in AddBackupHeating(
                         Trade.BuildingDemand(World.Structures, WorkersOrPosts(), World.TierOf, season, World.HeatsAllYear), World.Structures, season))
                foreach (var (productId, quantity) in byProduct.Where(p => Organizations.IsEnergyProduct(p.Key)))
                    demand[(communeId, productId)] = Math.Max(demand.GetValueOrDefault((communeId, productId)), quantity);
        return demand;
    }

    /// <summary>
    /// Les travailleurs de chaque bâtiment ; avant le premier jour de la partie, personne n'est encore embauché : ses postes ouverts,
    /// sans quoi les matières des ateliers manqueraient aux besoins.
    /// </summary>
    private IReadOnlyDictionary<string, double> WorkersOrPosts() => World.Workers.Count > 0 ? World.Workers
        : World.Structures.Values.Where(s => s.Kind == StructureKind.Building && s.Jobs > 0).ToDictionary(s => s.Id, s => (double)s.Jobs);

    /// <summary>Ce qu'un poste ouvert de ce bâtiment produit par jour : mesuré la veille, sinon celui de sa recette sur sa terre.</summary>
    private double OutputPerPost(Structure building)
    {
        var recipe = building.Production?.QuantityPerWorker ?? 0;
        var yesterday = building.Jobs > 0 ? World.Produced.GetValueOrDefault(building.Id) / building.Jobs : 0;
        return yesterday > 0 ? Math.Max(yesterday, recipe * 0.25) : recipe * World.LandStateOf(building);
    }

    /// <summary>
    /// Les postes qu'il faut à ces bâtiments, commune par commune et produit par produit, pour couvrir les besoins avec la marge de
    /// l'objectif, et pour refaire les réserves de la saison la plus dure si elle est donnée ; avec la raison, pour le journal.
    /// Avec <paramref name="minimum"/>, seulement de quoi ne manquer de rien d'ici sa prochaine décision, stock compris.
    /// </summary>
    private List<(Structure Building, string ProductId, int Posts, string Reason)> PostsNeeded(
        string managerId, OrganizationObjective objective, IReadOnlyCollection<Structure> buildings,
        IReadOnlyDictionary<(string CommuneId, string ProductId), double> demand,
        IReadOnlyDictionary<(string CommuneId, string ProductId), double>? peak, bool minimum = false)
    {
        var own = buildings.Select(b => b.Id).ToHashSet();
        var producers = World.Structures.Values.Where(s => s.Kind == StructureKind.Building && s.Production is not null).ToList();
        var groups = buildings.Where(b => b.Production is not null && b.JobCapacity > 0)
            .GroupBy(b => (CommuneId: World.CommuneOf(b)!, b.Production!.Value.ProductId))
            .OrderBy(g => g.Key.ProductId).ThenBy(g => g.Key.CommuneId).ToList();
        var logistics = World.Communes.ToDictionary(c => c.Id, c => World.HasLogisticsBuilding(c.Id));

        var wishes = new List<(Structure Building, string ProductId, int Posts, string Reason)>();
        foreach (var group in groups)
        {
            var (communeId, productId) = group.Key;
            double NeedFrom(IReadOnlyDictionary<(string CommuneId, string ProductId), double> source)
            {
                var here = source.GetValueOrDefault((communeId, productId));
                if (productId == Energy.Water)
                    return here;
                // Un combustible voyage : les communes du territoire qui n'en produisent pas comptent sur celles qui en produisent.
                var suppliers = groups.Where(g => g.Key.ProductId == productId).Select(g => g.Key.CommuneId).ToList();
                return here + source.Where(d => d.Key.ProductId == productId && d.Key.CommuneId != communeId
                        && StructureTree.IsWithin(World.Structures[d.Key.CommuneId], managerId, World.Structures)
                        && !producers.Any(p => p.Production!.Value.ProductId == productId && World.CommuneOf(p) == d.Key.CommuneId)
                        && Trade.CanTrade(communeId, d.Key.CommuneId, id => logistics.GetValueOrDefault(id)))
                    .Sum(d => d.Value) / suppliers.Count;
            }

            var needed = NeedFrom(demand);
            var others = producers.Where(p => !own.Contains(p.Id) && p.Production!.Value.ProductId == productId && World.CommuneOf(p) == communeId)
                .Sum(p => p.Jobs * OutputPerPost(p));
            var stock = World.MarketOf(communeId).QuantityOf(productId);
            var wanted = needed * (1 + (minimum ? 0 : MarginOf(objective))) - others;
            if (minimum && productId != Energy.Water)
                wanted -= stock / DaysBetweenDecisions;
            if (productId != Energy.Water && peak is not null)
                wanted += (StockDaysOf(objective) * NeedFrom(peak) - stock) / StockCorrectionDays;

            var capacity = group.Sum(b => b.JobCapacity * OutputPerPost(b));
            var use = capacity > 0 ? Math.Clamp(wanted / capacity, 0, 1) : 0;
            var reason = $"besoins ({ProductName(productId)}) : {needed:N0} par jour"
                + (others >= 0.5 ? $", dont {others:N0} fournis par d'autres bâtiments" : "")
                + (productId == Energy.Water ? "" : $", {stock:N0} en stock");
            if (group.Select(b => LawForbiddingFuel(productId, b)).FirstOrDefault(l => l is not null) is { } ban)
                reason += $", chauffage interdit par la loi « {ban.Name} »";
            else if (group.FirstOrDefault(b => b.Rules.AvoidedFuel == productId) is { } discouraged)
                reason += $", à éviter d'après la loi « {DecidingLawFor(World.LawBook, Bricks.HeatingWith(productId), discouraged)?.Name} »";
            foreach (var building in group)
                wishes.Add((building, productId, (int)Math.Ceiling(building.JobCapacity * use - 1e-9), reason));
        }

        return wishes;
    }

    /// <summary>
    /// Le budget par mois à proposer pour un organisme de l'énergie (décidé le 27 décembre 2026) : les salaires des postes qui
    /// couvrent les besoins avec la marge de l'objectif, en moyenne sur les saisons, plus leur combustible au prix du marché, et une part pour l'eau et les outils,
    /// moins les ventes de ses bâtiments à ces postes. Refaire les réserves n'y est pas compté : cela ne dure que quelques mois.
    /// </summary>
    public double SuggestedOrganizationBudget(OrganizationDomain domain, string managerId, OrganizationObjective objective,
        IReadOnlyCollection<string> buildingIds)
    {
        var buildings = buildingIds.Distinct().Select(id => World.Structures.GetValueOrDefault(id)).OfType<Structure>().ToList();
        var posts = new Dictionary<string, double>();
        var seasons = Enum.GetValues<Season>();
        if (domain == OrganizationDomain.Education)
            posts = SchoolPostsNeeded(objective, buildings).ToDictionary(n => n.Building.Id, n => (double)n.Posts);
        else foreach (var season in seasons)
            foreach (var need in PostsNeeded(managerId, objective, buildings, DemandIn([season]), null))
                posts[need.Building.Id] = posts.GetValueOrDefault(need.Building.Id) + need.Posts / (double)seasons.Length;

        var wages = 30 * Organizations.DirectorsFor(buildings.Count) * Balance.Current.OrganizationDirectorWage;
        var (sales, fuel) = (0.0, 0.0);
        foreach (var building in buildings)
        {
            var open = posts.GetValueOrDefault(building.Id, building.Jobs);
            fuel += MonthlyFuelCostOf(building, open);
            wages += 30 * Staffing.WageBillPerJob(building) * open;
            if (building.Jobs > 0)
                sales += World.MonthlySalesOf(building.Id) * Math.Min(1, open / building.Jobs);
        }

        return Math.Max(0, Math.Ceiling((wages * (1 + (domain == OrganizationDomain.Education ? SchoolOtherCosts : OtherCosts)) + fuel - sales) / 100) * 100);
    }

    /// <summary>
    /// Ce que coûte par mois, en moyenne sur l'année, le combustible d'un bâtiment à ce nombre de postes, au prix du marché de sa commune.
    /// </summary>
    private double MonthlyFuelCostOf(Structure building, double posts)
    {
        if (World.TierOf(building) != 1 || World.CommuneOf(building) is not { } communeId)
            return 0;
        var units = posts + building.HousingPlaces + building.SchoolPlaces;
        var heating = World.HeatsAllYear(building) ? 1 : Enum.GetValues<Season>().Average(Energy.HeatingFactor);
        return 30 * units * Energy.HeatingPerUnit * heating * World.MarketOf(communeId).PriceOf(Energy.FuelOf(building));
    }

    /// <summary>
    /// Ouvre ou ferme des postes dans les bâtiments de l'organisme, selon les besoins et ce que sa caisse peut payer : l'eau d'abord,
    /// puis de quoi ne manquer d'aucun combustible, puis la marge et les réserves. Il ne signale un manque d'argent que si les besoins
    /// eux-mêmes ne sont pas couverts (corrigé le 27 décembre 2026).
    /// </summary>
    private void SetPosts(Organization organization, IReadOnlyDictionary<(string CommuneId, string ProductId), double> demand,
        IReadOnlyDictionary<(string CommuneId, string ProductId), double> peak)
    {
        var buildings = World.BuildingsOfOrganization(organization.Id).ToList();
        var minimums = PostsNeeded(organization.ManagerId, organization.Settings.Objective, buildings, demand, null, minimum: true)
            .ToDictionary(n => n.Building.Id, n => n.Posts);
        var wishes = PostsNeeded(organization.ManagerId, organization.Settings.Objective, buildings, demand, peak)
            .Select(need =>
            {
                var building = need.Building;
                var posts = Math.Max(need.Posts, building.Jobs - (int)Math.Ceiling(building.JobCapacity * MaxClosedPerMonth));
                // Un petit écart ne vaut pas un changement.
                return Math.Abs(posts - building.Jobs) < SmallChange * building.JobCapacity ? need with { Posts = building.Jobs } : need with { Posts = posts };
            })
            .ToList();

        // L'eau d'abord ; les combustibles se partagent le reste.
        OpenPosts(organization, wishes.GroupBy(w => w.ProductId == Energy.Water).OrderByDescending(g => g.Key)
            .Select(g => g.Select(w => new PostWish(w.Building, w.Posts, Math.Min(w.Posts, minimums.GetValueOrDefault(w.Building.Id, w.Posts)), w.Reason)).ToList()),
            "sa caisse ne permet pas encore toute la marge et les réserves");
    }

    /// <summary>Ce qu'un organisme veut ouvrir dans un bâtiment.</summary>
    /// <param name="Minimum">Les postes sans lesquels ses besoins ne sont pas couverts ; en dessous, il signale un manque d'argent.</param>
    private sealed record PostWish(Structure Building, int Posts, int Minimum, string Reason);

    /// <summary>
    /// Ouvre ou ferme des postes selon ce que la caisse peut payer pour un mois, direction payée et chauffage réservé (au plus la moitié du reste : des postes dans le froid valent mieux qu'aucun) : un groupe après l'autre, et dans
    /// chacun les minimums d'abord, puis le reste.
    /// </summary>
    private void OpenPosts(Organization organization, IEnumerable<List<PostWish>> groups, string partly)
    {
        var direction = World.Structures[organization.Id];
        var money = organization.Fund.Balance - 30 * direction.Jobs * Staffing.WageBillPerJob(direction);
        money -= Math.Min(World.BuildingsOfOrganization(organization.Id).Sum(b => MonthlyFuelCostOf(b, b.Jobs)), Math.Max(0, money) * MaxHeatingShare);
        foreach (var kind in groups)
        {
            // De 0 à 1 : la part des besoins ; de 1 à 2 : la part de ce qu'il veut en plus, marge et réserves.
            static int PostsAt(PostWish w, double share) =>
                (int)Math.Floor(share <= 1 ? w.Minimum * share : w.Minimum + (w.Posts - w.Minimum) * (share - 1));

            double CostAt(double share) => kind.Sum(w => MonthlyCostOf(organization, w.Building, PostsAt(w, share)));
            var share = 2.0;
            if (CostAt(2) > Math.Max(0, money))
            {
                var (low, high) = (0.0, 2.0);
                for (var i = 0; i < 12; i++)
                {
                    share = (low + high) / 2;
                    if (CostAt(share) > Math.Max(0, money))
                        high = share;
                    else
                        low = share;
                }

                share = low;
            }

            money -= CostAt(share);
            foreach (var wished in kind)
            {
                var (building, wish, minimum, reason) = wished;
                var posts = PostsAt(wished, share);
                if (posts == building.Jobs)
                    continue;
                World.UpdateStructure(building with { Jobs = posts, Capacity = building.JobCapacity });
                if (posts == 0)
                    World.Wages.Forget(building.Id);
                var tooPoor = posts < minimum;
                Record(organization, tooPoor ? OrganizationDecisionKind.Blocked : OrganizationDecisionKind.Posts,
                    $"{World.DisplayNameOf(building)} : {posts} postes ouverts au lieu de {building.Jobs}, "
                    + (tooPoor ? $"il en faudrait {minimum} mais sa caisse ne suffit pas"
                        : posts < wish ? $"{reason} ; {partly}" : reason), building.Id);
            }
        }
    }

    private string ProductName(string productId) => World.Products.FirstOrDefault(p => p.Id == productId)?.Name.ToLowerInvariant() ?? productId;

    /// <summary>
    /// Ce que coûte un bâtiment pour un mois à ce nombre de postes : ses salaires moins ses ventes. Les postes en plus de ceux du
    /// mois fini ne comptent pas de ventes : rien ne dit que leur production trouvera preneur.
    /// </summary>
    private static double MonthlyCostOf(Organization organization, Structure building, int posts)
    {
        var sales = organization.SalesOf(building.Id);
        return 30 * Staffing.WageBillPerJob(building) * posts - (building.Jobs > 0 ? sales * Math.Min(1, posts / (double)building.Jobs) : 0);
    }

    /// <summary>
    /// Le combustible qu'un organisme préfère : selon son objectif pour l'énergie (aucun pour « ne jamais manquer »), selon son
    /// réglage « Chauffage » pour les autres domaines (décidé le 27 décembre 2026).
    /// </summary>
    private static OrganizationHeating? PreferredHeating(Organization organization) =>
        organization.Domain != OrganizationDomain.Energy ? organization.Settings.Heating : organization.Settings.Objective switch
        {
            OrganizationObjective.Cost => OrganizationHeating.Cheapest,
            OrganizationObjective.Pollution => OrganizationHeating.Cleanest,
            _ => null,
        };

    /// <summary>
    /// Le combustible que les organismes ont déjà promis à leurs bâtiments ce mois-ci, par commune : ils se partagent le même stock.
    /// </summary>
    private readonly Dictionary<(string CommuneId, string Fuel), double> _promisedFuel = [];

    /// <summary>
    /// Chaque organisme choisit le combustible de ses bâtiments ; celui de l'énergie, si le joueur le permet, aussi celui des bâtiments
    /// publics sans organisme des communes qu'il sert, jamais celui des bâtiments d'un autre organisme. Il quitte
    /// d'abord un combustible qui manque ; puis il passe à celui qu'il préfère autant de bâtiments que le stock peut
    /// en chauffer, réserve comprise.
    /// </summary>
    private void ChooseFuels(Organization organization)
    {
        var preferred = PreferredHeating(organization);
        foreach (var commune in World.Communes.ToList())
        {
            if (!StructureTree.IsWithin(commune, organization.ManagerId, World.Structures))
                continue;
            var serves = organization.Settings.ChoosesFuels && World.OrganizationServing(commune.Id, organization.Domain) == organization;
            var buildings = World.Structures.Values.Where(b => b.Kind == StructureKind.Building && b.Ownership == Ownership.Public
                    && World.TierOf(b) == 1 && Energy.UnitsOf(b) > 0 && World.CommuneOf(b) == commune.Id
                    && (b.OrganizationId == organization.Id || serves && b.OrganizationId is null))
                .ToList();
            var market = World.MarketOf(commune.Id);
            // Ce qu'il reste à promettre de chaque combustible : le stock, moins la réserve des bâtiments qui y passent.
            var left = Energy.HeatingFuels.ToDictionary(f => f, f => market.QuantityOf(f) - _promisedFuel.GetValueOrDefault((commune.Id, f)));
            static double WinterDay(Structure b) => Energy.UnitsOf(b) * Energy.HeatingPerUnit * Energy.HeatingFactor(Season.Winter);
            static bool Allowed(Structure b, string fuel) => b.Rules.BannedFuel != fuel && b.Rules.AvoidedFuel != fuel;
            NoteBackupFuel(organization, commune, buildings);

            // Une loi a changé le combustible de ses bâtiments : il en prend acte, et le note une fois.
            foreach (var group in buildings.Where(b => b.HeatingProductId != Energy.FuelOf(b) && b.Rules.BannedFuel is not null)
                         .GroupBy(b => (Fuel: Energy.FuelOf(b), Law: LawForbiddingFuel(b.Rules.BannedFuel!, b)?.Name)).ToList())
            {
                foreach (var building in group)
                    World.UpdateStructure(World.Structures[building.Id] with { HeatingProductId = group.Key.Fuel });
                Record(organization, OrganizationDecisionKind.Fuel, $"{commune.Name} : {(group.Count() > 1 ? $"{group.Count()} bâtiments se chauffent" : $"{World.DisplayNameOf(group.First())} se chauffe")}"
                    + $" au combustible « {ProductName(group.Key.Fuel)} », imposé par la loi « {group.Key.Law} »", group.Count() == 1 ? group.First().Id : null);
            }

            void Switch(IEnumerable<Structure> candidates, string fuel, string why)
            {
                var changed = new List<Structure>();
                foreach (var building in candidates.Where(b => Allowed(b, fuel)))
                {
                    var reserve = Energy.FuelReserveOf(building);
                    if (left[fuel] < reserve)
                        continue;
                    left[fuel] -= reserve;
                    _promisedFuel[(commune.Id, fuel)] = _promisedFuel.GetValueOrDefault((commune.Id, fuel)) + reserve;
                    changed.Add(building);
                    World.UpdateStructure(World.Structures[building.Id] with { HeatingProductId = fuel });
                }

                if (changed.Count > 0)
                    Record(organization, OrganizationDecisionKind.Fuel, $"{commune.Name} : "
                        + (changed.Count == 1 ? $"{World.DisplayNameOf(changed[0])} se chauffe" : $"{changed.Count} bâtiments se chauffent")
                        + $" au combustible « {ProductName(fuel)} », {why}", changed.Count == 1 ? changed[0].Id : null);
            }

            // Un bâtiment manque de son combustible quand ni sa réserve ni le stock ne tiennent quelques jours.
            var lacking = buildings.Where(b => World.FuelStockOf(b).QuantityOf(Energy.FuelOf(b)) < FuelShortageDays * WinterDay(b)
                && market.QuantityOf(Energy.FuelOf(b)) < FuelShortageDays * WinterDay(b)).ToList();
            foreach (var group in lacking.GroupBy(Energy.FuelOf))
                if (Energy.HeatingFuels.Where(f => f != group.Key).MaxBy(f => left[f]) is { } other)
                    Switch(group, other, $"« {ProductName(group.Key)} » manque");

            var best = preferred switch
            {
                OrganizationHeating.Cheapest => Energy.HeatingFuels.MinBy(market.PriceOf),
                OrganizationHeating.Cleanest => Energy.HeatingFuels.MinBy(PollutionPerUnit),
                _ => null,
            };
            if (best is not null)
                Switch(buildings.Where(b => !lacking.Contains(b) && Energy.FuelOf(b) != best), best,
                    preferred == OrganizationHeating.Cheapest ? "c'est le moins cher" : "sa production pollue le moins");
        }
    }

    /// <summary>
    /// Une loi demande d'éviter un combustible : l'organisme note quand ses bâtiments s'en passent, et quand ils y reviennent parce
    /// que l'autre manque.
    /// </summary>
    private void NoteBackupFuel(Organization organization, Structure commune, IReadOnlyCollection<Structure> buildings)
    {
        var concerned = buildings.Where(b => Energy.BackupFuelOf(b) is not null && World.BackupHeatingShares.ContainsKey(b.Id)).ToList();
        if (concerned.Count == 0)
        {
            if (!buildings.Any(b => Energy.BackupFuelOf(b) is not null))
                organization.OnBackupFuel.Remove(commune.Id);
            return;
        }

        var share = concerned.Sum(b => World.BackupHeatingShares[b.Id] * Energy.UnitsOf(b)) / concerned.Sum(Energy.UnitsOf);
        var onBackup = share > SmallChange;
        if (organization.OnBackupFuel.TryGetValue(commune.Id, out var before) && before == onBackup)
            return;
        organization.OnBackupFuel[commune.Id] = onBackup;
        var (avoided, wanted) = (Energy.BackupFuelOf(concerned[0])!, Energy.FuelOf(concerned[0]));
        var law = DecidingLawFor(World.LawBook, Bricks.HeatingWith(avoided), concerned[0])?.Name;
        Record(organization, OrganizationDecisionKind.Fuel, onBackup
            ? $"{commune.Name} : « {ProductName(wanted)} » manque, {share:P0} du chauffage vient encore du combustible « {ProductName(avoided)} », à éviter d'après la loi « {law} »"
            : $"{commune.Name} : tout le chauffage vient du combustible « {ProductName(wanted)} », comme le demande la loi « {law} »");
    }

    /// <summary>Pollution pour une unité de ce combustible, d'après le type de bâtiment le plus propre qui l'extrait.</summary>
    private double PollutionPerUnit(string productId) =>
        World.BuildingTypes.Values
            .SelectMany(t => t.AvailableRecipes.Where(r => r.ProductId == productId && r.QuantityPerWorker > 0 && t.Tier == 1)
                .Select(r => t.PollutionPerWorker / r.QuantityPerWorker))
            .DefaultIfEmpty(double.MaxValue).Min();

    /// <summary>
    /// Quand tous les puits d'une commune, même au complet, ne suffisent pas : un puits, ou une pompe pour un gros manque, à la
    /// taille du besoin, avec sa seule caisse : il achète tous ses matériaux.
    /// </summary>
    private void Construct(Organization organization, IReadOnlyDictionary<(string CommuneId, string ProductId), double> demand)
    {
        foreach (var commune in World.Communes.ToList())
        {
            if (World.OrganizationServing(commune.Id, organization.Domain) != organization
                && !(commune.Id == organization.ManagerId && !World.BuildingsOfOrganization(organization.Id).Any()))
                continue;
            var needed = demand.GetValueOrDefault((commune.Id, Energy.Water)) * (1 + MarginOf(organization.Settings.Objective));
            var capacity = World.Structures.Values.Concat(World.ConstructionSites.Select(s => s.Building))
                .Where(b => b.Kind == StructureKind.Building && b.Production?.ProductId == Energy.Water && World.CommuneOf(b) == commune.Id)
                .Sum(b => b.JobCapacity * (World.Structures.ContainsKey(b.Id) ? OutputPerPost(b) : b.Production!.Value.QuantityPerWorker));
            var missing = needed - capacity;
            if (missing <= SmallChange * needed)
                continue;

            if (!organization.Settings.CanBuild)
            {
                Record(organization, OrganizationDecisionKind.Blocked,
                    $"{commune.Name} : il manque {missing:N0} d'eau par jour, mais l'organisme n'a pas le droit de construire");
                continue;
            }

            // Le plus petit type qui couvre le manque d'abord ; l'autre s'il est impossible.
            var types = World.BuildingTypes.Values.Where(t => t.CanBeBuilt && t.AvailableRecipes.Any(r => r.ProductId == Energy.Water))
                .Select(t => (Type: t, Output: t.Jobs * t.AvailableRecipes.First(r => r.ProductId == Energy.Water).QuantityPerWorker))
                .Where(t => t.Output > 0)
                .OrderBy(t => t.Output >= missing ? 0 : 1).ThenBy(t => t.Output >= missing ? t.Output : -t.Output).ToList();
            var refusal = BuildFirstPossible(organization, commune,
                types.Select(t => (t.Type, Math.Clamp(missing / t.Output, 0.1, 1))), (type, id) => type.BuildFor(Energy.Water, id, commune.Id),
                $"il manque {missing:N0} d'eau par jour");
            if (refusal is not null)
                Record(organization, OrganizationDecisionKind.Blocked, $"{commune.Name} : il manque {missing:N0} d'eau par jour, chantier impossible : {refusal}");
        }
    }

    /// <summary>
    /// Lance avec la caisse de l'organisme le premier de ces chantiers qui est possible. Renvoie null si l'un d'eux a commencé,
    /// sinon ce qui empêche le premier.
    /// </summary>
    private string? BuildFirstPossible(Organization organization, Structure commune, IEnumerable<(BuildingType Type, double Size)> types,
        Func<BuildingType, string, Structure> make, string why)
    {
        string? refusal = null;
        foreach (var (type, size) in types)
        {
            var number = 1;
            while (World.IsIdTaken($"{type.Id}-{number}"))
                number++;
            var building = make(type, $"{type.Id}-{number}") with
            {
                OrganizationId = organization.Id, JobsSetByPlayer = true, StateOwned = World.Structures[organization.ManagerId].IsNational,
            };
            var outcome = Build(building, PaymentMode.MoneyOnly, null, size, 0, null, organization);
            refusal ??= outcome.Problem;
            if (!outcome.Started)
                continue;
            Record(organization, OrganizationDecisionKind.Construction,
                $"{commune.Name} : chantier d'un bâtiment {type.Name} ({outcome.Plan!.Money:N0} ¤), {why}", building.Id);
            return null;
        }

        return refusal ?? "aucun bâtiment ne convient";
    }

    /// <summary>
    /// Le rang de service d'un bâtiment quand l'énergie manque : dans une commune où une loi sert les logements d'abord, eux ;
    /// ailleurs, selon la règle de l'organisme qui sert la commune.
    /// </summary>
    private Func<Structure, int>? EnergyServiceRank()
    {
        var byLaw = World.Structures.Values.Where(b => b.Rules.HousingFirst).Select(World.CommuneOf).OfType<string>().ToHashSet();
        if (byLaw.Count == 0 && World.Organizations.Values.All(o => o.Domain != OrganizationDomain.Energy || o.Settings.ServeFirst == OrganizationPriority.None))
            return null;
        var priorities = World.Communes.ToDictionary(c => c.Id, c =>
            World.OrganizationServing(c.Id, OrganizationDomain.Energy) is { } organization && World.OrganizationStaffingOf(organization.Id) > 0
                ? organization.Settings.ServeFirst : OrganizationPriority.None);
        return building => World.CommuneOf(building) is { } place && byLaw.Contains(place) ? building.Rules.HousingFirst ? 0 : 1 : Organizations.ServiceRank(
            World.CommuneOf(building) is { } communeId ? priorities.GetValueOrDefault(communeId) : OrganizationPriority.None, building);
    }

    /// <summary>Relève chaque jour la part des besoins d'énergie couverte dans les communes que sert chaque organisme.</summary>
    private void RecordEnergyCoverage()
    {
        if (World.Organizations.Count == 0)
            return;
        var serving = World.Communes.ToDictionary(c => c.Id, c => World.OrganizationServing(c.Id, OrganizationDomain.Energy));
        foreach (var (buildingId, share) in World.EnergyShares)
        {
            if (World.Structures.TryGetValue(buildingId, out var building) && World.CommuneOf(building) is { } communeId
                && serving.GetValueOrDefault(communeId) is { } organization)
                organization.RecordCoverage(share * Energy.UnitsOf(building), Energy.UnitsOf(building));
        }
    }
}
