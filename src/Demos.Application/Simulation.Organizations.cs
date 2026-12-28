using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Application;

/// <summary>
/// Les organismes (décidé le 27 décembre 2026) : le joueur les crée, y met et en retire des bâtiments, fixe leur objectif,
/// leur budget et leurs règles. Ce fichier contient ces actions, leur argent et leur mois ; leurs choix sont dans
/// Simulation.Organizations.Energy.cs.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Pôle payé pour créer un organisme : collectiviste (CO).</summary>
    public static readonly Orientation OrganizationPole = NationalizationPole;

    /// <summary>Un organisme a pris une décision : pour le journal et les notifications.</summary>
    public event Action<OrganizationDecision>? OrganizationDecided;

    /// <summary>
    /// Ce qui empêche de créer un organisme de ce domaine chez cette entité, avec ces bâtiments, ou null si c'est permis.
    /// </summary>
    public string? OrganizationProblem(OrganizationDomain domain, string managerId, IReadOnlyCollection<string> buildingIds)
    {
        if (!World.Structures.TryGetValue(managerId, out var manager) || manager.Kind != StructureKind.PoliticalEntity)
            return "choisissez une commune, une préfecture ou le pays";
        if (manager.IsPrefecture && World.PrefectureSeatOf(managerId) is null)
            return "le siège de cette préfecture n'est pas encore bâti";
        if (manager.IsNational && manager.SeatId is null)
            return "le pays n'a pas de capitale où installer sa direction";
        if (World.Organizations.Values.Any(o => o.ManagerId == managerId && o.Domain == domain))
            return $"{manager.Name} a déjà un organisme de ce domaine";
        if (buildingIds.Select(id => JoinProblem(domain, managerId, id)).FirstOrDefault(p => p is not null) is { } problem)
            return problem;
        return World.Legitimacy[OrganizationPole] < Balance.Current.OrganizationLegitimacyCost
            ? $"il faut {Balance.Current.OrganizationLegitimacyCost:N0} de légitimité CO" : null;
    }

    /// <summary>
    /// Action du joueur : créer un organisme, avec ou sans bâtiments. Il coûte de la légitimité CO et reçoit tout de suite son
    /// premier mois de budget. Renvoie l'organisme, ou le problème qui l'empêche (rien n'est alors dépensé).
    /// </summary>
    public (Organization? Organization, string? Problem) TryCreateOrganization(
        OrganizationDomain domain, string managerId, string name, IReadOnlyCollection<string> buildingIds, OrganizationSettings settings)
    {
        if (string.IsNullOrWhiteSpace(name))
            return (null, "donnez un nom à l'organisme");
        if (OrganizationProblem(domain, managerId, buildingIds) is { } problem)
            return (null, problem);

        var number = 1;
        while (World.IsIdTaken($"organisme-{number}"))
            number++;
        var id = $"organisme-{number}";
        World.Legitimacy.TrySpend(OrganizationPole, Balance.Current.OrganizationLegitimacyCost, LegitimacySpendingKind.Organization, name.Trim());
        var organization = new Organization(id, managerId, domain, Cleaned(domain, settings), Clock.Today);
        World.AddOrganization(new Structure(id, name.Trim(), StructureKind.Organization, managerId, Jobs: 1, MainRank: Rank.Executives,
            Wages: new Dictionary<Rank, double> { [Rank.Executives] = Balance.Current.OrganizationDirectorWage }, OrganizationId: id), organization);
        foreach (var buildingId in buildingIds.Distinct())
            Join(organization, World.Structures[buildingId]);
        RefreshDirection(organization);
        PayOrganizationBudget(organization);
        PayStaffInPlace(organization);
        World.UpdateExtension();
        return (organization, null);
    }

    /// <summary>Ce qui empêche un bâtiment de rejoindre cet organisme, ou null si c'est permis.</summary>
    public string? JoinOrganizationProblem(string organizationId, string buildingId) =>
        World.Organizations.TryGetValue(organizationId, out var organization)
            ? JoinProblem(organization.Domain, organization.ManagerId, buildingId) : "cet organisme n'existe pas";

    private string? JoinProblem(OrganizationDomain domain, string managerId, string buildingId)
    {
        if (!World.Structures.TryGetValue(buildingId, out var building))
            return "ce bâtiment n'existe pas";
        var name = World.DisplayNameOf(building);
        if (!Organizations.Accepts(domain, building))
            return $"{name} n'est pas un bâtiment public de ce domaine";
        if (building.OrganizationId is not null)
            return $"{name} est déjà dans un organisme";
        return InTerritory(managerId, building) ? null : $"{name} n'est pas dans ce territoire";
    }

    private bool InTerritory(string managerId, Structure building) =>
        World.CommuneOf(building) is { } communeId && StructureTree.IsWithin(World.Structures[communeId], managerId, World.Structures);

    /// <summary>
    /// Action du joueur : confier un bâtiment à un organisme. Ses salaires, son énergie et ses ventes passent à la caisse de
    /// l'organisme. Renvoie le problème qui l'empêche, ou null.
    /// </summary>
    public string? AddToOrganization(string organizationId, string buildingId)
    {
        if (JoinOrganizationProblem(organizationId, buildingId) is { } problem)
            return problem;
        var organization = World.Organizations[organizationId];
        Join(organization, World.Structures[buildingId]);
        RefreshDirection(organization);
        PayStaffInPlace(organization);
        World.UpdateExtension();
        return null;
    }

    /// <summary>Action du joueur : reprendre un bâtiment, qui revient à la caisse de son propriétaire. Faux s'il n'est dans aucun organisme.</summary>
    public bool RemoveFromOrganization(string buildingId)
    {
        if (!World.Structures.TryGetValue(buildingId, out var building) || building.Kind != StructureKind.Building
            || building.OrganizationId is not { } organizationId)
            return false;
        World.Organizations.TryGetValue(organizationId, out var organization);
        World.UpdateStructure(building with { OrganizationId = null, JobsSetByPlayer = organization?.HandSetBefore.Remove(buildingId) == true });
        if (organization is not null)
            RefreshDirection(organization);
        World.UpdateExtension();
        return true;
    }

    /// <summary>Action du joueur : changer l'objectif, le budget et les règles d'un organisme. Gratuit ; le budget compte dès le mois suivant.</summary>
    public bool SetOrganizationSettings(string organizationId, OrganizationSettings settings)
    {
        if (!World.Organizations.TryGetValue(organizationId, out var organization))
            return false;
        organization.Settings = Cleaned(organization.Domain, settings);
        return true;
    }

    /// <summary>
    /// Action du joueur : dissoudre un organisme. Ses bâtiments reviennent à leur propriétaire, et ce qui reste dans sa caisse
    /// à l'entité qui l'avait créé.
    /// </summary>
    public bool DissolveOrganization(string organizationId)
    {
        if (!World.Organizations.TryGetValue(organizationId, out var organization))
            return false;
        foreach (var building in World.BuildingsOfOrganization(organizationId).ToList())
            World.UpdateStructure(building with { OrganizationId = null, JobsSetByPlayer = organization.HandSetBefore.Contains(building.Id) });
        ManagerFundOf(organization).Deposit(organization.Fund.GiveBack(organization.Fund.Balance));
        World.RemoveOrganization(organizationId);
        World.UpdateExtension();
        return true;
    }

    private OrganizationSettings Cleaned(OrganizationDomain domain, OrganizationSettings settings) => settings with
    {
        MonthlyBudget = Math.Max(0, settings.MonthlyBudget),
        Objective = Organizations.ObjectiveIn(domain, settings.Objective, World.Promise is not null),
        ServeFirst = Organizations.PrioritiesFor(domain).Contains(settings.ServeFirst) ? settings.ServeFirst : OrganizationPriority.None,
        ChoosesFuels = settings.ChoosesFuels && domain == OrganizationDomain.Energy,
        Heating = domain == OrganizationDomain.Energy || !Enum.IsDefined(settings.Heating) ? OrganizationHeating.Cheapest : settings.Heating,
    };

    private void Join(Organization organization, Structure building)
    {
        organization.ExpectSales(building.Id, World.MonthlySalesOf(building.Id));
        if (building.JobsSetByPlayer)
            organization.HandSetBefore.Add(building.Id);
        // Ses postes ne bougent plus seuls : c'est l'organisme qui les fixe.
        World.UpdateStructure(building with { OrganizationId = organization.Id, JobsSetByPlayer = true, Capacity = building.JobCapacity });
    }

    /// <summary>Remet la direction d'un organisme à la taille de ce qu'il gère.</summary>
    private void RefreshDirection(Organization organization)
    {
        var structure = World.Structures[organization.Id];
        var directors = Organizations.DirectorsFor(World.BuildingsOfOrganization(organization.Id).Count());
        if (structure.Jobs != directors)
            World.UpdateStructure(structure with { Jobs = directors, Capacity = directors });
    }

    /// <summary>
    /// Après un rattachement ou la fondation d'une préfecture : les bâtiments sortis du territoire de leur organisme le quittent.
    /// </summary>
    private void ReleaseBuildingsOutOfTerritory()
    {
        foreach (var building in World.Organizations.Values
                     .SelectMany(o => World.BuildingsOfOrganization(o.Id).Where(b => !InTerritory(o.ManagerId, b))).ToList())
            RemoveFromOrganization(building.Id);
    }

    /// <summary>La caisse qui finance un organisme : celle de la commune, de la préfecture, ou le trésor pour le pays.</summary>
    private Treasury ManagerFundOf(Organization organization) =>
        World.Structures.GetValueOrDefault(organization.ManagerId) switch
        {
            { IsCommune: true } => World.CommuneFundOf(organization.ManagerId),
            { IsPrefecture: true } => World.PrefectureFundOf(organization.ManagerId),
            _ => World.Treasury.Under(TreasuryFlow.Organizations),
        };

    /// <summary>
    /// Verse le budget du mois, sans dépasser le plafond de la caisse de l'organisme ni ce qui reste dans celle de l'entité.
    /// </summary>
    private void PayOrganizationBudget(Organization organization)
    {
        organization.PaidFor = Organization.MonthOf(Clock.Today);
        var payer = ManagerFundOf(organization);
        var amount = Math.Min(organization.Settings.MonthlyBudget,
            Math.Min(Math.Max(0, organization.FundCeiling - organization.Fund.Balance), Math.Max(0, payer.Balance)));
        if (amount > 0 && payer.TrySpend(amount))
            organization.Fund.Deposit(amount);
    }

    /// <summary>
    /// Le nouveau mois des organismes, après les dotations : le surplus de l'année au 1er janvier, le budget, puis leurs décisions.
    /// </summary>
    private void RunOrganizationsMonthly()
    {
        var month = Organization.MonthOf(Clock.Today);
        // Les lois entrées en vigueur ce matin comptent déjà dans ses décisions.
        if (World.Organizations.Count > 0)
            World.ApplyLaws(World.LawBook);
        _promisedFuel.Clear();
        foreach (var organization in World.Organizations.Values.Where(o => o.PaidFor != month).ToList())
        {
            organization.CloseMonth();
            RefreshDirection(organization);
            if (Clock.Today.Month == 1)
                ReturnSurplus(organization);
            PayOrganizationBudget(organization);
            Decide(organization, month);
        }
    }

    /// <summary>
    /// Au 1er janvier, un organisme rend à l'entité qui l'a créé ce qui dépasse le plafond de sa caisse : ses ventes ont rapporté
    /// plus que prévu, ou le joueur a baissé son budget.
    /// </summary>
    private void ReturnSurplus(Organization organization)
    {
        var kept = organization.FundCeiling;
        var surplus = organization.Fund.GiveBack(organization.Fund.Balance - kept);
        if (surplus < 1)
            return;
        ManagerFundOf(organization).Deposit(surplus);
        Record(organization, OrganizationDecisionKind.Surplus,
            $"Surplus de l'année rendu : {surplus:N0} ¤ à {World.Structures.GetValueOrDefault(organization.ManagerId)?.Name}, {kept:N0} ¤ gardés");
    }

    private void Record(Organization organization, OrganizationDecisionKind kind, string text, string? buildingId = null)
    {
        var decision = new OrganizationDecision(Clock.Today, organization.Id, kind, text, buildingId);
        organization.Note(decision);
        OrganizationDecided?.Invoke(decision);
    }

    /// <summary>
    /// Ce que les ventes du jour ont rapporté à chaque bâtiment public : pour chaque produit, sa part dans ce que son propriétaire
    /// (commune ou État) en a produit ce jour. La part des bâtiments confiés à un organisme entre dans la caisse de celui-ci ; elle
    /// est renvoyée, par commune et par vendeur, pour ne pas être versée deux fois. À lire avant <see cref="Market.CollectEarnings"/>.
    /// </summary>
    private Dictionary<(string CommuneId, string SellerId), double> PayOrganizationSales()
    {
        var paid = new Dictionary<(string, string), double>();
        var groups = World.Structures.Values
            .Where(b => b.Kind == StructureKind.Building && b.Ownership == Ownership.Public && b.Production is not null)
            .Select(b => (Building: b, CommuneId: World.CommuneOf(b)))
            .Where(b => b.CommuneId is not null)
            .GroupBy(b => (CommuneId: b.CommuneId!, Seller: PublicOwnership.SellerOf(b.Building, World.Structures, b.CommuneId!), b.Building.Production!.Value.ProductId))
            .ToList();
        foreach (var group in groups)
        {
            var earned = World.MarketOf(group.Key.CommuneId).EarnedWith(group.Key.Seller, group.Key.ProductId);
            var total = group.Sum(b => World.Produced.GetValueOrDefault(b.Building.Id));
            foreach (var (building, communeId) in group)
            {
                var share = total > 0 ? earned * World.Produced.GetValueOrDefault(building.Id) / total : 0;
                World.RecordBuildingSales(building.Id, share);
                if (share <= 0 || building.OrganizationId is not { } id || !World.Organizations.TryGetValue(id, out var organization))
                    continue;
                organization.ReceiveSales(building.Id, share);
                paid[(communeId!, group.Key.Seller)] = paid.GetValueOrDefault((communeId!, group.Key.Seller)) + share;
            }
        }

        return paid;
    }

    /// <summary>Un bâtiment construit par un organisme dissous avant la fin du chantier revient à son propriétaire.</summary>
    private void WelcomeOrganizationBuilding(Structure building)
    {
        if (building.OrganizationId is not { } organizationId || !World.Structures.TryGetValue(building.Id, out var placed))
            return;
        if (World.Organizations.TryGetValue(organizationId, out var organization) && InTerritory(organization.ManagerId, placed))
            RefreshDirection(organization);
        else
            World.UpdateStructure(placed with { OrganizationId = null, JobsSetByPlayer = false });
    }
}
