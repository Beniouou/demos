using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Domain.Economy;

/// <summary>Ce que la loi « Service commun » donne dans une commune : l'entité qui paie et la part distribuée, de 0 à 1.</summary>
public readonly record struct CommonServiceTerms(string PayerId, double Share);

/// <summary>
/// Le relevé d'un jour du Service commun dans une commune (statistiques ; aucune règle) : ses membres, la valeur distribuée au
/// prix du marché, ce que l'entité a payé aux SCOP et au privé, la valeur qui a manqué, et ce qui, dans ce manque, était en vente sans argent pour le payer.
/// </summary>
public sealed record CommonServiceDay(double Members, double Given, double Bought, double Lacking, double Unfunded = 0);

/// <summary>
/// Le Service commun (décidé le 27 décembre 2026) : par une loi, les travailleurs du public et les sans-emploi se partagent le
/// travail public et reçoivent des biens et des services gratuits, à la place du salaire et de l'allocation chômage. La part
/// est la même pour tous : les besoins d'un ouvrier. Les SCOP et le privé gardent les salaires et le marché.
/// Un groupe mêle des membres et des salariés, qui partagent la même richesse : ses membres sont tous ceux qui n'ont pas un
/// emploi dans une SCOP ou une entreprise privée.
/// </summary>
public static class CommonService
{
    /// <summary>Relève, après la répartition des emplois, les membres de chaque groupe.</summary>
    public static void Enroll(IReadOnlyList<SocialClass> classes, IReadOnlyDictionary<string, Structure> structures,
        Func<string, CommonServiceTerms?> termsOf)
    {
        foreach (var group in classes)
        {
            group.InCommonService = group.CommuneId is { } communeId && termsOf(communeId) is not null;
            group.CommonServiceMembers = !group.InCommonService ? 0
                : Math.Max(0, group.Population * (1 - group.Employment
                    .Where(job => structures.TryGetValue(job.Key, out var place) && place.Ownership != Ownership.Public)
                    .Sum(job => job.Value)));
            if (!group.InCommonService)
                group.HousedOutsideCommonService = null;
        }
    }

    /// <summary>
    /// Ce que les membres d'un groupe doivent recevoir aujourd'hui pour un besoin, à part entière : la consommation d'un ouvrier ;
    /// pour un besoin durable, de quoi remplacer l'usure et combler une part du manque, jusqu'à ce que possède un ouvrier.
    /// </summary>
    public static double DueTo(SocialClass group, NeedCategory need, IReadOnlyList<ProductDefinition> choices, double share)
    {
        if (group.Population <= 0 || group.CommonServiceMembers <= 0
            || !Consumption.NeedsOf(Rank.Workers).TryGetValue(need, out var perDay))
            return 0;
        if (choices.Any(p => p.IsDurable) && Consumption.PossessionOf(Rank.Workers, need) is > 0 and var possession)
        {
            var part = group.CommonServiceMembers / group.Population;
            double owned = 0, worn = 0;
            foreach (var product in choices)
            {
                var quantity = group.Possessions.QuantityOf(product.Id) * part;
                var wear = quantity * Math.Min(1, 1 / (product.UsageDays ?? 1));
                owned += quantity - wear;
                worn += wear;
            }

            var missing = Math.Max(0, group.CommonServiceMembers * possession * share - owned);
            return Math.Min(missing, worn + Math.Max(0, missing - worn) * Balance.Current.PossessionCatchUp);
        }

        return group.CommonServiceMembers * perDay * share;
    }

    /// <summary>
    /// Distribue les biens du jour dans une commune, avant les achats des habitants. Le stock public
    /// (<paramref name="freeSellers"/>) est donné ; le reste est acheté aux autres vendeurs, le moins cher d'abord, par la caisse
    /// de l'entité. La nourriture passe d'abord ; l'argent qui reste est partagé au prorata entre les autres besoins. Quand un
    /// produit manque, tous les membres sont servis au prorata.
    /// </summary>
    public static CommonServiceDay Distribute(IReadOnlyList<SocialClass> groups, IReadOnlyList<ProductDefinition> products, Market market,
        double share, IReadOnlyCollection<string> freeSellers, Treasury payer)
    {
        double given = 0, bought = 0, lacking = 0, unfunded = 0;
        var orders = new List<(List<ProductDefinition> Choices, Dictionary<SocialClass, double> Due, double Left)>();
        foreach (var need in Consumption.NeedsOf(Rank.Workers).Keys.OrderByDescending(n => n == NeedCategory.Food))
        {
            var choices = products.Where(p => p.Need == need).OrderBy(p => market.PriceOf(p.Id)).ToList();
            var due = groups.Select(g => (Group: g, Quantity: DueTo(g, need, choices, share))).Where(d => d.Quantity > 0)
                .ToDictionary(d => d.Group, d => d.Quantity);
            if (choices.Count == 0 || due.Count == 0)
                continue;

            var total = due.Values.Sum();
            var left = total;
            foreach (var product in choices)
            {
                foreach (var seller in freeSellers)
                {
                    var taken = Math.Min(left, Math.Max(0, market.QuantityOf(product.Id, seller) - market.HeldOf(product.Id, seller)));
                    if (taken <= 0 || !market.TryWithdraw(product.Id, taken, seller))
                        continue;
                    left -= taken;
                    Give(product, taken, due, total);
                }
            }

            if (need == NeedCategory.Food)
                left = Buy(choices, due, total, left, double.PositiveInfinity);
            if (need == NeedCategory.Food)
                lacking += left * CheapestOf(choices);
            else
                orders.Add((choices, due, left));
        }

        // Les autres besoins se partagent l'argent qui reste au prorata de ce qu'ils coûtent.
        var costs = orders.Select(o => CostOf(o.Choices, o.Left)).ToList();
        var funded = costs.Sum() > 0 ? Math.Min(1, Math.Max(0, payer.Balance) / costs.Sum()) : 1;
        for (var i = 0; i < orders.Count; i++)
        {
            var (choices, due, left) = orders[i];
            lacking += Buy(choices, due, due.Values.Sum(), left, costs[i] * funded) * CheapestOf(choices);
        }

        return new CommonServiceDay(groups.Sum(g => g.CommonServiceMembers), given, bought, lacking, Math.Min(unfunded, lacking));

        bool Sells(string seller) => !freeSellers.Contains(seller);

        double CheapestOf(List<ProductDefinition> choices) =>
            choices.Select(p => market.PriceOf(p.Id)).Where(p => p > 0).DefaultIfEmpty(0).Min();

        // Ce que coûterait ce qui manque, dans la limite de ce qui est en vente.
        double CostOf(List<ProductDefinition> choices, double left)
        {
            double cost = 0;
            foreach (var product in choices)
            {
                var quantity = Math.Min(left, Math.Max(0, market.QuantityForSale(product.Id, allowed: Sells)));
                cost += market.CostOf(product.Id, quantity);
                left -= quantity;
            }

            return cost;
        }

        double Buy(List<ProductDefinition> choices, Dictionary<SocialClass, double> due, double total, double left, double money)
        {
            foreach (var product in choices)
            {
                var price = market.PriceOf(product.Id);
                var quantity = Math.Min(left, Math.Max(0, market.QuantityForSale(product.Id, allowed: Sells)));
                if (price > 0)
                    quantity = Math.Min(quantity, Math.Min(money, Math.Max(0, payer.Balance)) / price);
                var cost = Math.Min(quantity * price, Math.Max(0, payer.Balance));
                if (quantity <= 0 || !market.TryBuy(product.Id, quantity, allowed: Sells))
                    continue;
                payer.TrySpend(cost);
                money -= cost;
                bought += cost;
                left -= quantity;
                Give(product, quantity, due, total);
            }

            // Ce qui reste en vente et n'a pas été acheté : l'argent a manqué, pas les produits.
            unfunded += CostOf(choices, Math.Max(0, left));
            return Math.Max(0, left);
        }

        void Give(ProductDefinition product, double quantity, Dictionary<SocialClass, double> due, double total)
        {
            var value = market.CostOf(product.Id, quantity);
            given += value;
            foreach (var (group, wanted) in due)
            {
                group.Goods.Add(product.Id, quantity * wanted / total);
                group.ReceiveIncomeInKind(value * wanted / total);
            }
        }
    }

    /// <summary>
    /// Vrai si les postes de ce bâtiment suivent les besoins : un bâtiment public du Service commun qui produit, sauf si le
    /// joueur ou un organisme a fixé ses postes. Ce qui sert aux chantiers (matériaux, pierre des routes, charrettes) n'a pas
    /// de besoin quotidien : ces bâtiments gardent la règle des invendus.
    /// </summary>
    public static bool FollowsNeeds(Structure building, IReadOnlyDictionary<string, ProductDefinition> products) =>
        building is { Kind: StructureKind.Building, Ownership: Ownership.Public, JobsSetByPlayer: false, Rules.CommonService: true }
        && building.JobCapacity > 0
        && building.Production is { QuantityPerWorker: > 0 } recipe
        && recipe.ProductId != Balance.Current.RoadMaterial && recipe.ProductId != Carts.ProductId
        && products.GetValueOrDefault(recipe.ProductId)?.Family != ProductFamily.Construction;

    /// <summary>
    /// Au changement de mois : les postes des bâtiments publics d'après les besoins, et non d'après les invendus. Les besoins sont
    /// ceux des membres et des bâtiments (matières, chauffage, eau, outils), avec le surplus choisi ; puis les matières que ces
    /// postes demandent. Un service ne se stocke pas et seul le public en rend : il compte tous les habitants.
    /// Les bâtiments d'une même entité se partagent le travail, quelle que soit leur commune.
    /// </summary>
    /// <param name="buildingDemand">Besoin quotidien des bâtiments par produit, sans les matières des bâtiments qui suivent les besoins.</param>
    /// <param name="outputFactorOf">Part de sa production normale que donne un travailleur du bâtiment (lois, énergie, outils).</param>
    public static List<Structure> PlanJobs(IReadOnlyList<Structure> buildings, IReadOnlyList<SocialClass> groups,
        IReadOnlyList<ProductDefinition> products, IReadOnlyDictionary<string, double> buildingDemand, Func<string, double> shareOf,
        double surplus, Func<Structure, double> outputFactorOf)
    {
        var byId = products.ToDictionary(p => p.Id);
        var planned = buildings.Where(b => FollowsNeeds(b, byId)).ToList();
        double PerWorker(Structure b) => b.Production!.Value.QuantityPerWorker * Math.Max(0.1, outputFactorOf(b));
        var capacity = planned.GroupBy(b => b.Production!.Value.ProductId).ToDictionary(g => g.Key, g => g.Sum(b => b.JobCapacity * PerWorker(b)));

        // Les besoins à servir, surplus compris. Un besoin que plusieurs produits publics couvrent se partage selon leur capacité.
        var wanted = buildingDemand.ToDictionary(d => d.Key, d => d.Value * (1 + surplus));
        foreach (var need in Consumption.AllNeeds)
        {
            var choices = products.Where(p => p.Need == need).ToList();
            var made = choices.Where(p => capacity.GetValueOrDefault(p.Id) > 0).ToList();
            var all = made.Sum(p => capacity[p.Id]);
            foreach (var product in made)
            {
                double due = 0;
                foreach (var group in groups)
                {
                    due += DueTo(group, need, choices, group.CommuneId is { } id ? shareOf(id) : 0);
                    if (!product.Stockable)
                        due += Math.Max(0, group.Population - group.CommonServiceMembers) * Consumption.NeedsOf(group.Rank).GetValueOrDefault(need);
                }

                wanted[product.Id] = wanted.GetValueOrDefault(product.Id) + due * (1 + surplus) * capacity[product.Id] / all;
            }
        }

        // Les matières de ce qui sera produit, étape par étape, jusqu'à ce que plus rien ne change.
        var rate = capacity.Keys.ToDictionary(p => p, _ => 0.0);
        for (var round = 0; round < 20; round++)
        {
            var total = new Dictionary<string, double>(wanted);
            foreach (var building in planned)
            {
                var recipe = building.Production!.Value;
                foreach (var material in recipe.Materials)
                    total[material.ProductId] = total.GetValueOrDefault(material.ProductId)
                        + building.JobCapacity * PerWorker(building) * rate[recipe.ProductId] * material.Quantity;
            }

            var next = capacity.ToDictionary(c => c.Key, c => Math.Min(1, total.GetValueOrDefault(c.Key) / c.Value));
            var settled = next.All(r => Math.Abs(r.Value - rate[r.Key]) < 1e-9);
            rate = next;
            if (settled)
                break;
        }

        return planned
            .Select(b => b with { Jobs = (int)Math.Ceiling(b.JobCapacity * rate[b.Production!.Value.ProductId] - 1e-6), Capacity = b.JobCapacity })
            .Where(b => b.Jobs != buildings.First(o => o.Id == b.Id).Jobs)
            .ToList();
    }
}
