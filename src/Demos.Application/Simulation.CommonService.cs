using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Shared;

namespace Demos.Application;

/// <summary>Le Service commun dans la journée et dans le mois (décidé le 27 décembre 2026 ; règles dans <see cref="CommonService"/>).</summary>
public sealed partial class Simulation
{
    private CommonServiceDay DistributeCommonService(string communeId, CommonServiceTerms terms)
    {
        var communal = World.Structures.TryGetValue(terms.PayerId, out var payer) && payer.IsCommune;
        // Le stock public est donné : celui de la commune, et celui de l'État si c'est lui (ou une préfecture) qui a voté la loi.
        string[] free = communal
            ? [Market.CommuneSellerId(communeId)]
            : [Market.CommuneSellerId(communeId), Market.StateSellerId(communeId)];
        // La commune paie d'abord : c'est elle qui économise les salaires. Le trésor complète si l'État a voté la loi.
        var purse = communal ? World.CommuneFundOf(terms.PayerId)
            : new SharedPurse(World.CommuneFundOf(communeId), World.Treasury.Under(TreasuryFlow.CommonService));
        return CommonService.Distribute(World.Classes.Where(c => c.CommuneId == communeId).ToList(), World.Products, World.MarketOf(communeId),
            terms.Share, free, purse);
    }

    /// <summary>Les bâtiments dont les postes suivent les besoins, ou null si aucune commune n'a le Service commun.</summary>
    private Func<Structure, bool>? FollowsNeeds()
    {
        var laws = World.LawBook;
        if (World.Communes.All(c => laws.CommonServiceOf(c.Id) is null))
            return null;
        // Une loi votée le mois dernier vient d'entrer en vigueur : les bâtiments doivent déjà la connaître.
        World.ApplyLaws(laws);
        var products = World.Products.ToDictionary(p => p.Id);
        return building => CommonService.FollowsNeeds(building, products);
    }

    /// <summary>Au 1er du mois : les postes publics de chaque entité qui a voté la loi, d'après les besoins de ses communes.</summary>
    private void PlanCommonServiceJobs()
    {
        var laws = World.LawBook;
        var served = World.Communes.Select(c => (c.Id, Terms: laws.CommonServiceOf(c.Id))).Where(c => c.Terms is not null)
            .GroupBy(c => c.Terms!.Value.PayerId, c => (c.Id, c.Terms!.Value.Share)).ToList();
        if (served.Count == 0)
            return;

        var products = World.Products.ToDictionary(p => p.Id);
        CommonService.Enroll(World.Classes, World.Structures, laws.CommonServiceOf);
        // Sans les travailleurs des bâtiments planifiés : leurs matières suivent les postes calculés.
        var workers = World.Workers.Where(w => World.Structures.TryGetValue(w.Key, out var b) && !CommonService.FollowsNeeds(b, products))
            .ToDictionary(w => w.Key, w => w.Value);
        // Le besoin des bâtiments en cette saison, au moins celui d'une année moyenne : l'été prépare l'hiver.
        var seasons = Enum.GetValues<Season>().ToDictionary(s => s, s => Trade.BuildingDemand(World.Structures, workers, World.TierOf, s,
            World.HeatsAllYear, World.ToolsOf, World.Products.FirstOrDefault(p => p.Id == Tools.ProductId)?.UsageDays));

        foreach (var entity in served)
        {
            var shares = entity.ToDictionary(c => c.Id, c => c.Share);
            Dictionary<string, double> DemandIn(Season season) => seasons[season].Where(c => shares.ContainsKey(c.Key)).SelectMany(c => c.Value)
                .GroupBy(d => d.Key, d => d.Value).ToDictionary(g => g.Key, g => g.Sum());
            var bySeason = seasons.Keys.ToDictionary(s => s, DemandIn);
            var demand = bySeason.Values.SelectMany(d => d.Keys).Distinct().ToDictionary(p => p,
                p => Math.Max(bySeason[Clock.Season].GetValueOrDefault(p), bySeason.Values.Average(d => d.GetValueOrDefault(p))));

            var buildings = World.Structures.Values.Where(b => World.CommuneOf(b) is { } id && shares.ContainsKey(id)).ToList();
            var groups = World.Classes.Where(c => c.CommuneId is { } id && shares.ContainsKey(id)).ToList();
            foreach (var building in CommonService.PlanJobs(buildings, groups, World.Products, demand, id => shares.GetValueOrDefault(id),
                         World.CommonServiceSurplusOf(entity.Key),
                         b => b.Rules.ProductionFactor * World.EnergyEffectOf(b) * World.PublicEfficiencyOf(b) * WorkEffectOf(b)))
                World.UpdateStructure(building);
        }
    }
}
