using Demos.Domain.Politics;
using Demos.Domain.Population;
using Demos.Domain.Shared;

namespace Demos.Domain.Economy;

/// <summary>
/// Énergie des bâtiments, selon leur niveau technique (leur « liste ») : les bâtiments de la liste 1 ont besoin de
/// chauffage (bois ou charbon, au choix de chaque bâtiment) et d'eau ; ceux de la liste 2 auront besoin d'électricité, et
/// ceux de la liste 3 d'internet (à écrire). Ce sont les bâtiments qui consomment, pas les habitants : un logement se
/// chauffe pour ses occupants, et son propriétaire paie. Chaque jour, après la production, chaque bâtiment prend son
/// énergie dans le stockage de sa commune, comme ses matières (voir <see cref="Supply"/>). Quand elle manque, il
/// tourne moins, jusqu'à la moitié sans aucune énergie : un atelier produit moins le lendemain, un logement ou une
/// école n'offre qu'une partie de ses places.
/// </summary>
public static class Energy
{
    /// <summary>Bois ou charbon par emploi ou par place, et par jour, au printemps et en automne (réglage : 0,01).</summary>
    public static double HeatingPerUnit => Balance.Current.HeatingPerUnit;

    /// <summary>Eau par emploi ou par place, et par jour (réglage : 0,1).</summary>
    public static double WaterPerUnit => Balance.Current.WaterPerUnit;

    /// <summary>
    /// Sans énergie, un bâtiment tourne à moitié (réglage : 0,5 ; on travaille au froid, on porte l'eau) ; il ne
    /// s'arrête jamais tout à fait, ce qui évite qu'un puits et une mine qui ont besoin l'un de l'autre se bloquent.
    /// </summary>
    public static double OutputWithoutEnergy => Balance.Current.OutputWithoutEnergy;

    /// <summary>Effet de l'énergie couverte sur un bâtiment : de la moitié (rien) à tout (tous ses besoins couverts).</summary>
    public static double EffectOf(double coveredShare) => OutputWithoutEnergy + (1 - OutputWithoutEnergy) * coveredShare;

    /// <summary>
    /// Chaque bâtiment garde une réserve de combustible pour 120 jours de chauffage normal (réglage). Il puise
    /// dedans d'abord, et la remplit dès qu'il le peut, même en été : sa consommation d'hiver est lissée sur l'année.
    /// </summary>
    public static double FuelReserveDays => Balance.Current.FuelReserveDays;

    /// <summary>Taille de la réserve de combustible d'un bâtiment.</summary>
    public static double FuelReserveOf(Structure building) => UnitsOf(building) * HeatingPerUnit * FuelReserveDays;

    public const string Water = "eau";

    public const string DefaultHeating = "bois";

    /// <summary>Les combustibles possibles pour le chauffage, au début de la partie.</summary>
    public static readonly IReadOnlyList<string> HeatingFuels = ["bois", "charbon"];

    /// <summary>
    /// Le combustible qu'un bâtiment utilise : celui qu'on lui a choisi, ou l'autre quand une loi l'interdit ou demande de
    /// l'éviter (voir <see cref="BackupFuelOf"/>). Le choix reste : la loi abrogée, il y revient.
    /// </summary>
    public static string FuelOf(Structure building)
    {
        var chosen = building.HeatingProductId ?? DefaultHeating;
        return building.Rules.BannedFuel == chosen || building.Rules.AvoidedFuel == chosen ? HeatingFuels.First(f => f != chosen) : chosen;
    }

    /// <summary>Le combustible de secours : celui qu'une loi demande d'éviter, pris seulement quand l'autre manque ; null sans cette loi.</summary>
    public static string? BackupFuelOf(Structure building) => building.Rules.AvoidedFuel;

    /// <summary>Chauffage de la saison par rapport au chauffage normal (réglages : × 2 en hiver, × 0,5 en été).</summary>
    public static double HeatingFactor(Season season) => Balance.Current.HeatingBySeason.GetValueOrDefault(season, 1);

    /// <summary>Ce qui consomme de l'énergie dans un bâtiment : ses emplois de production et ses places.</summary>
    public static double UnitsOf(Structure building) => building.Jobs + building.HousingPlaces + building.SchoolPlaces;

    /// <summary>L'énergie dont un bâtiment a besoin par emploi ou par place, un jour de cette saison.</summary>
    /// <remarks>Un bâtiment à chauffage constant (la forge) chauffe autant toute l'année, quelle que soit la saison.</remarks>
    public static IReadOnlyList<RecipeInput> NeedsOf(Structure building, int tier, Season season, bool constantHeating = false)
    {
        if (tier != 1)
            return [];

        var needs = new List<RecipeInput>();
        var heating = HeatingPerUnit * (constantHeating ? 1 : HeatingFactor(season));
        if (heating > 0)
            needs.Add(new RecipeInput(FuelOf(building), heating));

        // Un puits ou un château d'eau ne s'achète pas son eau.
        if (building.Production?.ProductId != Water)
            needs.Add(new RecipeInput(Water, WaterPerUnit));

        return needs;
    }

    /// <summary>
    /// Approvisionne chaque bâtiment en énergie et renvoie, pour chacun, la part de ses besoins couverte (entre 0 et 1).
    /// </summary>
    public static Dictionary<string, double> RunDaily(
        IReadOnlyDictionary<string, Structure> structures,
        Func<Structure, int> tierOf,
        Season season,
        Func<string, Market> marketOf,
        Treasury treasury,
        Func<string, Treasury>? communeFundOf,
        Func<Structure, Treasury>? companyFundOf,
        IReadOnlyDictionary<string, SocialClass> classesById,
        Func<Structure, Inventory>? fuelStockOf = null,
        Func<Structure, bool>? constantHeatingOf = null,
        Func<Structure, int>? serviceRankOf = null,
        Func<string, Treasury>? lawFundOf = null,
        Action<string, double>? freeWaterPaid = null,
        Action<string, double>? backupUsed = null)
    {
        var shares = new Dictionary<string, double>();
        // Qui se sert d'abord quand l'énergie manque : l'ordre des bâtiments, sauf priorité fixée par une loi ou à un organisme.
        var buildings = structures.Values.Where(s => s.Kind == StructureKind.Building);
        foreach (var building in serviceRankOf is null ? buildings : buildings.OrderBy(serviceRankOf))
        {
            var units = UnitsOf(building);
            var tier = tierOf(building);
            if (units <= 0 || tier != 1)
                continue;

            var needs = NeedsOf(building, tier, season, constantHeatingOf?.Invoke(building) ?? false).ToList();

            var communeId = Communes.CommuneOf(building, structures) ?? "";
            var market = marketOf(communeId);
            var communeFund = communeFundOf?.Invoke(communeId);
            var fuel = FuelOf(building);
            var stock = fuelStockOf?.Invoke(building);
            // Un bâtiment public paie son combustible au prix du marché, même celui de sa commune ou de l'État : l'argent revient à
            // qui l'a produit (décidé le 27 décembre 2026). L'eau de son propriétaire reste sans paiement.
            Func<string, bool>? paysOwn = building.Ownership == Ownership.Public ? HeatingFuels.Contains : null;

            // Un combustible à éviter (loi) : l'autre d'abord, au marché puis dans la réserve ; celui-ci pour ce qui manque encore.
            var backup = BackupFuelOf(building);
            if (backup is not null && needs.FirstOrDefault(n => n.ProductId == fuel).Quantity * units is > 0 and var heating)
            {
                var available = market.QuantityOf(fuel) + (stock?.QuantityOf(fuel) ?? 0);
                var missingHeat = Math.Max(0, heating - available);
                backupUsed?.Invoke(building.Id, missingHeat / heating);
                if (missingHeat > 0)
                    needs = [.. needs.Select(n => n.ProductId == fuel ? n with { Quantity = (heating - missingHeat) / units } : n),
                        new RecipeInput(backup, missingHeat / units)];
            }

            // Le chauffage du jour vient d'abord de la réserve du bâtiment.
            if (stock is not null)
            {
                needs = needs.Select(need =>
                {
                    if (need.ProductId != fuel && need.ProductId != backup)
                        return need;

                    var fromStock = Math.Min(stock.QuantityOf(need.ProductId), need.Quantity * units);
                    stock.TryRemove(need.ProductId, fromStock);
                    return need with { Quantity = need.Quantity - fromStock / units };
                }).ToList();
            }

            // L'eau gratuite (loi, décidé le 27 décembre 2026) : l'entité qui l'a votée paie, tant que sa caisse le peut. Un
            // bâtiment que la caisse de cette entité paie déjà n'y change rien.
            var sponsorId = building.Rules.FreeWaterPayerId;
            var sponsor = sponsorId is null || building.Ownership == Ownership.Public && building.OrganizationId is null && sponsorId == communeId
                ? null : lawFundOf?.Invoke(sponsorId);
            var before = sponsor?.Balance ?? 0;
            shares[building.Id] = needs.Count == 0 ? 1 : Supply.Acquire(
                building, new Production("", 1, needs), units, market, communeId, treasury, communeFund, companyFundOf, classesById,
                sponsored: sponsor is null ? null : (Water, sponsor, building.Rules.FreeWaterShare), paysOwn: paysOwn);
            if (sponsor is not null && before > sponsor.Balance)
                freeWaterPaid?.Invoke(sponsorId!, before - sponsor.Balance);

            // Puis il remplit sa réserve, s'il trouve du combustible et l'argent pour l'acheter ; avec le secours s'il le faut.
            if (stock is null)
                continue;
            foreach (var kind in backup is null ? [fuel] : new[] { fuel, backup })
            {
                var missing = FuelReserveOf(building) - stock.QuantityOf(fuel) - (backup is null ? 0 : stock.QuantityOf(backup));
                if (missing <= 0)
                    break;
                var refill = new Production("", 1, [new RecipeInput(kind, missing)]);
                var bought = Supply.Acquire(building, refill, 1, market, communeId, treasury, communeFund, companyFundOf, classesById, paysOwn: paysOwn);
                stock.Add(kind, missing * bought);
            }
        }

        return shares;
    }
}
