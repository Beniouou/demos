using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Application;

/// <summary>
/// Ce qu'un organisme de l'éducation décide seul, une fois par mois (décidé le 27 décembre 2026) : les postes de ses écoles et
/// universités, selon le nombre de membres que son objectif veut faire monter de rang chaque année, leur combustible, et la construction d'une école
/// dans une commune qui n'en a pas. Sa direction, sa caisse et son budget suivent les règles communes aux organismes.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Marge au-dessus des élèves visés, pour l'énergie qui manque et la population qui grandit (proposition).</summary>
    private const double SchoolMargin = 0.1;

    /// <summary>Ce que le budget proposé ajoute aux salaires : énergie, outils, et population qui grandit d'année en année (proposition).</summary>
    private const double SchoolOtherCosts = 0.2;

    /// <summary>« Suivre les emplois » : la part de la limite annuelle toujours formée, même sans emploi libre (proposition).</summary>
    private const double SchoolFloor = 0.25;

    private void DecideEducation(Organization organization)
    {
        var objective = Organizations.ObjectiveIn(organization.Domain, organization.Settings.Objective, World.Promise is not null);
        ChooseFuels(organization);
        ConstructSchools(organization, objective);
        var first = organization.Settings.ServeFirst;
        var schools = World.BuildingsOfOrganization(organization.Id).ToList();
        // La marge n'est pas un besoin : son absence ne se signale pas.
        var minimums = SchoolPostsNeeded(objective, schools, 0).ToDictionary(n => n.Building.Id, n => n.Posts);
        var wishes = SchoolPostsNeeded(objective, schools).Select(need =>
        {
            var (building, needed, reason) = need;
            // Il ferme peu à peu, et pas pour un petit écart ; il ouvre tout de suite ce qui manque.
            var posts = Math.Max(needed, building.Jobs - (int)Math.Ceiling(building.JobCapacity * MaxClosedPerMonth));
            if (posts < building.Jobs && building.Jobs - posts < SmallChange * building.JobCapacity)
                posts = building.Jobs;
            return new PostWish(building, posts, Math.Min(posts, minimums[building.Id]), reason);
        }).ToList();
        // Sans priorité, un seul groupe : l'école et l'université se partagent la caisse.
        OpenPosts(organization, wishes
            .GroupBy(w => first == OrganizationPriority.None || (w.Building.SchoolLevel == EducationLevel.Basic) == (first == OrganizationPriority.BasicSchools))
            .OrderByDescending(g => g.Key).Select(g => g.ToList()), "sa caisse ne permet pas de garder les autres");
    }

    /// <summary>Les habitants d'une commune que ce niveau d'éducation accueille.</summary>
    private double StudentsIn(string communeId, EducationLevel level) =>
        World.Classes.Where(c => c.Rank == Education.StudentsOf(level)).Sum(c => c.MembersLivingIn(communeId));

    /// <summary>
    /// Les membres à faire monter de rang par an dans une commune. La limite est la part qui peut monter chaque année ; « Suivre les
    /// emplois » vise les emplois du rang au-dessus que ses membres n'occupent pas, entre un quart de cette limite et la limite.
    /// </summary>
    private (double Wanted, double Limit, double FreeJobs) PromotionsWanted(string communeId, EducationLevel level, OrganizationObjective objective)
    {
        var limit = StudentsIn(communeId, level) * ClassTransitions.MaxYearlyPromotionShare;
        if (objective != OrganizationObjective.FreeJobs)
            return (limit, limit, 0);
        var above = Education.StudentsOf(level) + 1;
        var free = World.Structures.Values.Where(s => s.Jobs > 0 && World.CommuneOf(s) == communeId).Sum(s => Staffing.JobsOf(s, above))
            - World.Classes.Where(c => c.Rank == above).Sum(c => c.MembersLivingIn(communeId));
        return (Math.Clamp(free, limit * SchoolFloor, limit), limit, Math.Max(0, free));
    }

    /// <summary>Les établissements d'une commune, tous propriétaires confondus.</summary>
    private IEnumerable<Structure> SchoolsIn(string communeId, EducationLevel level) =>
        World.Structures.Values.Where(b => b.Kind == StructureKind.Building && b.SchoolPlaces > 0 && b.SchoolLevel == level && World.CommuneOf(b) == communeId);

    /// <summary>Les points qu'un établissement rapporte par jour quand tous ses postes sont pourvus et toutes ses places prises.</summary>
    private double FullPointsOf(Structure school) => school.SchoolPlaces * school.PointsPerPupil * World.EnergyEffectOf(school);

    /// <summary>
    /// Les postes qu'il faut à ces établissements pour l'objectif, avec la raison, pour le journal. Ceux qui forment au moindre
    /// salaire ouvrent d'abord ; ce que forment les autres établissements de la commune est déduit.
    /// </summary>
    private List<(Structure Building, int Posts, string Reason)> SchoolPostsNeeded(
        OrganizationObjective objective, IReadOnlyCollection<Structure> buildings, double margin = SchoolMargin)
    {
        var own = buildings.Select(b => b.Id).ToHashSet();
        var needs = new List<(Structure Building, int Posts, string Reason)>();
        foreach (var group in buildings.Where(b => b.SchoolPlaces > 0 && b.JobCapacity > 0)
                     .GroupBy(b => (CommuneId: World.CommuneOf(b)!, b.SchoolLevel)).OrderBy(g => g.Key.SchoolLevel).ThenBy(g => g.Key.CommuneId))
        {
            var (communeId, level) = group.Key;
            var others = SchoolsIn(communeId, level).Where(b => !own.Contains(b.Id)).ToList();
            if (objective == OrganizationObjective.Promise)
            {
                var pupils = StudentsIn(communeId, level);
                var places = group.Sum(b => b.SchoolPlaces * World.EnergyEffectOf(b));
                var left = pupils - others.Sum(b => b.SchoolPlaces * World.EnergyEffectOf(b) * World.SchoolStaffingOf(b));
                var use = places > 0 ? Math.Clamp(left / places, 0, 1) : 0;
                foreach (var school in group)
                    needs.Add((school, (int)Math.Ceiling(school.JobCapacity * use - 1e-9), $"toutes les places servent La Promesse, pour {pupils:N0} élèves possibles"));
                continue;
            }

            var (wanted, limit, free) = PromotionsWanted(communeId, level, objective);
            var reason = $"{wanted:N0} promotions visées par an"
                + (objective == OrganizationObjective.FreeJobs ? $" pour {free:N0} emplois libres au rang au-dessus" : $", au plus {limit:N0} possibles");
            var points = wanted * ClassTransitions.EducationPointsPerPromotion / 365 * (1 + margin)
                - others.Sum(b => FullPointsOf(b) * World.SchoolStaffingOf(b));
            foreach (var school in group.OrderBy(b => Staffing.WageBillPerJob(b) * b.JobCapacity / Math.Max(1e-9, FullPointsOf(b))).ThenBy(b => b.Id))
            {
                var full = FullPointsOf(school);
                var posts = full > 0 ? (int)Math.Ceiling(school.JobCapacity * Math.Clamp(points / full, 0, 1) - 1e-9) : 0;
                points -= full * posts / school.JobCapacity;
                needs.Add((school, posts, reason));
            }
        }

        return needs;
    }

    /// <summary>
    /// Une école dans chaque commune servie qui n'en a pas (publique, privée ou en chantier), à la taille de l'objectif, avec sa seule
    /// caisse. Ce qui l'en empêche n'est noté qu'une fois.
    /// </summary>
    private void ConstructSchools(Organization organization, OrganizationObjective objective)
    {
        foreach (var commune in World.Communes.ToList())
        {
            if (World.OrganizationServing(commune.Id, organization.Domain) != organization
                && !(commune.Id == organization.ManagerId && !World.BuildingsOfOrganization(organization.Id).Any()))
                continue;
            var (wanted, limit, _) = PromotionsWanted(commune.Id, EducationLevel.Basic, objective);
            if (limit < 1 || SchoolsIn(commune.Id, EducationLevel.Basic).Any()
                || World.ConstructionSites.Any(s => s.Building.SchoolPlaces > 0 && s.Building.SchoolLevel == EducationLevel.Basic && World.CommuneOf(s.Building) == commune.Id))
                continue;

            const string Why = "aucune école ici";
            string? problem = "l'organisme n'a pas le droit de construire";
            if (organization.Settings.CanBuild)
            {
                var pupils = objective == OrganizationObjective.Promise ? StudentsIn(commune.Id, EducationLevel.Basic)
                    : wanted * ClassTransitions.EducationPointsPerPromotion / 365 * (1 + SchoolMargin);
                problem = BuildFirstPossible(organization, commune,
                    World.BuildingTypes.Values.Where(t => t.CanBeBuilt && t.SchoolPlaces > 0 && t.SchoolLevel == EducationLevel.Basic)
                        .OrderBy(t => t.Tier).ThenBy(t => t.Id)
                        .Select(t => (t, Math.Clamp(pupils / Math.Max(1e-9, t.SchoolPlaces * t.PointsPerPupil), 0.1, 1))),
                    (type, id) => type.Build(id, commune.Id), Why);
            }

            var text = $"{commune.Name} : {Why}, {(organization.Settings.CanBuild ? "chantier impossible : " : "mais ")}{problem}";
            if (problem is not null && organization.Decisions.All(d => d.Text != text))
                Record(organization, OrganizationDecisionKind.Blocked, text);
        }
    }

    /// <summary>
    /// Une école arrive avec tout son personnel, et son organisme ne décide qu'au mois suivant : l'entité qui l'a créé complète sa
    /// caisse pour payer les salaires en place jusque-là. Rien pour un organisme sans budget, ni pour l'énergie, qui vit de ses ventes.
    /// </summary>
    private void PayStaffInPlace(Organization organization)
    {
        if (organization.Domain != OrganizationDomain.Education || organization.Settings.MonthlyBudget <= 0)
            return;
        var missing = StaffInPlaceUntilNextMonth(World.BuildingsOfOrganization(organization.Id).Append(World.Structures[organization.Id])) - organization.Fund.Balance;
        var payer = ManagerFundOf(organization);
        var amount = Math.Min(missing, Math.Max(0, payer.Balance));
        if (amount > 0 && payer.TrySpend(amount))
            organization.Fund.Deposit(amount);
    }

    /// <summary>
    /// Les salaires de ces structures à leurs postes ouverts, leur eau et leurs outils, et leur combustible de la saison (de quoi finir
    /// de remplir leur réserve compris), d'ici le premier jour du mois prochain.
    /// </summary>
    private double StaffInPlaceUntilNextMonth(IEnumerable<Structure> structures)
    {
        var days = DateTime.DaysInMonth(Clock.Today.Year, Clock.Today.Month) - Clock.Today.Day + 1;
        return structures.Sum(s => days * (1 + OtherCosts) * s.Jobs * Staffing.WageBillPerJob(s) + FuelBillOf(s, days));
    }

    /// <summary>Le combustible que ce bâtiment achètera d'ici ce nombre de jours, à la saison en cours, réserve à remplir comprise.</summary>
    private double FuelBillOf(Structure building, int days)
    {
        if (World.TierOf(building) != 1 || World.CommuneOf(building) is not { } communeId)
            return 0;
        var fuel = Energy.FuelOf(building);
        var heating = World.HeatsAllYear(building) ? 1 : Energy.HeatingFactor(Clock.Season);
        var quantity = days * Energy.UnitsOf(building) * Energy.HeatingPerUnit * heating
            + Math.Max(0, Energy.FuelReserveOf(building) - World.FuelStockOf(building).QuantityOf(fuel));
        return quantity * World.MarketOf(communeId).PriceOf(fuel);
    }

    /// <summary>
    /// Relève chaque jour, dans les communes où un organisme de l'éducation a des établissements, la part de son objectif que forment
    /// tous les établissements de la commune.
    /// </summary>
    private void RecordEducationCoverage()
    {
        foreach (var organization in World.Organizations.Values.Where(o => o.Domain == OrganizationDomain.Education))
        {
            var objective = Organizations.ObjectiveIn(organization.Domain, organization.Settings.Objective, World.Promise is not null);
            foreach (var (communeId, level) in World.BuildingsOfOrganization(organization.Id).Where(b => b.SchoolPlaces > 0)
                         .Select(b => (World.CommuneOf(b)!, b.SchoolLevel)).Distinct().ToList())
            {
                var schools = SchoolsIn(communeId, level).ToList();
                var (target, given) = objective == OrganizationObjective.Promise
                    ? (Math.Min(StudentsIn(communeId, level), schools.Sum(b => (double)b.SchoolPlaces)),
                        schools.Sum(b => b.SchoolPlaces * World.EnergyEffectOf(b) * World.SchoolStaffingOf(b)))
                    : (PromotionsWanted(communeId, level, objective).Wanted * ClassTransitions.EducationPointsPerPromotion / 365,
                        schools.Sum(b => FullPointsOf(b) * World.SchoolStaffingOf(b)));
                if (target > 0)
                    organization.RecordCoverage(Math.Min(target, given), target);
            }
        }
    }
}
