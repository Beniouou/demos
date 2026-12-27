using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Shared;

namespace Demos.Application;

/// <summary>
/// Les lois du domaine « Énergie » (décidé le 27 décembre 2026) : ce qu'un brouillon changerait aux besoins, et le refus des lois
/// qui ne laisseraient aucun combustible à un bâtiment. Leurs effets sont dans <see cref="AppliedLaws"/> et <see cref="Energy"/>.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>La loi qui interdit ce combustible pour le chauffage de ce bâtiment, ou null.</summary>
    internal Law? LawForbiddingFuel(string fuelId, Structure building)
    {
        var book = World.LawBook;
        return book.ForbidsHeating(fuelId, building) ? DecidingLawFor(book, Bricks.HeatingWith(fuelId), building) : null;
    }

    internal static Law? DecidingLawFor(LawBook book, string brickId, Structure building) =>
        book.DecidingLaw(brickId, building.Id, subject => book.Targets(subject, building));

    /// <summary>Les lois une fois ces changements en vigueur, dans l'ordre où ils sont votés.</summary>
    private LawBook LawsAfter(IEnumerable<LawDraft> changes)
    {
        var laws = World.Laws.ToList();
        foreach (var draft in changes)
        {
            var index = laws.FindIndex(l => l.Id == draft.Law.Id);
            if (draft.Kind == LawChangeKind.Enact)
                laws.Add(draft.Law);
            else if (index >= 0 && draft.Kind == LawChangeKind.Amend)
                laws[index] = draft.Law;
            else if (index >= 0)
                laws.RemoveAt(index);
        }

        return World.LawBookWith(laws);
    }

    /// <summary>Vrai si ce changement, avec ceux déjà votés, interdit tous les combustibles à un bâtiment qui en avait encore un.</summary>
    private bool LeavesNoFuel(LawDraft draft)
    {
        var voted = World.LawCommission.Voted.Select(v => v.Draft).ToList();
        var (before, after) = (LawsAfter(voted), LawsAfter(voted.Append(draft)));
        static bool Blocked(LawBook book, Structure building) => Energy.HeatingFuels.All(f => book.ForbidsHeating(f, building));
        return World.Structures.Values.Any(b => b.Kind == StructureKind.Building && Blocked(after, b) && !Blocked(before, b));
    }

    /// <summary>
    /// Ajoute aux besoins le combustible de secours : quand les bâtiments d'une commune ne peuvent pas produire, même au complet,
    /// tout le combustible qu'une loi préfère, le combustible à éviter couvre le reste du chauffage de ses clients. Sans cela, on
    /// fermerait la mine, ou on vendrait ailleurs le charbon dont ils ont encore besoin. Les stocks et les achats aux autres communes ne
    /// sont pas comptés, par prudence. Sans loi de ce genre, rien ne change.
    /// </summary>
    private Dictionary<string, Dictionary<string, double>> AddBackupHeating(Dictionary<string, Dictionary<string, double>> demand,
        IReadOnlyDictionary<string, Structure> structures, Season season)
    {
        foreach (var group in structures.Values
                     .Where(b => b.Kind == StructureKind.Building && Energy.BackupFuelOf(b) is not null && World.TierOf(b) == 1)
                     .GroupBy(b => (CommuneId: World.CommuneOf(b), Backup: Energy.BackupFuelOf(b)!, Fuel: Energy.FuelOf(b))).ToList())
        {
            if (group.Key.CommuneId is not { } communeId || !demand.TryGetValue(communeId, out var byProduct))
                continue;
            var heating = group.Sum(b => Energy.UnitsOf(b) * Energy.NeedsOf(b, 1, season, World.HeatsAllYear(b)).Where(n => n.ProductId == group.Key.Fuel).Sum(n => n.Quantity));
            var missing = Math.Clamp(byProduct.GetValueOrDefault(group.Key.Fuel) - MaxOutputOf(group.Key.Fuel, communeId), 0, heating);
            byProduct[group.Key.Backup] = byProduct.GetValueOrDefault(group.Key.Backup) + missing;
        }

        return demand;
    }

    /// <summary>Ce que les bâtiments d'une commune produisent par jour de ce combustible, tous postes ouverts et pourvus.</summary>
    private double MaxOutputOf(string productId, string communeId) => World.Structures.Values
        .Where(b => b.Kind == StructureKind.Building && b.Production?.ProductId == productId && World.CommuneOf(b) == communeId)
        .Sum(b => b.JobCapacity * OutputPerPost(b));

    /// <summary>
    /// Ce qu'un brouillon changerait à l'énergie, pour prévenir avant le vote : le combustible qu'il faudra dans chaque commune, en
    /// moyenne sur l'année et matières des ateliers comprises, face à ce que ses bâtiments peuvent produire au complet ; et ce que
    /// coûtera l'eau gratuite. Une estimation : ni les stocks ni les achats aux autres communes ne sont comptés.
    /// </summary>
    public EnergyLawImpact EnergyImpactOf(string draftId)
    {
        var draft = World.LawCommission.DraftOf(draftId);
        if (draft is null)
            return new EnergyLawImpact([], 0, false);

        var voted = World.LawCommission.Voted.Select(v => v.Draft).ToList();
        var (before, after) = (StructuresUnder(World.LawBook), StructuresUnder(LawsAfter(voted.Append(draft))));
        var (needed, needing) = (FuelNeeds(before), FuelNeeds(after));
        var fuels = new List<FuelImpact>();
        foreach (var commune in World.Communes)
            foreach (var fuel in Energy.HeatingFuels)
            {
                var (now, then) = (needed.GetValueOrDefault((commune.Id, fuel)), needing.GetValueOrDefault((commune.Id, fuel)));
                var output = MaxOutputOf(fuel, commune.Id);
                var missing = Math.Max(0, then - output);
                var covered = Math.Min(missing, FlexibleNeed(after, commune.Id, fuel));
                var missingNow = Math.Max(0, now - output);
                var uncoveredNow = missingNow - Math.Min(missingNow, FlexibleNeed(before, commune.Id, fuel));
                // De « à éviter » à « interdit », le besoin reste le même mais le secours disparaît : cela compte aussi.
                if (Math.Abs(then - now) < 0.5 && Math.Abs(missing - covered - uncoveredNow) < 0.5)
                    continue;
                fuels.Add(new FuelImpact(commune.Id, commune.Name, fuel, ProductName(fuel), now, then, output, missing, covered, uncoveredNow));
            }

        return new EnergyLawImpact(fuels, FreeWaterCost(after) - FreeWaterCost(before), LeavesNoFuel(draft));

        Dictionary<string, Structure> StructuresUnder(LawBook book) => World.Structures.Values
            .ToDictionary(s => s.Id, s => s.Kind == StructureKind.Building ? s with { Laws = book.RulesFor(s) } : s);

        // Ce qui se chauffe à ce combustible par préférence seulement prend l'autre quand il manque.
        double FlexibleNeed(IReadOnlyDictionary<string, Structure> structures, string communeId, string fuel) =>
            Enum.GetValues<Season>().Average(season => structures.Values
                .Where(b => b.Kind == StructureKind.Building && Energy.BackupFuelOf(b) is not null && Energy.FuelOf(b) == fuel
                    && World.TierOf(b) == 1 && World.CommuneOf(b) == communeId)
                .Sum(b => Energy.UnitsOf(b) * Energy.NeedsOf(b, 1, season, World.HeatsAllYear(b)).Where(n => n.ProductId == fuel).Sum(n => n.Quantity)));

        Dictionary<(string, string), double> FuelNeeds(IReadOnlyDictionary<string, Structure> structures)
        {
            var needs = new Dictionary<(string, string), double>();
            var seasons = Enum.GetValues<Season>();
            foreach (var season in seasons)
                foreach (var (communeId, byProduct) in AddBackupHeating(
                             Trade.BuildingDemand(structures, WorkersOrPosts(), World.TierOf, season, World.HeatsAllYear), structures, season))
                    foreach (var fuel in Energy.HeatingFuels)
                        needs[(communeId, fuel)] = needs.GetValueOrDefault((communeId, fuel)) + byProduct.GetValueOrDefault(fuel) / seasons.Length;
            return needs;
        }

        // Les bâtiments publics prennent d'ordinaire l'eau de leur propriétaire sans la payer : seuls les autres coûtent.
        double FreeWaterCost(IReadOnlyDictionary<string, Structure> structures) => 30 * structures.Values
            .Where(b => b.Rules.FreeWaterPayerId is not null && b.Ownership != Ownership.Public && World.TierOf(b) == 1
                && b.Production?.ProductId != Energy.Water && World.CommuneOf(b) is not null)
            .Sum(b => b.Rules.FreeWaterShare * Energy.UnitsOf(b) * Energy.WaterPerUnit * World.MarketOf(World.CommuneOf(b)!).PriceOf(Energy.Water));
    }
}

/// <summary>Ce qu'un brouillon de loi changerait à l'énergie.</summary>
/// <param name="FreeWaterMonthlyCost">Ce que l'eau gratuite coûterait de plus par mois à l'entité qui la vote.</param>
/// <param name="NoFuelLeft">Vrai si un bâtiment n'aurait plus aucun combustible permis : le vote sera refusé.</param>
public sealed record EnergyLawImpact(IReadOnlyList<FuelImpact> Fuels, double FreeWaterMonthlyCost, bool NoFuelLeft);

/// <summary>Le besoin d'un combustible dans une commune, par jour en moyenne sur l'année, avant et après une loi.</summary>
/// <param name="MaxOutput">Ce que les bâtiments de la commune en produisent par jour, tous postes ouverts et pourvus.</param>
/// <param name="Missing">Ce qu'il manquerait chaque jour (0 : la commune suffit).</param>
/// <param name="CoveredByBackup">La part de ce manque que l'autre combustible couvrirait, la loi demandant seulement d'éviter celui-ci. Le reste est un vrai manque.</param>
/// <param name="UncoveredNow">Le vrai manque d'aujourd'hui, secours déduit : la loi l'aggrave si <c>Missing - CoveredByBackup</c> le dépasse.</param>
public sealed record FuelImpact(string CommuneId, string CommuneName, string ProductId, string ProductName, double NeedNow, double NeedAfter,
    double MaxOutput, double Missing, double CoveredByBackup, double UncoveredNow);
