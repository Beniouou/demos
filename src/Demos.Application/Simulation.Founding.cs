using Demos.Domain.Economy;
using Demos.Domain.Map;
using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Application;

/// <summary>Ce qu'une commune associée apporte à une fondation (décidé le 28 décembre 2026).</summary>
/// <param name="Money">Argent de sa caisse, déduit de la dotation que l'État verse.</param>
/// <param name="Materials">Matériaux de sa réserve de chantier.</param>
/// <param name="Settlers">Sans-emploi volontaires, qui arrivent quand le camp de base est fini.</param>
public sealed record FoundingPartner(string CommuneId, double Money = 0, double Materials = 0, int Settlers = 0);

/// <summary>
/// Ce qu'une commune peut apporter aujourd'hui : l'argent (part de sa caisse), les matériaux de sa réserve et ses volontaires.
/// </summary>
public sealed record FoundingPartnerLimits(double Money, double Materials, int Settlers);

/// <summary>Le partage d'une fondation : la dotation (État et communes associées), puis l'origine des matériaux et leur achat par l'État.</summary>
public sealed record FoundingPlan(double StateGrant, double PartnerMoney, double FromReserves, double FromState, double Bought, double Money, double Missing);

/// <summary>
/// La fondation d'une commune (décidé le 28 décembre 2026) : l'État fonde et paie, la dotation au poste Investissements et les
/// matériaux au poste Chantiers ; des communes peuvent s'associer, avec de l'argent, des matériaux et des habitants. Une seule
/// lecture de ce qui l'empêche (<see cref="FoundingProblem"/>) sert à la règle et à l'écran.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>D'où vient une part des matériaux du camp de base.</summary>
    private sealed record FoundingSupply(string CommuneId, string ProductId, double FromReserve, double FromState, double Bought, double Money);

    /// <summary>Fonder une commune dégrade la terre : la légitimité se paie toujours en productivisme (décidé le 23 novembre 2026).</summary>
    public static readonly Orientation FoundingPole = new(IdeologicalAxis.Production, Pole.A);

    /// <summary>Les habitants promis sont arrivés dans une commune neuve, dont le camp de base vient de finir.</summary>
    public event Action<string, IReadOnlyList<SettlerArrival>>? SettlersArrived;

    private string NationId => World.Structures.Values.Single(s => s.IsNational).Id;

    /// <summary>
    /// Ce que coûte en légitimité PO la fondation d'une commune : le coût de base, selon la taille de la nation et le
    /// défrichement que votent les lois de l'État.
    /// </summary>
    public double FoundingLegitimacyCost =>
        Balance.Current.BaseCampLegitimacyCost * NationCostScale * World.LawBook.FoundingCostFactor(NationId);

    /// <summary>
    /// Vrai si les lois qui couvrent cette commune autorisent l'expansion (brique « Extension ») ; pour fonder, ce sont celles
    /// de l'État qui comptent.
    /// </summary>
    public bool AllowsExtension(string communeId) => World.LawBook.AllowsExtension(communeId);

    /// <summary>Ce que cette commune peut apporter aujourd'hui à une fondation, avec cette charte.</summary>
    public FoundingPartnerLimits FoundingLimitsOf(string communeId, Orientation charter)
    {
        var camp = World.BuildingTypes[BaseCampTypeId];
        var materials = camp.Construction?.Materials.Sum(m => Math.Min(m.Quantity, World.ConstructionReserveOf(communeId).QuantityOf(m.ProductId))) ?? 0;
        return new FoundingPartnerLimits(
            Math.Min(FoundingGrantOf(camp), Math.Max(0, World.CommuneFundBalanceOf(communeId)) * Math.Clamp(Balance.Current.FoundingPartnerMaxShare, 0, 1)),
            materials,
            Settlement.VolunteersFor(SampleCamp(camp), World.Structures, World.Classes, communeId, charter));
    }

    /// <summary>Le plus grand nombre d'habitants que des communes associées peuvent envoyer ensemble.</summary>
    public int FoundingMaxSettlers => Settlement.MaxSettlersOf(SampleCamp(World.BuildingTypes[BaseCampTypeId]));

    private Structure SampleCamp(BuildingType camp) => camp.Build(BaseCampTypeId, NationId);

    /// <summary>
    /// Ce qui empêche de fonder une commune, et comment y remédier, ou null si c'est permis. Dans l'ordre : loi d'extension de
    /// l'État, légitimité PO, apports des communes associées, dotation (trésor, puis poste Investissements), matériaux.
    /// L'emplacement se contrôle à part (<see cref="World.CommuneSiteProblem"/>).
    /// </summary>
    public string? FoundingProblem(IReadOnlyList<FoundingPartner>? partners = null) => FoundingProblem(partners ?? [], FoundingLegitimacyCost);

    private string? FoundingProblem(IReadOnlyList<FoundingPartner> partners, double legitimacyCost)
    {
        if (World.BuildingTypes.GetValueOrDefault(BaseCampTypeId) is not { CanBeBuilt: true, Construction: { } construction } camp)
            return "le camp de base ne se construit pas";
        if (!AllowsExtension(NationId))
            return "il faut une loi d'extension votée par l'État (Lois, domaine Environnement, brique « Extension »)";
        if (World.Legitimacy[FoundingPole] is var legitimacy && legitimacy < legitimacyCost)
            return $"pas assez de légitimité {FoundingPole.Code} : il en faut {legitimacyCost:0.##}, il y en a {legitimacy:0.##}";

        var grant = FoundingGrantOf(camp);
        if (PartnersProblem(partners, construction, grant) is { } partnersProblem)
            return partnersProblem;

        var fromState = grant - partners.Sum(p => p.Money);
        if (World.Treasury.Balance + 1e-9 < fromState)
            return $"le trésor n'a pas de quoi verser la dotation : il faut {fromState:N0}, il y a {World.Treasury.Balance:N0}";
        if (World.EnvelopeOf(BudgetItem.Investment).Balance is var investment && investment + 1e-9 < fromState)
            return $"la part de l'État dans la dotation ({fromState:N0}) dépasse ce qui reste cette année au poste Investissements du budget "
                + $"({investment:N0}) ; associez des communes qui apportent de l'argent, augmentez ce poste (Économie → Budget) ou attendez le 1er janvier";

        var (supplies, missing) = PlanFoundingMaterials(construction, partners);
        if (missing > 1e-6)
            return $"il manque {missing:N0} matériaux pour le camp de base ; associez une commune qui en a dans sa réserve de chantier "
                + "ou à son marché, ou attendez que les ateliers en produisent";
        var money = supplies.Sum(s => s.Money);
        var available = Math.Min(World.EnvelopeOf(BudgetItem.Construction).Balance, World.Treasury.Balance - fromState);
        return money > available + 1e-9
            ? $"l'achat des matériaux coûte {money:N0}, et il reste {available:N0} au trésor et au poste Chantiers du budget, une fois la dotation versée"
            : null;
    }

    /// <summary>Qui paierait quoi pour cette fondation, sans rien dépenser (pour l'écran).</summary>
    public FoundingPlan PlanFounding(IReadOnlyList<FoundingPartner> partners)
    {
        var camp = World.BuildingTypes[BaseCampTypeId];
        var money = partners.Sum(p => p.Money);
        var (supplies, missing) = PlanFoundingMaterials(camp.Construction!, partners);
        return new FoundingPlan(Math.Max(0, FoundingGrantOf(camp) - money), money, supplies.Sum(s => s.FromReserve), supplies.Sum(s => s.FromState),
            supplies.Sum(s => s.Bought), supplies.Sum(s => s.Money), missing);
    }

    private string? PartnersProblem(IReadOnlyList<FoundingPartner> partners, ConstructionCost construction, double grant)
    {
        if (partners.Select(p => p.CommuneId).Distinct().Count() != partners.Count)
            return "une commune ne s'associe qu'une fois";
        foreach (var partner in partners)
        {
            if (!World.Structures.TryGetValue(partner.CommuneId, out var commune) || !commune.IsCommune)
                return "seule une commune peut s'associer à une fondation";
            if (partner.Money < 0 || partner.Materials < 0 || partner.Settlers < 0)
                return $"l'apport de {commune.Name} ne peut pas être négatif";
            var share = Math.Clamp(Balance.Current.FoundingPartnerMaxShare, 0, 1);
            var fund = Math.Max(0, World.CommuneFundBalanceOf(partner.CommuneId));
            if (partner.Money > fund * share + 1e-6)
                return $"{commune.Name} peut apporter au plus {fund * share:N0} ({share:P0} de sa caisse)";
            var reserve = construction.Materials.Sum(m => World.ConstructionReserveOf(partner.CommuneId).QuantityOf(m.ProductId));
            if (partner.Materials > reserve + 1e-6)
                return $"{commune.Name} n'a que {reserve:N0} matériaux dans sa réserve de chantier";
        }
        if (partners.Sum(p => p.Money) > grant + 1e-6)
            return $"les communes associées apportent plus que la dotation ({grant:N0})";
        return partners.Sum(p => p.Settlers) > FoundingMaxSettlers
            ? $"le camp de base n'accueille que {FoundingMaxSettlers:N0} habitants" : null;
    }

    /// <summary>
    /// D'où viennent les matériaux du camp : les réserves données par les communes associées, le stock de l'État dans toutes les
    /// communes, puis des achats, au moins cher d'abord, aux marchés des communes qui échangent (un bâtiment de logistique) ou
    /// qui sont associées. Rien n'est dépensé ici.
    /// </summary>
    private (List<FoundingSupply> Supplies, double Missing) PlanFoundingMaterials(ConstructionCost construction, IReadOnlyList<FoundingPartner> partners)
    {
        var supplies = new List<FoundingSupply>();
        var given = partners.ToDictionary(p => p.CommuneId, p => p.Materials);
        var communes = World.Communes.Select(c => c.Id).ToList();
        var missingInAll = 0.0;
        foreach (var (productId, quantity) in construction.Materials)
        {
            var missing = quantity;
            foreach (var partner in partners)
            {
                var taken = Math.Min(missing, Math.Min(given[partner.CommuneId], World.ConstructionReserveOf(partner.CommuneId).QuantityOf(productId)));
                if (taken <= 0)
                    continue;
                given[partner.CommuneId] -= taken;
                missing -= taken;
                supplies.Add(new FoundingSupply(partner.CommuneId, productId, taken, 0, 0, 0));
            }

            foreach (var communeId in communes)
            {
                var taken = Math.Min(missing, World.MarketOf(communeId).QuantityOf(productId, Market.StateSellerId(communeId)));
                if (taken <= 0)
                    continue;
                missing -= taken;
                supplies.Add(new FoundingSupply(communeId, productId, 0, taken, 0, 0));
            }

            foreach (var communeId in communes
                .Where(id => given.ContainsKey(id) || World.HasLogisticsBuilding(id))
                .OrderBy(id => World.MarketOf(id).PriceOf(productId)))
            {
                var market = World.MarketOf(communeId);
                var bought = Math.Min(missing, market.QuantityForSale(productId, Market.StateSellerId(communeId)));
                if (bought <= 0)
                    continue;
                missing -= bought;
                supplies.Add(new FoundingSupply(communeId, productId, 0, 0, bought, market.CostOf(productId, bought)));
            }
            missingInAll += missing;
        }
        return (supplies, missingInAll);
    }

    /// <summary>
    /// Action du joueur : bâtir un camp de base, qui fonde une nouvelle commune rattachée à l'État. L'État paie la légitimité PO
    /// (fonder dégrade la terre), la dotation versée à la caisse de la commune neuve, moins l'argent des communes associées, et
    /// les matériaux qu'elles ne donnent pas. Il faut une loi d'extension de l'État. La commune est fondée tout de suite ; son
    /// camp de base est en chantier, et les habitants promis arrivent à sa fin. Elle reçoit sa réserve de chantier de fondation.
    /// La charte, choisie à part, attire les classes du même pôle et repousse celles du pôle opposé. Une position sur la carte
    /// doit être permise (<see cref="World.CommuneSiteProblem"/>).
    /// Renvoie la nouvelle commune, ou null, sans rien dépenser, si c'est impossible.
    /// </summary>
    /// <param name="legitimacyCost">Un autre coût en légitimité que celui des règles (simulations et essais).</param>
    public Structure? TryFoundCommune(string name, Orientation charter, IReadOnlyList<FoundingPartner>? partners = null,
        Point2D? position = null, double? legitimacyCost = null)
    {
        partners ??= [];
        var cost = legitimacyCost ?? FoundingLegitimacyCost;
        var number = World.Communes.Count() + 1;
        var commune = new Structure($"commune-{number}", name, StructureKind.PoliticalEntity, NationId);
        if (World.IsIdTaken(commune.Id)
            || (position is { } site && World.CommuneSiteProblem(site) is not null)
            || FoundingProblem(partners, cost) is not null)
            return null;

        var campType = World.BuildingTypes[BaseCampTypeId];
        var construction = campType.Construction!;
        var camp = campType.Build($"camp-de-base-{number}", commune.Id, name: $"{campType.Name} ({name})");
        var grant = FoundingGrantOf(campType);
        var (supplies, _) = PlanFoundingMaterials(construction, partners);

        foreach (var partner in partners.Where(p => p.Money > 0))
            World.CommuneFundOf(partner.CommuneId).TrySpend(partner.Money);
        World.EnvelopeOf(BudgetItem.Investment).TrySpend(grant - partners.Sum(p => p.Money));
        World.EnvelopeOf(BudgetItem.Construction).TrySpend(supplies.Sum(s => s.Money));
        foreach (var supply in supplies)
        {
            var market = World.MarketOf(supply.CommuneId);
            var state = Market.StateSellerId(supply.CommuneId);
            World.ConstructionReserveOf(supply.CommuneId).TryRemove(supply.ProductId, supply.FromReserve);
            market.TryWithdraw(supply.ProductId, supply.FromState, state);
            BuyForWorks(market, supply.ProductId, supply.Bought, state, Market.CommuneSellerId(supply.CommuneId));
        }

        World.Legitimacy.TrySpend(FoundingPole, cost, LegitimacySpendingKind.Founding, commune.Id);
        World.CommuneFundOf(commune.Id).Deposit(grant);
        World.AddStructure(commune);
        if (position.HasValue)
            World.SetCommunePosition(commune.Id, position.Value);
        World.AddConstructionSite(new ConstructionSite(camp, construction.Days));
        GiveFoundingMaterials(commune.Id);
        World.SetCharter(commune.Id, charter);
        var pledges = partners.Where(p => p.Settlers > 0).Select(p => new SettlerPledge(p.CommuneId, p.Settlers)).ToList();
        if (pledges.Count > 0)
            World.PledgedSettlers[commune.Id] = pledges;
        NotePromiseAct(EngagementAct.Founding, $"fondation de {name}");
        return commune;
    }

    /// <summary>Le camp de base d'une commune neuve est fini : les habitants promis par les communes associées arrivent.</summary>
    private void WelcomeSettlers(Structure building)
    {
        if (building.TypeId != BaseCampTypeId || building.ParentId is not { } communeId
            || !World.PledgedSettlers.Remove(communeId, out var pledges) || World.CharterOf(communeId) is not { } charter)
            return;
        var (arrivals, created) = Settlement.Settle(building, communeId, charter, pledges, World.Structures, World.Classes);
        foreach (var group in created)
            World.AddClass(group);
        SettlersArrived?.Invoke(communeId, arrivals);
    }
}
