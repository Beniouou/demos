using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Rank = Demos.Domain.Population.Rank;

namespace Demos.Game;

/// <summary>
/// Le bureau du joueur : ce qu'il voit des bâtiments (des fiches, copies figées) et les décisions qu'il peut prendre
/// (vente, nationalisation, postes ouverts, recette, chauffage, impôts). Les écrans n'ont que ce bureau et
/// <see cref="GameView"/> : ils ne touchent jamais le moteur, et chaque décision passe par <see cref="Simulation"/>.
/// </summary>
public sealed partial class PlayerDesk(Simulation simulation)
{
    private World World => simulation.World;

    // Pour les autres parties de la classe (PlayerDesk.Laws.cs) : le paramètre du constructeur n'y est pas visible.
    private Simulation Simulation => simulation;

    public BuildingSheet? SheetOf(string buildingId)
    {
        if (!World.Structures.TryGetValue(buildingId, out var building))
            return null;

        var isPublic = building.Ownership == Ownership.Public;
        var recipes = building.TypeId is { } typeId && World.BuildingTypes.TryGetValue(typeId, out var type)
            ? type.AvailableRecipes.ToList()
            : [];
        var heated = World.TierOf(building) == 1 && Energy.UnitsOf(building) > 0;
        var communeId = World.CommuneOf(building);

        return new BuildingSheet(
            building.Id,
            World.DisplayNameOf(building),
            InfoOf(building),
            isPublic,
            building.Jobs,
            building.JobCapacity,
            building.JobsSetByPlayer,
            recipes.Select(r => r.Label).ToList(),
            recipes.FindIndex(r => building.Production is { } current && r.Label == current.Label),
            heated ? Energy.HeatingFuels : [],
            World.Classes
                .Where(c => c.CommuneId == communeId && c.Population > 0)
                .Select(c => new BuyerEntry(c.Id, $"{c.Name} ({c.Wealth:N0})"))
                .ToList(),
            Privatization.MaximumPriceOf(simulation.DailyProfitOf(building)),
            simulation.SaleLegitimacyCostOf(building),
            World.Legitimacy[Simulation.SalePole],
            isPublic ? null : OfferOf(building, NationalizationMode.Buyout),
            isPublic ? null : OfferOf(building, NationalizationMode.Expropriation),
            World.Legitimacy[Simulation.NationalizationPole],
            simulation.IsStruggling(building),
            building.StateOwned,
            isPublic ? simulation.OwnerChangeLegitimacyCostOf(building) : 0,
            World.Legitimacy[Simulation.OwnerChangePole],
            ManagerOf(building)?.Id,
            ManagerOf(building)?.Name,
            FollowsNeeds(building));
    }

    /// <summary>
    /// Donne un bâtiment public à l'État ou le rend à sa commune (décidé le 8 décembre 2026) : le passage à l'État coûte de
    /// la légitimité CO, le retour à la commune est gratuit.
    /// </summary>
    public string SetOwner(string buildingId, bool toState) =>
        simulation.TrySetStateOwned(buildingId, toState) switch
        {
            OwnerChangeOutcome.Changed => toState
                ? "Le bâtiment appartient maintenant à l'État : le trésor paie ses salaires et touche ses ventes."
                : "Le bâtiment appartient maintenant à la commune : sa caisse paie ses salaires et touche ses ventes.",
            OwnerChangeOutcome.NotPublic => "Seul un bâtiment public change ainsi de propriétaire.",
            OwnerChangeOutcome.AlreadyThere => toState ? "Il appartient déjà à l'État." : "Il appartient déjà à la commune.",
            OwnerChangeOutcome.NotInCommune => "Ce bâtiment n'est dans aucune commune.",
            _ => $"Pas assez de légitimité CO (il en faut {simulation.OwnerChangeLegitimacyCostOf(World.Structures[buildingId]):0.#}).",
        };

    public string Sell(string buildingId, string buyerClassId, double price) =>
        simulation.TrySellBuilding(buildingId, buyerClassId, price) switch
        {
            SaleOutcome.Sold => $"Vendu pour {price:N0}.",
            SaleOutcome.NotPublic => "Ce bâtiment n'est pas public.",
            SaleOutcome.BuyerNotInCommune => "L'acheteur ne vit pas dans la commune du bâtiment.",
            SaleOutcome.BuyerTooPoor => "L'acheteur n'a pas assez d'argent.",
            SaleOutcome.PriceAboveProfit => "Trop cher : le prix dépasse un an de bénéfice attendu.",
            _ => $"Pas assez de légitimité LI (il en faut {simulation.SaleLegitimacyCostOf(World.Structures[buildingId]):0.#}).",
        };

    /// <summary>Reprend une entreprise privée ou coopérative : rachat payé par le trésor, ou expropriation sans payer.</summary>
    public string Nationalize(string buildingId, bool expropriate) =>
        Nationalize(buildingId, expropriate ? NationalizationMode.Expropriation : NationalizationMode.Buyout);

    private string Nationalize(string buildingId, NationalizationMode mode) =>
        simulation.TryNationalize(buildingId, mode) switch
        {
            NationalizationOutcome.Done => mode == NationalizationMode.Buyout ? "Racheté par l'État." : "Exproprié par l'État.",
            NationalizationOutcome.NotPrivate => "Ce bâtiment est déjà public.",
            NationalizationOutcome.TreasuryTooPoor => "Le trésor ou le poste Investissements du budget n'a pas assez d'argent.",
            _ => "Pas assez de légitimité CO.",
        };

    /// <summary>Fixe à la main les postes ouverts d'un bâtiment public, entre 0 et sa capacité.</summary>
    public string SetJobs(string buildingId, int jobs)
    {
        if (World.Structures.GetValueOrDefault(buildingId) is not { Ownership: Ownership.Public } building)
            return "Seuls les postes d'un bâtiment public se règlent : le privé et les SCOP décident seuls.";
        // Le moteur ignore ce changement sur un bâtiment confié à un organisme.
        if (ManagerOf(building) is { } manager)
            return OrganizationText.LockedReason(manager.Name);

        var opened = System.Math.Clamp(jobs, 0, building.JobCapacity);
        simulation.UpdateBuilding(building with { Jobs = opened, Capacity = building.JobCapacity, JobsSetByPlayer = true });
        return $"{opened:N0} postes ouverts, fixés à la main.";
    }

    /// <summary>Les postes ouverts d'un bâtiment public suivent de nouveau seuls la règle de licenciement et d'embauche.</summary>
    public string AutomaticJobs(string buildingId)
    {
        if (World.Structures.GetValueOrDefault(buildingId) is not { Ownership: Ownership.Public } building)
            return "Seuls les postes d'un bâtiment public se règlent.";
        if (ManagerOf(building) is { } manager)
            return OrganizationText.LockedReason(manager.Name);

        simulation.UpdateBuilding(building with { JobsSetByPlayer = false });
        return "Postes ouverts revenus à l'automatique.";
    }

    /// <summary>Change la recette d'un bâtiment polyvalent parmi celles de son type.</summary>
    public string SetRecipe(string buildingId, int recipeIndex)
    {
        if (!World.Structures.TryGetValue(buildingId, out var building)
            || building.TypeId is not { } typeId
            || !World.BuildingTypes.TryGetValue(typeId, out var type)
            || recipeIndex < 0 || recipeIndex >= type.AvailableRecipes.Count)
            return "Recette inconnue.";

        var recipe = type.AvailableRecipes[recipeIndex];
        // Une mine posée sur le charbon ne passe pas au fer : la nouvelle recette doit convenir à son emplacement.
        if (World.BuildingPositions.TryGetValue(buildingId, out var site) && World.CommuneOf(building) is { } communeId
            && World.ExtractionSiteProblem(typeId, recipe.ProductId, communeId, site, exceptBuildingId: buildingId) is { } problem)
            return $"Impossible ici : {problem}.";
        simulation.UpdateBuilding(building with { Production = recipe });
        return $"Recette : {recipe.Label}.";
    }

    /// <summary>Change le combustible du chauffage d'un bâtiment de la liste 1.</summary>
    public string SetHeating(string buildingId, int fuelIndex)
    {
        if (!World.Structures.TryGetValue(buildingId, out var building) || fuelIndex < 0 || fuelIndex >= Energy.HeatingFuels.Count)
            return "Combustible inconnu.";
        if (ManagerOf(building) is { } manager)
            return OrganizationText.LockedReason(manager.Name);

        var fuel = Energy.HeatingFuels[fuelIndex];
        var rules = new GameView(simulation).EnergyRulesOf(buildingId);
        if (rules is not null && rules.BannedFuel == fuel)
            return $"{EnergyLawText.Banned(rules)}.";
        simulation.UpdateBuilding(building with { HeatingProductId = fuel });
        return rules?.AvoidedFuel == fuel
            ? $"Choix gardé : {fuel}. La loi « {rules.AvoidedFuelLaw} » demande de l'éviter : il ne sert que de secours."
            : $"Chauffage au {fuel}.";
    }

    /// <summary>
    /// Les types de bâtiments que le joueur peut construire : ceux qui ont un coût de construction, sauf le camp de base
    /// (il fonde une commune) et la préfecture (elle se fonde dans le menu Structure).
    /// </summary>
    public IReadOnlyList<BuildableType> BuildableTypes() => World.BuildingTypes.Values
        .Where(t => t.CanBeBuilt && t.Id is not (Simulation.BaseCampTypeId or Simulation.PrefectureTypeId))
        .Select(t => new BuildableType(
            t.Id,
            t.Name,
            t.Category,
            t.Level,
            t.Tier,
            t.Description,
            t.Construction!.ProductId ?? "",
            t.Construction.ProductId is { } materialId ? ProductName(materialId) : "",
            t.Construction.Quantity,
            t.Construction.Days,
            t.Jobs,
            t.HousingPlaces,
            t.SchoolPlaces,
            t.StorageCapacity,
            t.AvailableRecipes.Select(r => r.Label).ToList(),
            t.IsFunctional))
        .ToList();

    /// <summary>
    /// Ce qui peut payer un matériau dans une commune, dans l'ordre où le chantier le prend : sa réserve de chantier, le
    /// stock de l'État, puis ce qui est en vente, acheté avec le trésor.
    /// </summary>
    public MaterialAvailability AvailabilityOf(string communeId, string productId)
    {
        var market = World.MarketOf(communeId);
        var stateSeller = Market.StateSellerId(communeId);
        return new MaterialAvailability(
            World.ConstructionReserveOf(communeId).QuantityOf(productId),
            market.QuantityOf(productId, stateSeller),
            market.QuantityOfOthers(productId, stateSeller),
            market.PriceOf(productId),
            World.EnvelopeOf(BudgetItem.Construction).Balance);
    }

    /// <summary>
    /// Lance le chantier d'un bâtiment public dans une commune. Son coût est payé tout de suite (réserve de chantier,
    /// stock de l'État, puis achat avec le trésor) ; le bâtiment arrive à la fin du chantier.
    /// </summary>
    public string Build(string typeId, string communeId, Demos.Domain.Map.Point2D? position = null, double size = 1, bool stateOwned = false,
        double projectGrantShare = 0, string? grantPrefectureId = null)
    {
        if (!World.BuildingTypes.TryGetValue(typeId, out var type) || type.Construction is not { } cost
            || BuildableTypes().All(t => t.Id != typeId))
            return "Ce type de bâtiment ne se construit pas ici (le camp de base fonde une commune, la préfecture se fonde dans Structure).";

        var number = 1;
        while (World.IsIdTaken($"{typeId}-{number}"))
            number++;
        // Le propriétaire se choisit à la construction : la commune par défaut, ou l'État (décidé le 8 décembre 2026).
        var building = type.Build($"{typeId}-{number}", communeId) with { StateOwned = stateOwned };
        // La taille choisie, l'emplacement sur la carte, la place sur la zone et l'origine des matériaux : la simulation
        // vérifie tout et dit ce qui manque (décidé le 20 novembre 2026).
        // La dotation de projet (décidé le 8 décembre 2026) n'est prise que si la caisse de la commune ne suffit pas seule.
        var grant = !stateOwned && projectGrantShare > 0 && simulation.NeedsProjectGrant(type, communeId, size)
            ? System.Math.Min(projectGrantShare, Simulation.ProjectGrantMaxShare)
            : 0;
        // Payée par l'État, ou par une préfecture qui contient la commune (27 décembre 2026).
        var outcome = simulation.Build(building, PaymentMode.StockFirst, position, size, grant, grant > 0 ? grantPrefectureId : null);
        if (outcome is { Started: true, Plan: { } plan })
        {
            var sized = type.Sized(building, size);
            var what = sized.JobCapacity > 0 ? $", {sized.JobCapacity:N0} emplois" : sized.HousingPlaces > 0 ? $", {sized.HousingPlaces:N0} places" : "";
            var paidByState = grant > 0 ? $" Dotation de projet : {(grantPrefectureId is { } payer ? World.Structures[payer].Name : "l'État")} paie {plan.Money * grant:N0} ({grant:P0} des achats)." : "";
            return $"Chantier lancé : {World.DisplayNameOf(building)}{what}, {cost.Days + plan.TravelDays} jours. Matériaux : {new GameView(simulation).DescribePlan(plan)}.{paidByState}";
        }

        return outcome.Plan is { } refused
            ? $"Construction impossible : {outcome.Problem}. Matériaux : {new GameView(simulation).DescribePlan(refused)}."
            : $"Construction impossible : {outcome.Problem}.";
    }

    /// <summary>Le nom lisible d'un produit (« matériaux de construction »), ou son identifiant s'il est inconnu.</summary>
    public string ProductName(string productId) =>
        World.Products.FirstOrDefault(p => p.Id == productId)?.Name ?? productId;

    /// <summary>
    /// Fonde une préfecture qui regroupe les entités choisies, dans l'État ou une préfecture ; son bâtiment est payé par
    /// le chef-lieu (sa réserve de chantier, le stock de l'État, puis le marché), la légitimité dans le pôle choisi.
    /// </summary>
    public string FoundPrefecture(string name, string parentId, IReadOnlyList<string> memberIds, string seatCommuneId, Orientation pole)
    {
        var settings = Balance.Current;
        if (string.IsNullOrWhiteSpace(name))
            return "Donnez un nom à la préfecture.";
        if (memberIds.Count < settings.PrefectureMinimumMembers)
            return $"Une préfecture regroupe au moins {settings.PrefectureMinimumMembers} entités.";
        var cost = simulation.PrefectureLegitimacyCostOf(memberIds);
        if (World.Legitimacy[pole] < cost)
            return $"Pas assez de légitimité {pole.Code} (il en faut {cost:0.#}, selon les habitants regroupés).";

        return simulation.TryFoundPrefecture(name.Trim(), parentId, memberIds, seatCommuneId, PaymentMode.StockFirst, pole) is { } prefecture
            ? $"{prefecture.Name} fondée : son bâtiment est en chantier dans le chef-lieu."
            : "Fondation impossible : le chef-lieu doit être une commune regroupée, aucune entité ne peut regrouper ce qui la "
              + "contient, et le chef-lieu doit pouvoir payer le chantier (réserve, stock de l'État ou marché).";
    }

    /// <summary>Rattache une commune ou une préfecture à l'État ou à une préfecture, contre de la légitimité.</summary>
    public string Attach(string entityId, string newParentId, Orientation pole)
    {
        if (!simulation.CanAttach(entityId, newParentId))
            return "Rattachement impossible : déjà là, boucle, ou chef-lieu qui quitterait sa préfecture.";
        return simulation.TryAttach(entityId, newParentId, pole)
            ? "Rattachement fait."
            : $"Pas assez de légitimité {pole.Code} (il en faut {simulation.AttachLegitimacyCost:0.#}).";
    }

    private NationalizationOffer OfferOf(Structure building, NationalizationMode mode) =>
        new(simulation.NationalizationPriceOf(building, mode), simulation.NationalizationLegitimacyCostOf(building, mode));

    private string CommuneName(string? communeId) =>
        communeId is not null && World.Structures.TryGetValue(communeId, out var commune) ? commune.Name : "—";

    /// <summary>Les informations en direct d'un bâtiment : personnel, production, coûts, caisse, difficultés.</summary>
    private List<string> InfoOf(Structure building)
    {
        var world = World;
        var workers = world.Workers.GetValueOrDefault(building.Id);
        var staff = world.Classes.Sum(c => c.MembersWorkingIn(building.Id));
        var lines = new List<string>
        {
            $"Commune : {CommuneName(world.CommuneOf(building))}",
            $"Type : {(building.TypeId is { } typeId && world.BuildingTypes.TryGetValue(typeId, out var type) ? $"{type.Name} ({type.Category}, niveau {type.Level})" : "—")}",
            $"Propriétaire : {OwnerName(building)}",
            $"Personnel : {staff:N0} dont {workers:N0} aux emplois principaux"
                + (building.MainRank == Rank.Intermediate ? " (professions intermédiaires)" : ""),
        };

        if (ManagerOf(building) is { } manager)
            lines.Insert(3, $"Géré par : {manager.Name}");
        if (building.JobCapacity > 0)
            lines.Add($"Postes ouverts : {building.Jobs:N0} sur {building.JobCapacity:N0}"
                + (ManagerOf(building) is not null ? " (fixés par son organisme)" : building.JobsSetByPlayer ? " (fixés à la main)" : FollowsNeeds(building) ? " (selon les besoins du Service commun)" : building.Ownership == Ownership.Public ? " (automatique)" : ""));
        if (building.WageCut > 0)
            lines.Add($"Salaires baissés de {building.WageCut:P0} (SCOP en difficulté)");

        if (building.Production is { } production)
        {
            var perDay = production.QuantityPerWorker * workers * world.LandStateOf(building);
            lines.Add($"Production : {perDay:N1} {production.ProductId} par jour, valeur {perDay * world.PriceOf(production.ProductId):N0}");
            if (production.Materials.Count > 0)
                lines.Add("Matières par jour : " + string.Join(", ", production.Materials.Select(m => $"{m.ProductId} {perDay * m.Quantity:N1}")));
        }

        // La terre qu'il exploite (décidé le 28 décembre 2026) : son état, qui multiplie sa production, et sa perte par an.
        if (new GameView(simulation).LandOf(building.Id) is { } land)
            lines.Add(LandText.SheetLine(land));

        // Les outils (décidé le 20 novembre 2026) : ceux qu'il a, ceux qu'il vise, et ce que leur manque lui coûte.
        if (Tools.TargetOf(building) is > 0 and var toolTarget)
        {
            var tools = world.ToolsOf(building);
            var loss = 1 - world.ToolEffectOf(building);
            lines.Add($"Outils : {tools:N1} sur {toolTarget:N1} visés ({Balance.Current.ToolsPerJob:N1} par emploi productif) · "
                + (loss > 0.0005 ? $"production −{loss:P0} par manque d'outils" : "rien ne manque"));
        }

        var wages = world.Classes.Sum(c => c.MembersWorkingIn(building.Id) * Staffing.WageOf(building, c.Rank));
        if (wages > 0)
            lines.Add($"Salaires dus : {wages:N0} par jour");
        if (building.HousingPlaces > 0)
            lines.Add($"Loyers possibles : {building.HousingPlaces * building.DailyRent:N0} par jour ({building.HousingPlaces:N0} places)");
        if (building.SchoolPlaces > 0)
            lines.Add(
                $"Enseignement {(building.SchoolLevel == EducationLevel.Basic ? "de base" : "avancé")} : " +
                $"jusqu'à {building.SchoolPlaces * building.PointsPerPupil:N0} points par jour, frais possibles {building.SchoolPlaces * building.DailyTuition:N0}");

        if (building.SchoolPlaces > 0)
            lines.Add(OrganizationText.OpenPlaces(building.SchoolPlaces, world.SchoolStaffingOf(building), world.EnergyEffectOf(building)));

        if (building.StorageCapacity > 0)
            lines.Add(DescribeStorage(building));

        var energyRules = new GameView(simulation).EnergyRulesOf(building.Id);
        if (world.TierOf(building) == 1 && Energy.UnitsOf(building) > 0)
            lines.Add($"Énergie (chauffage au {energyRules?.Fuel ?? Energy.FuelOf(building)}, eau) : {world.EnergyShareOf(building):P0} des besoins couverts");
        if (energyRules is not null)
            lines.AddRange(EnergyLawText.BuildingLines(energyRules));

        if (world.Wages.PaidShare(building.Id) is { } paidShare)
            lines.Add($"Salaires versés sur 30 jours : {paidShare:P0}{(simulation.IsStruggling(building) ? " — EN DIFFICULTÉ" : "")}");
        lines.Add($"Bénéfice attendu : {simulation.DailyProfitOf(building):N0} par jour");
        if (Companies.HasCompanyFund(building))
            lines.Add($"Caisse de l'entreprise : {world.CompanyFundOf(building).Balance:N0} (réserve gardée : {Companies.ReserveOf(building, world.PriceOf):N0}, le reste va aux propriétaires)");

        lines.Add(building.Ownership != Ownership.Public ? "Payé par la caisse de l'entreprise"
            : ManagerOf(building) is not null
                ? "Payé par la caisse de son organisme, qui touche ses ventes ; sa production va au stock de son propriétaire"
            : Demos.Domain.Economy.PublicOwnership.IsStateRun(building, world.Structures, world.CommuneOf(building))
                ? "Payé par le trésor de l'État, qui touche ses ventes ; sa production va au stock de l'État"
                : "Payé par la caisse de la commune, qui touche ses ventes ; sa production va au stock de la commune");
        return lines;
    }

    private string OwnerName(Structure building) => building.Ownership switch
    {
        Ownership.Public when building.StateOwned => "l'État",
        Ownership.Public => $"la commune ({CommuneName(World.CommuneOf(building))})",
        _ when building.OwnerClassId is { } classId && World.ClassesById.TryGetValue(classId, out var owner)
            => $"{owner.Name}{(building.Ownership == Ownership.Cooperative ? " (coopérative)" : " (privé)")}",
        _ => "personne",
    };

    private string DescribeStorage(Structure building)
    {
        var accepts = building.StorageKind switch
        {
            StorageKind.Food => "l'alimentaire",
            StorageKind.NonFood => "le non alimentaire",
            StorageKind.Specific => building.StorageProductId ?? "aucun produit choisi",
            _ => "tous les produits",
        };
        var contents = World.CommuneOf(building) is { } communeId ? World.StorageOf(communeId).In(building.Id) : new Dictionary<string, double>();
        var detail = contents.Where(c => c.Value >= 0.5).Select(c => $"{c.Key} {c.Value:N0}");
        return $"Stockage ({accepts}) : {contents.Values.Sum():N0} / {building.StorageCapacity:N0}"
            + (detail.Any() ? $"  [{string.Join(", ", detail)}]" : "");
    }
}

/// <summary>Fiche d'un bâtiment à un instant donné : ses informations et ce que le joueur peut y décider.</summary>
/// <summary>
/// Un type de bâtiment constructible : son coût (un matériau, sa quantité, la durée du chantier), ce qu'il apporte
/// (emplois, places, stockage, recettes) et s'il a déjà un effet dans le jeu.
/// </summary>
public sealed record BuildableType(
    string Id,
    string Name,
    string Category,
    int Level,
    int Tier,
    string Description,
    string MaterialId,
    string MaterialName,
    double MaterialQuantity,
    int Days,
    int Jobs,
    int HousingPlaces,
    int SchoolPlaces,
    int StorageCapacity,
    IReadOnlyList<string> Recipes,
    bool IsFunctional);

/// <summary>Ce qui peut payer un matériau dans une commune : réserve de chantier, stock de l'État, en vente (et son prix), trésor.</summary>
public sealed record MaterialAvailability(double Reserve, double StateStock, double OnSale, double Price, double Treasury);

public sealed record BuildingSheet(
    string Id,
    string Name,
    IReadOnlyList<string> Info,
    bool IsPublic,
    int Jobs,
    int JobCapacity,
    bool JobsSetByPlayer,
    IReadOnlyList<string> Recipes,
    int RecipeIndex,
    IReadOnlyList<string> HeatingFuels,
    IReadOnlyList<BuyerEntry> Buyers,
    double MaximumSalePrice,
    double SaleLegitimacyCost,
    double SaleLegitimacyAvailable,
    NationalizationOffer? Buyout,
    NationalizationOffer? Expropriation,
    double NationalizationLegitimacyAvailable,
    bool IsStruggling,
    bool StateOwned,
    double OwnerChangeLegitimacyCost,
    double OwnerChangeLegitimacyAvailable,
    string? OrganizationId = null,
    string? OrganizationName = null,
    bool FollowsNeeds = false);

public sealed record BuyerEntry(string ClassId, string Label);

public sealed record NationalizationOffer(double Price, double LegitimacyCost);
