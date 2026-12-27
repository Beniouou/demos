using Demos.Domain.Economy;
using Demos.Domain.Map;
using Demos.Domain.Politics;
using Demos.Domain.Population;
using Demos.Domain.Shared;

namespace Demos.Application;

/// <summary>
/// Port d'entrée en lecture seule : ce que l'interface du joueur peut voir de la partie. Chaque valeur est une copie
/// prise au moment de l'appel (nombres, textes, records) : l'interface ne reçoit aucun objet du moteur, elle ne peut
/// donc rien y changer. Lire ne crée rien non plus (ni caisse, ni marché). Les actions du joueur passent par
/// <see cref="Simulation"/>.
/// </summary>
public sealed partial class GameView(Simulation simulation)
{
    private World World => simulation.World;

    public DateOnly Today => simulation.Clock.Today;
    public Season Season => simulation.Clock.Season;

    public double TreasuryBalance => World.Treasury.Balance;
    public double StateTaxRate => World.StateTaxRate;

    public double LegitimacyOf(Orientation pole) => World.Legitimacy[pole];

    public IReadOnlyList<CommuneView> Communes() => World.Communes.Select(DescribeCommune).ToList();

    /// <summary>La caisse d'une commune (0 si elle n'en a pas encore).</summary>
    public double CommuneFundOf(string communeId) => World.CommuneFundBalanceOf(communeId);

    /// <summary>Les communes de la partie, identifiant et nom seulement (léger, pour la barre du haut).</summary>
    public IReadOnlyList<(string Id, string Name)> CommuneNames() => World.Communes.Select(c => (c.Id, c.Name)).ToList();

    /// <summary>
    /// Les ressources d'une commune (décidé le 8 décembre 2026) : sa caisse, et chaque produit stocké chez elle, réparti
    /// entre le stock de l'État, celui de la commune, et le privé et les SCOP (entreprises et classes).
    /// </summary>
    public CommuneResourcesView CommuneResources(string communeId)
    {
        var market = World.MarketOf(communeId);
        var state = Market.StateSellerId(communeId);
        var commune = Market.CommuneSellerId(communeId);
        var products = market.Contents
            .Where(c => c.Value > 1e-9)
            .Select(c => new ResourceLineView(c.Key, market.QuantityOf(c.Key, state), market.QuantityOf(c.Key, commune),
                Math.Max(0, c.Value - market.QuantityOf(c.Key, state) - market.QuantityOf(c.Key, commune))))
            .ToList();
        return new CommuneResourcesView(communeId, NameOf(communeId), World.CommuneFundBalanceOf(communeId), products);
    }

    /// <summary>Les ressources de toute la nation (26 décembre 2026) : la somme des stocks des communes, et le trésor de l'État.</summary>
    public CommuneResourcesView NationResources() => new("", "", World.Treasury.Balance, World.Communes
        .SelectMany(c => CommuneResources(c.Id).Products)
        .GroupBy(p => p.ProductId)
        .Select(g => new ResourceLineView(g.Key, g.Sum(p => p.State), g.Sum(p => p.Commune), g.Sum(p => p.Private)))
        .ToList());

    /// <summary>Positions cartographiques géoréférencées des communes dans le monde vectoriel.</summary>
    public IReadOnlyDictionary<string, Point2D> CommunePositions() => World.CommunePositions;

    /// <summary>La capitale : le chef-lieu de l'État, ou null s'il n'en a pas.</summary>
    public string? CapitalId => World.CapitalId;

    /// <summary>Les positions des bâtiments posés sur la carte (bâtiments d'extraction), chantiers compris.</summary>
    public IReadOnlyDictionary<string, Point2D> BuildingPositions() => new Dictionary<string, Point2D>(World.BuildingPositions);

    /// <summary>Les sentiers et routes : les deux lieux, le niveau, le tracé (en unités de carte), la longueur (km) et la structure qui paie.</summary>
    public IReadOnlyList<RoadLink> Roads() => World.Roads.Links.ToList();

    /// <summary>La durée d'un trajet entre deux communes, en jours (décidé le 20 novembre 2026).</summary>
    public int TravelDays(string fromCommuneId, string toCommuneId) => simulation.TravelDaysBetween(fromCommuneId, toCommuneId);

    /// <summary>
    /// La capacité d'envoi d'une commune vers les autres : par jour, utilisée le dernier jour, et les bâtiments
    /// logistiques qui la donnent.
    /// </summary>
    public ShippingCapacityView ShippingCapacityOf(string communeId) => new(
        World.ShippingCapacity(communeId),
        World.ShippingCapacityUsed.GetValueOrDefault(communeId),
        World.CartsOf(communeId) * Balance.Current.CartCapacity,
        World.Structures.Values
            .Where(s => s.Kind == StructureKind.Building && s.TypeId is { } typeId && World.BuildingTypes.TryGetValue(typeId, out var type)
                && type.Category == Demos.Domain.Economy.Trade.LogisticsCategory && World.CommuneOf(s) == communeId)
            .Select(World.DisplayNameOf)
            .ToList());

    /// <summary>Le nombre de charrettes que le joueur veut pour une commune.</summary>
    public int WantedCartsOf(string communeId) => World.WantedCartsOf(communeId);

    /// <summary>Les charrettes d'une commune (décidé le 20 novembre 2026).</summary>
    public CartsView CartsOf(string communeId) => new(
        World.WantedCartsOf(communeId),
        World.CartsOf(communeId),
        World.Products.FirstOrDefault(p => p.Id == Demos.Domain.Economy.Carts.ProductId)?.UsageDays ?? 0,
        World.PriceOf(Demos.Domain.Economy.Carts.ProductId));

    /// <summary>Les chargements en route qui partent de la commune (ou qui y arrivent), le plus proche de l'arrivée d'abord.</summary>
    public IReadOnlyList<ShipmentView> ShipmentsFrom(string communeId) => Shipments(s => s.Origin == communeId);

    public IReadOnlyList<ShipmentView> ShipmentsTo(string communeId) => Shipments(s => s.Destination == communeId);

    private List<ShipmentView> Shipments(Func<Demos.Domain.Economy.Shipment, bool> keep) => World.ShipmentsInTransit
        .Where(keep)
        .Select(s => new ShipmentView(
            World.Products.FirstOrDefault(p => p.Id == s.ProductId)?.Name ?? s.ProductId,
            s.Quantity,
            NameOf(s.Origin),
            NameOf(s.Destination),
            // Parti le soir d'un jour passé ; arrive le matin, dans autant de jours qu'il en reste.
            Today.AddDays(-(s.Days - s.DaysLeft)),
            Today.AddDays(s.DaysLeft),
            s.ClientId is { } client ? NameOf(client) : null))
        .OrderBy(s => s.ArrivesOn).ThenBy(s => s.ProductName)
        .ToList();

    /// <summary>
    /// Ce que les routes ont changé au dernier bilan (1er du mois : construction ; 1er janvier : aussi l'entretien). La liste
    /// est remplacée à chaque bilan : une nouvelle liste veut dire un nouveau bilan.
    /// </summary>
    public IReadOnlyList<RoadChange> RoadChanges => simulation.RoadChanges;

    /// <summary>La commune d'une structure (un bâtiment, un organisme), ou null.</summary>
    public string? CommuneOf(string structureId) =>
        World.Structures.TryGetValue(structureId, out var structure) ? World.CommuneOf(structure) : null;

    /// <summary>
    /// La charte de fondation d'une commune : le pôle payé à sa fondation, qui attire les classes de ce pôle et repousse
    /// celles du pôle opposé dans la migration. Null pour une commune de départ.
    /// </summary>
    public Orientation? CharterOf(string communeId) => World.CharterOf(communeId);

    /// <summary>Le nombre d'habitants de toutes les communes.</summary>
    public double TotalResidents => World.Communes.Sum(c => World.Residents(c.Id));

    /// <summary>Le nom d'une structure (commune, préfecture, État), ou son identifiant si elle n'existe plus.</summary>
    public string NameOf(string structureId) => World.Structures.TryGetValue(structureId, out var structure) ? World.DisplayNameOf(structure) : structureId;

    /// <summary>Le propriétaire d'un bâtiment (pour son carré de couleur), ou null si ce n'est pas un bâtiment.</summary>
    public Ownership? OwnershipOf(string structureId) =>
        World.Structures.TryGetValue(structureId, out var structure) && structure.Kind == StructureKind.Building ? structure.Ownership : null;

    /// <summary>
    /// Les échanges entre communes : pour chaque paire, ce qui a circulé (dans les deux sens) le dernier mois fini, ou
    /// depuis le début du mois si aucun mois n'est encore fini, et la perte de transport entre elles (route comprise).
    /// </summary>
    public IReadOnlyList<TradeFlowView> TradeFlows()
    {
        var traffic = World.RoadTraffic.LastMonth.Count > 0 ? World.RoadTraffic.LastMonth : World.RoadTraffic.ThisMonth;
        // Le trafic entre un bâtiment et sa commune fait des routes, mais ce n'est pas un échange entre communes.
        var communes = World.Communes.Select(c => c.Id).ToHashSet();
        return traffic.Where(t => communes.Contains(t.Key.Item1) && communes.Contains(t.Key.Item2)).Select(t => new TradeFlowView(t.Key.Item1, t.Key.Item2, t.Value,
                GeographicEconomics.TransportLoss(t.Key.Item1, t.Key.Item2, World.CommunePositions) * World.Roads.LossFactor(t.Key.Item1, t.Key.Item2)))
            .ToList();
    }

    /// <summary>Le catalogue des produits (nom, famille…), dans l'ordre du fichier.</summary>
    public IReadOnlyList<ProductDefinition> Products() => World.Products;

    /// <summary>
    /// Les totaux de chaque produit dans chaque commune depuis le début de la partie : produit, utilisé (achats des
    /// habitants, matières et énergie des bâtiments, chantiers), envoyé vers une autre commune, perdu au stockage, perdu en
    /// route ; et le stock et le
    /// prix du moment. Seuls les produits qui ont servi ou qui sont en stock y sont. Ne crée aucun marché.
    /// </summary>
    public IReadOnlyList<ProductFlowView> ProductFlows()
    {
        var flows = new List<ProductFlowView>();
        foreach (var commune in World.Communes)
        {
            var produced = World.ProducedTotalsOf(commune.Id);
            World.Markets.TryGetValue(commune.Id, out var market);
            foreach (var product in World.Products)
            {
                var tally = market?.TallyOf(product.Id) ?? default;
                var stock = market?.QuantityOf(product.Id) ?? 0;
                var made = produced.GetValueOrDefault(product.Id);
                var onTheWay = World.ShipmentsInTransit.Where(s => s.Origin == commune.Id && s.ProductId == product.Id).Sum(s => s.Quantity);
                if (made <= 0 && stock <= 0 && onTheWay <= 0 && tally.Used <= 0 && tally.Sent <= 0 && tally.Lost <= 0 && tally.LostInTransit <= 0)
                    continue;
                flows.Add(new ProductFlowView(commune.Id, product.Id, product.Name, made, tally.Used, tally.Sent, tally.Lost, tally.LostInTransit,
                    onTheWay, stock, market?.PriceOf(product.Id) ?? product.BasePrice));
            }
        }
        return flows;
    }

    /// <summary>
    /// La chaîne de production d'une commune : chaque bâtiment qui a une recette, ce qu'il produit, ses matières (par
    /// unité produite, ce qu'il en faudrait à plein régime le dernier jour, et le stock de la commune), ses travailleurs
    /// de production, sa production du dernier jour, et la part que ses matières et son énergie ont permise.
    /// </summary>
    public IReadOnlyList<ChainBuildingView> ProductionChain(string communeId)
    {
        World.Markets.TryGetValue(communeId, out var market);
        var names = World.Products.ToDictionary(p => p.Id, p => p.Name);
        string NameOfProduct(string id) => names.GetValueOrDefault(id, id);

        return World.Structures.Values
            .Where(s => s.Production is not null && s.Jobs > 0 && World.CommuneOf(s) == communeId)
            .Select(building =>
            {
                var recipe = building.Production!.Value;
                var workers = World.Workers.GetValueOrDefault(building.Id);
                var fullOutput = recipe.QuantityPerWorker * workers;
                var category = building.TypeId is { } typeId && World.BuildingTypes.TryGetValue(typeId, out var type) ? type.Category : null;
                return new ChainBuildingView(
                    building.Id,
                    World.DisplayNameOf(building),
                    building.Ownership,
                    recipe.ProductId,
                    NameOfProduct(recipe.ProductId),
                    World.Products.FirstOrDefault(p => p.Id == recipe.ProductId)?.Need?.Id,
                    recipe.Materials.Select(m => new ChainInputView(m.ProductId, NameOfProduct(m.ProductId), m.Quantity,
                        fullOutput * m.Quantity, market?.QuantityOf(m.ProductId) ?? 0,
                        World.ReserveContentsOf(building.Id).GetValueOrDefault(m.ProductId))).ToList(),
                    workers,
                    World.Produced.GetValueOrDefault(building.Id),
                    World.SupplyShares.GetValueOrDefault(building.Id, 1),
                    World.EnergyShareOf(building),
                    Energy.HeatingFuels.Contains(recipe.ProductId) || recipe.ProductId == Energy.Water,
                    building.TypeId,
                    category);
            })
            .OrderBy(b => b.Name)
            .ToList();
    }

    /// <summary>
    /// Les bâtiments d'une commune qui n'ont pas de recette (logements, écoles, entrepôts, camp de base…) et ce qu'ils
    /// offrent : places de logement, places d'école, capacité de stockage.
    /// </summary>
    public IReadOnlyList<PlainBuildingView> BuildingsWithoutRecipe(string communeId) => World.Structures.Values
        .Where(s => s.Kind == StructureKind.Building && s.Production is null && World.CommuneOf(s) == communeId)
        .Select(s =>
        {
            var category = s.TypeId is { } typeId && World.BuildingTypes.TryGetValue(typeId, out var type) ? type.Category : null;
            return new PlainBuildingView(s.Id, World.DisplayNameOf(s), s.Ownership, s.HousingPlaces, s.SchoolPlaces, s.StorageCapacity, s.TypeId, category);
        })
        .OrderBy(b => b.Name)
        .ToList();

    /// <summary>
    /// D'où viennent les matières d'un bâtiment et où part sa production (null si ce n'est pas un bâtiment). Sources :
    /// ses lignes d'approvisionnement, puis les producteurs de ses matières dans sa commune (ou « aucun producteur »).
    /// Destinations : ses lignes, les bâtiments de sa commune qui utilisent son produit, les habitants si c'est un
    /// besoin, et les autres communes (les échanges entre communes ; la quantité se lit dans les statistiques).
    /// </summary>
    public BuildingFlowView? BuildingFlows(string buildingId)
    {
        if (!World.Structures.TryGetValue(buildingId, out var building) || building.Kind != StructureKind.Building
            || World.CommuneOf(building) is not { } communeId)
            return null;

        var lines = SupplyLines();
        var inCommune = World.Structures.Values
            .Where(s => s.Kind == StructureKind.Building && s.Id != building.Id && s.Production is not null && World.CommuneOf(s) == communeId)
            .ToList();
        string ProductName(string id) => World.Products.FirstOrDefault(p => p.Id == id)?.Name ?? id;
        Ownership? OwnerOf(string id) => OwnershipOf(id);
        PlaceRelation RelationTo(string otherId) =>
            World.Structures.TryGetValue(otherId, out var other) && World.CommuneOf(other) is { } otherCommune
                ? RelationBetween(communeId, otherCommune)
                : PlaceRelation.SameCommune;

        var sources = new List<FlowEndView>();
        var materials = building.Production?.Materials ?? [];
        var purchase = World.SupplySettingsOf(building.Id).PurchaseRulesFor(building, World.Structures);
        foreach (var material in materials)
        {
            var product = ProductName(material.ProductId);
            var fed = lines.Where(l => l.ClientId == building.Id && World.Structures.GetValueOrDefault(l.SupplierId)?.Production?.ProductId == material.ProductId).ToList();
            foreach (var line in fed)
                sources.Add(new FlowEndView(line.SupplierId, line.SupplierName, OwnerOf(line.SupplierId), product,
                    $"ligne {line.Share:P0} · arrivé hier {line.DeliveredLastDay:N0}", RelationTo(line.SupplierId), FlowKind.Line));
            var producers = inCommune.Where(s => s.Production!.Value.ProductId == material.ProductId && fed.All(l => l.SupplierId != s.Id)).ToList();
            foreach (var producer in producers)
            {
                // Un producteur que les réglages d'achat écartent (n'acheter que par ses lignes, vendeur refusé) est barré.
                var blocked = purchase.MarketAllowed is false
                    || producer.Ownership != Ownership.Public && purchase.SellerAllowed?.Invoke(SellerIdOf(producer, communeId)) == false;
                sources.Add(new FlowEndView(producer.Id, World.DisplayNameOf(producer), producer.Ownership, product,
                    blocked ? "refusé par ses réglages d'achat" : $"{World.Produced.GetValueOrDefault(producer.Id):N0} par jour, au marché de la commune",
                    PlaceRelation.SameCommune, FlowKind.Market, blocked));
            }
            if (fed.Count == 0 && producers.Count == 0)
                sources.Add(new FlowEndView(null, "Aucun producteur ici", null, product,
                    "seulement ce qui arrive des autres communes par les échanges", PlaceRelation.SameCommune, FlowKind.Missing));
        }

        var destinations = new List<FlowEndView>();
        if (building.Production is { } recipe)
        {
            var product = ProductName(recipe.ProductId);
            var serving = lines.Where(l => l.SupplierId == building.Id).ToList();
            foreach (var line in serving)
                destinations.Add(new FlowEndView(line.ClientId, line.ClientName, OwnerOf(line.ClientId), product,
                    $"ligne {line.Share:P0} · livré hier {line.DeliveredLastDay:N0}", RelationTo(line.ClientId), FlowKind.Line));
            foreach (var user in inCommune.Where(s => Demos.Domain.Economy.SupplyLines.Uses(s, recipe.ProductId) && serving.All(l => l.ClientId != s.Id)))
                destinations.Add(new FlowEndView(user.Id, World.DisplayNameOf(user), user.Ownership, product,
                    "l'achète au marché de la commune", PlaceRelation.SameCommune, FlowKind.Market));
            if (World.Products.FirstOrDefault(p => p.Id == recipe.ProductId)?.Need is { } need)
                destinations.Add(new FlowEndView(null, $"Habitants de {NameOf(communeId)}", null, product, need.Id,
                    PlaceRelation.SameCommune, FlowKind.Habitants));
            if (World.Products.FirstOrDefault(p => p.Id == recipe.ProductId) is { Stockable: true, Need: not null })
                destinations.Add(new FlowEndView(null, "Autres communes", null, product, "échanges entre communes",
                    PlaceRelation.OtherCommune, FlowKind.Export));
        }

        return new BuildingFlowView(building.Id, communeId, building.Production?.ProductId, sources, destinations, materials.Count > 0);
    }

    /// <summary>Le nom de vendeur d'un bâtiment au marché : sa commune ou l'État (bâtiment public), ou son entreprise.</summary>
    private string SellerIdOf(Structure building, string communeId) =>
        building.Ownership == Ownership.Public ? PublicOwnership.SellerOf(building, World.Structures, communeId) : Market.CompanySellerId(building.Id);

    /// <summary>
    /// Les réglages d'achat et de vente d'un bâtiment (null si ce n'est pas un bâtiment public), et si les lois lui
    /// permettent de refuser les entreprises privées et les SCOP.
    /// </summary>
    public SupplySettingsView? SupplySettingsOf(string buildingId) =>
        World.Structures.TryGetValue(buildingId, out var building) && building.Kind == StructureKind.Building && building.Ownership == Ownership.Public
            ? new SupplySettingsView(World.SupplySettingsOf(buildingId), building.Rules.MayRefusePrivate, building.Rules.MayRefuseCooperative,
                building.Production is not null, World.SupplyLines.Count(l => l.ClientId == buildingId))
            : null;

    /// <summary>
    /// Où se trouve une commune par rapport à une autre : la même, une autre de la même préfecture (ou toutes deux
    /// directement sous l'État), ou une autre préfecture.
    /// </summary>
    public PlaceRelation RelationBetween(string communeId, string otherCommuneId)
    {
        if (communeId == otherCommuneId)
            return PlaceRelation.SameCommune;
        var parent = World.Structures.GetValueOrDefault(communeId)?.ParentId;
        var otherParent = World.Structures.GetValueOrDefault(otherCommuneId)?.ParentId;
        return parent == otherParent ? PlaceRelation.OtherCommune : PlaceRelation.OtherPrefecture;
    }

    /// <summary>Les lignes d'approvisionnement, dans l'ordre de leur priorité (la plus ancienne d'abord, sauf réglage).</summary>
    public IReadOnlyList<SupplyLineView> SupplyLines() => World.SupplyLines.Select(line =>
        {
            var supplier = World.Structures.GetValueOrDefault(line.SupplierId);
            var client = World.Structures.GetValueOrDefault(line.ClientId);
            var from = supplier is null ? null : World.CommuneOf(supplier);
            var to = client is null ? null : World.CommuneOf(client);
            var productId = supplier?.Production?.ProductId;
            return new SupplyLineView(
                line.Id,
                line.SupplierId,
                NameOf(line.SupplierId),
                from is null ? "" : NameOf(from),
                line.ClientId,
                NameOf(line.ClientId),
                to is null ? "" : NameOf(to),
                productId is null ? "" : World.Products.FirstOrDefault(p => p.Id == productId)?.Name ?? productId,
                line.Share,
                World.SupplyLineDeliveries.GetValueOrDefault(line.Id),
                from is null || to is null || from == to ? 0 : simulation.TransportLossBetween(from, to),
                client is not null && productId is not null && Demos.Domain.Economy.SupplyLines.Uses(client, productId),
                from is not null && to is not null && !CanTrade(from, to));
        }).ToList();

    /// <summary>
    /// Les fournisseurs possibles d'un bâtiment : les bâtiments publics, dans toutes les communes, qui produisent une de
    /// ses matières et qui ne le livrent pas déjà (vide si le bâtiment n'est pas public).
    /// </summary>
    public IReadOnlyList<SupplierCandidateView> SupplierCandidates(string clientId)
    {
        if (!World.Structures.TryGetValue(clientId, out var client) || World.CommuneOf(client) is not { } to)
            return [];
        return World.Structures.Values
            .Where(s => s.Kind == StructureKind.Building && Demos.Domain.Economy.SupplyLines.ProblemWith(s, client, World.SupplyLines) is null)
            .Select(s =>
            {
                var from = World.CommuneOf(s);
                var productId = s.Production!.Value.ProductId;
                return new SupplierCandidateView(s.Id, World.DisplayNameOf(s), from is null ? "" : NameOf(from),
                    World.Products.FirstOrDefault(p => p.Id == productId)?.Name ?? productId,
                    from is null || from == to ? 0 : simulation.TransportLossBetween(from, to),
                    from is not null && !CanTrade(from, to));
            })
            .OrderBy(c => c.Loss).ThenBy(c => c.Name)
            .ToList();
    }

    /// <summary>
    /// Si deux communes peuvent échanger : l'une des deux a un bâtiment logistique (entrepôt, grenier, silo, dépôt
    /// logistique), ou c'est la même commune (décidé le 20 novembre 2026).
    /// </summary>
    public bool CanTrade(string fromCommuneId, string toCommuneId) =>
        Demos.Domain.Economy.Trade.CanTrade(fromCommuneId, toCommuneId, World.HasLogisticsBuilding);

    /// <summary>Distance maximale, en km, entre un bâtiment d'extraction et sa commune.</summary>
    public double ExtractionMaxDistance => Balance.Current.ExtractionMaxDistance;

    /// <summary>Ressort d'une commune : rayon en km du territoire qu'elle tient.</summary>
    public double CommuneJurisdictionRadius => Balance.Current.CommuneJurisdictionRadius;

    /// <summary>Ressort d'une préfecture : rayon en km autour de son chef-lieu.</summary>
    public double PrefectureJurisdictionRadius => Balance.Current.PrefectureJurisdictionRadius;

    /// <summary>
    /// Les zones de la carte (forêt, terre fertile, pierre, charbon, fer) où se pose un bâtiment neuf de ce type, avec sa
    /// recette de départ ; vide s'il se construit sans emplacement (ou sans carte).
    /// </summary>
    public IReadOnlyList<string> ExtractionZonesFor(string typeId) =>
        World.BuildingTypes.TryGetValue(typeId, out var type) && World.NeedsExtractionSite(typeId, type.DefaultProduction?.ProductId)
            ? ExtractionSites.ZonesFor(typeId, type.DefaultProduction?.ProductId)
            : [];

    /// <summary>Ce qui empêche de poser un bâtiment neuf de ce type à cette position pour cette commune, ou null si c'est permis.</summary>
    public string? ExtractionSiteProblem(string typeId, string communeId, Point2D position, double size = 1) =>
        World.BuildingTypes.TryGetValue(typeId, out var type)
            ? World.ExtractionSiteProblem(typeId, type.DefaultProduction?.ProductId, communeId, position)
                ?? World.ZoneProblem(typeId, type.DefaultProduction?.ProductId, position, SizedOf(typeId, size).Jobs)
            : "type de bâtiment inconnu";

    /// <summary>
    /// Ce qu'apporte et coûte un bâtiment neuf de ce type à une taille choisie (décidé le 20 novembre 2026) : emplois,
    /// places de logement et d'élèves, stockage, matériaux.
    /// </summary>
    public SizedBuildingView SizedOf(string typeId, double size)
    {
        if (!World.BuildingTypes.TryGetValue(typeId, out var type))
            return new SizedBuildingView(0, 0, 0, 0, 0);
        var building = type.Sized(type.Build("aperçu", ""), size);
        var materials = type.ConstructionMaterials(size);
        return new SizedBuildingView(building.JobCapacity, building.HousingPlaces, building.SchoolPlaces, building.StorageCapacity,
            materials.Sum(m => m.Quantity),
            materials.Count == 0 ? "aucune matière" : string.Join(" + ", materials.Select(m =>
                $"{m.Quantity:N0} {(World.Products.FirstOrDefault(p => p.Id == m.ProductId)?.Name.ToLowerInvariant() ?? m.ProductId)}")));
    }

    /// <summary>Le rayon autour d'un bâtiment d'extraction où l'on compte la surface de sa zone, en km.</summary>
    public double ZoneRadius => Balance.Current.ZoneRadius;

    /// <summary>Ce que la zone d'un type supporte, en mots : « 20 emplois par km² ».</summary>
    public string ZoneDensityText(string typeId)
    {
        var kinds = ExtractionZonesFor(typeId);
        return kinds.Count == 0 ? "" : $"{kinds.Min(ZoneCapacity.DensityOf):N0} emplois par km²";
    }

    /// <summary>
    /// D'où viendraient les matériaux d'un chantier de ce type dans cette commune, à cette taille, sans rien dépenser ;
    /// payé par la commune (par défaut) ou par l'État (<paramref name="stateOwned"/>).
    /// </summary>
    public ConstructionPlan? PlanConstruction(string typeId, string communeId, double size, bool stateOwned = false, double projectGrantShare = 0,
        string? grantPrefectureId = null) =>
        World.BuildingTypes.TryGetValue(typeId, out var type) && type.CanBeBuilt
            ? simulation.PlanConstruction(type, communeId, size, stateOwned: stateOwned, projectGrantShare: projectGrantShare,
                grantPrefectureId: grantPrefectureId)
            : null;

    /// <summary>
    /// Vrai si une dotation de projet peut aider ce chantier (décidé le 8 décembre 2026) : chantier communal dont la caisse
    /// de la commune ne peut pas payer seule les matériaux à acheter.
    /// </summary>
    public bool NeedsProjectGrant(string typeId, string communeId, double size, bool stateOwned = false) =>
        World.BuildingTypes.TryGetValue(typeId, out var type) && type.CanBeBuilt
        && simulation.NeedsProjectGrant(type, communeId, size, stateOwned: stateOwned);

    /// <summary>La plus grande part d'un chantier communal que l'État peut payer par une dotation de projet.</summary>
    public double ProjectGrantMaxShare => Simulation.ProjectGrantMaxShare;

    /// <summary>Les préfectures qui peuvent payer une dotation de projet dans cette commune, avec leur caisse.</summary>
    public IReadOnlyList<PrefectureView> PrefecturesAiding(string communeId) =>
        Prefectures().Where(p => simulation.CanPrefectureAid(p.Id, communeId)).ToList();

    /// <summary>
    /// D'où viennent les matériaux d'un chantier, en une ligne : « 220 matériaux : 40 en réserve, 180 pris à Première
    /// commune (2 jours de trajet, 6 perdus en route) ».
    /// </summary>
    public string DescribePlan(ConstructionPlan plan) =>
        plan.Parts.Count == 0
            ? "aucune matière (le chantier se bâtit avec ce qu'il trouve sur place)"
            : string.Join(" ; ", plan.Parts.Select(DescribeMaterial))
              + (plan.Money > 0.5 ? $" ; achats {plan.Money:N0} au trésor" : "");

    /// <summary>D'où vient une matière du chantier : « 200 bois : 150 du stock de l'État, 50 achetés ici ».</summary>
    private string DescribeMaterial(MaterialPlan plan)
    {
        var parts = new List<string>();
        if (plan.FromReserve > 0.5)
            parts.Add($"{plan.FromReserve:N0} en réserve de chantier");
        if (plan.FromState > 0.5)
            parts.Add($"{plan.FromState:N0} du stock de l'État");
        if (plan.BoughtHere > 0.5)
            parts.Add($"{plan.BoughtHere:N0} achetés ici");
        if (plan.OtherCommuneId is { } other && plan.SentFromOther > 0.5)
            parts.Add($"{plan.SentFromOther - plan.LostOnTheWay:N0} pris à {NameOf(other)} ({plan.TravelDays} jour{(plan.TravelDays > 1 ? "s" : "")} de trajet, "
                + $"{plan.LostOnTheWay:N0} perdus en route)");
        var product = World.Products.FirstOrDefault(p => p.Id == plan.ProductId)?.Name.ToLowerInvariant() ?? plan.ProductId;
        return $"{plan.Quantity:N0} {product} : {(parts.Count == 0 ? "rien de disponible" : string.Join(", ", parts))}"
            + (plan.Missing > 0.5 ? $", il en manque {plan.Missing:N0}" : "");
    }

    /// <summary>
    /// Les chantiers en cours : le bâtiment, son type, sa commune, les jours qu'il reste et la durée des travaux (celle du
    /// type ; tant que les matériaux sont en route, il reste plus de jours que cette durée et la progression est nulle).
    /// </summary>
    public IReadOnlyList<ConstructionSiteView> ConstructionSites() => World.ConstructionSites
        .Select(site => new ConstructionSiteView(
            site.Building.Id,
            World.DisplayNameOf(site.Building),
            site.Building.TypeId,
            World.CommuneOf(site.Building),
            site.DaysLeft,
            site.Building.TypeId is { } typeId && World.BuildingTypes.TryGetValue(typeId, out var type) && type.Construction is { } cost
                ? cost.Days
                : site.DaysLeft))
        .ToList();

    /// <summary>Position géographique d'une commune par son identifiant, ou null si non géoréférencée.</summary>
    public Point2D? CommunePosition(string communeId) =>
        World.CommunePositions.TryGetValue(communeId, out var pos) ? pos : null;

    /// <summary>
    /// Extension et bureaucratie : la charge et l'efficacité de chaque entité politique (État, préfectures, communes),
    /// calculées le matin de la journée, de la plus large à la plus étroite.
    /// </summary>
    public IReadOnlyList<EntityLoadView> EntityLoads()
    {
        var extension = World.Extension;
        var state = World.Structures.Values.FirstOrDefault(s => s.IsNational);
        return World.Structures.Values
            .Where(s => s.Kind == StructureKind.PoliticalEntity)
            .OrderBy(s => s.Level)
            .ThenBy(s => s.Name)
            .Select(entity =>
            {
                var load = extension.Loads.GetValueOrDefault(entity.Id);
                return new EntityLoadView(
                    entity.Id,
                    entity.Name,
                    entity.Level!.Value,
                    entity.ParentId,
                    load?.CountedPopulation ?? 0,
                    load?.DirectBuildings ?? 0,
                    load?.AutonomousBuildings ?? 0,
                    load?.Charge ?? 0,
                    load?.Efficiency ?? 1,
                    state is null ? 0 : extension.LevelsBetween(state.Id, entity),
                    state is null ? 1 : extension.EfficiencyFor(state.Id, entity));
            })
            .ToList();
    }

    /// <summary>Les préfectures : ce qu'elles regroupent, leur chef-lieu, leur bâtiment (ou son chantier) et ce qu'il coûte.</summary>
    public IReadOnlyList<PrefectureView> Prefectures() => World.Structures.Values
        .Where(s => s.IsPrefecture)
        .OrderBy(s => s.Name)
        .Select(prefecture =>
        {
            var building = World.Structures.Values.FirstOrDefault(s => s.ParentId == prefecture.Id && s.TypeId == Simulation.PrefectureTypeId);
            var site = World.ConstructionSites.FirstOrDefault(s => s.Building.ParentId == prefecture.Id && s.Building.TypeId == Simulation.PrefectureTypeId);
            var seat = prefecture.SeatId is { } seatId ? World.Structures.GetValueOrDefault(seatId) : null;
            var jobs = building?.JobCapacity ?? site?.Building.JobCapacity ?? 0;
            var wageBill = building is not null ? Staffing.WageBillPerJob(building) * building.Jobs : 0;
            return new PrefectureView(
                prefecture.Id,
                prefecture.Name,
                prefecture.ParentId,
                prefecture.SeatId,
                seat?.Name,
                World.Structures.Values.Where(s => s.ParentId == prefecture.Id && s.Kind == StructureKind.PoliticalEntity)
                    .Select(s => s.Id).ToList(),
                building?.Id,
                site?.DaysLeft ?? 0,
                jobs,
                wageBill,
                World.PrefectureStaffingOf(prefecture.Id),
                World.PrefectureFundBalanceOf(prefecture.Id),
                World.PrefectureResidents(prefecture.Id),
                building is null ? 0 : World.Budget.Current[BudgetItem.Prefectures] / 12 * World.PrefectureResidents(prefecture.Id));
        })
        .ToList();

    /// <summary>Ce que coûte une préfecture : sa fondation, ses emplois, et le rattachement d'une entité.</summary>
    public PrefectureCostView PrefectureCost()
    {
        var settings = Balance.Current;
        var type = World.BuildingTypes.GetValueOrDefault(Simulation.PrefectureTypeId);
        return new PrefectureCostView(
            type?.Construction?.ProductId,
            type?.Construction?.Quantity ?? 0,
            type?.Construction?.Days ?? 0,
            settings.PrefectureLegitimacyCost,
            settings.AttachLegitimacyCost * Simulation.NationCostScaleOf(World),
            settings.PrefectureMinimumMembers,
            type?.Jobs ?? 0,
            settings.PrefectureJobsPerEntity,
            type is null ? 0 : Staffing.WageBillPerJob(type));
    }

    /// <summary>Vrai si l'entité peut être rattachée là, sans compter la légitimité (voir <see cref="Simulation.CanAttach"/>).</summary>
    public bool CanAttach(string entityId, string newParentId) => simulation.CanAttach(entityId, newParentId);

    private CommuneView DescribeCommune(Structure commune)
    {
        var jobs = World.Structures.Values
            .Where(s => s.Jobs > 0 && World.CommuneOf(s) == commune.Id)
            .ToList();
        var storage = World.StorageOf(commune.Id);
        var laws = World.LawBook;

        return new CommuneView(
            commune.Id,
            commune.Name,
            World.Residents(commune.Id),
            World.HousingPlaces(commune.Id),
            jobs.Sum(s => World.Workers.GetValueOrDefault(s.Id)),
            jobs.Sum(s => s.Jobs),
            World.PollutionByCommune.GetValueOrDefault(commune.Id),
            World.IsGhostTown(commune.Id),
            World.CommuneFundBalanceOf(commune.Id),
            World.CommuneTaxRateOf(commune.Id),
            storage.Stored.Values.Sum(),
            World.StorageCapacity(commune.Id),
            new Dictionary<string, double>(World.StockOf(commune.Id)),
            new Dictionary<string, double>(World.StateHoldingsOf(commune.Id)),
            new Dictionary<string, double>(World.CommuneHoldingsOf(commune.Id)),
            World.Classes.Where(c => c.CommuneId == commune.Id && c.Population > 0).Select(c => new SocialClassView(
                c.Id, c.Name, c.Population, c.Wealth, c.NeedsSatisfaction, c.HousingCoverage, c.Adhesion,
                c.EducationPoints, c.AdvancedEducationPoints, c.Rank, laws.TaxFactorOf(c), c.SeasonTaxes,
                Enum.GetValues<IdeologicalAxis>().Select(axis => new Orientation(axis, c.Ideology[axis])).ToList(),
                c.Ideology.Name, c.UnemployedMembers, c.SeasonIncome, c.SeasonMoneyShortfall, c.SeasonSupplyShortage,
                c.HousingPlaceShortage, c.WealthPerMember,
                c.Employment.Where(e => e.Value > 0).OrderByDescending(e => e.Value)
                    .Select(e => new WorkplaceView(e.Key, NameOf(e.Key), c.Population * e.Value)).ToList(),
                PossessionsOf(c),
                c.NeedDetails,
                c.LawStances.Select(s => new LawStanceView(s.Key, World.Laws.FirstOrDefault(l => l.Id == s.Key)?.Name ?? s.Key,
                    s.Value.Share, s.Value.Applicable)).OrderBy(s => s.Share).ToList(),
                c.SeasonTaxRate,
                c.WealthPerMemberLastSeason)).ToList());
    }

    /// <summary>Les objets durables d'un groupe, besoin par besoin : ce qu'il possède, ce qu'il vise, ce qui s'use par jour.</summary>
    private List<PossessionView> PossessionsOf(Demos.Domain.Population.SocialClass socialClass) =>
        (Balance.Current.PossessionByRank.GetValueOrDefault(socialClass.Rank) ?? [])
        .Select(need =>
        {
            var products = World.Products.Where(p => p.Need == need.Key && p.IsDurable).ToList();
            return new PossessionView(need.Key.Id,
                products.Sum(p => socialClass.Possessions.QuantityOf(p.Id)),
                socialClass.Population * need.Value,
                products.Sum(p => socialClass.Possessions.QuantityOf(p.Id) / p.UsageDays!.Value));
        })
        .Where(p => p.Target > 0)
        .ToList();

    /// <summary>
    /// Les structures emboîtées, de l'État (la racine) aux communes, puis à leurs organismes et bâtiments, chacune
    /// avec les lois créées chez elle.
    /// </summary>
    public IReadOnlyList<StructureNode> StructureTree() =>
        World.Structures.Values.Where(s => s.IsNational).Select(DescribeNode).ToList();

    /// <summary>
    /// Ce qu'une structure contient dans l'arbre. Les bâtiments confiés à l'organisme d'une commune sont sous lui ; ceux d'un
    /// organisme de préfecture ou du pays restent sous leur commune.
    /// </summary>
    private IEnumerable<Structure> ChildrenOf(Structure structure) => structure.Kind == StructureKind.Organization
        ? World.BuildingsOfOrganization(structure.Id).Where(b => b.ParentId == structure.ParentId)
        : World.Structures.Values.Where(s => s.ParentId == structure.Id
            && !(s.OrganizationId is { } id && id != s.Id && World.Structures.GetValueOrDefault(id)?.ParentId == structure.Id));

    private StructureNode DescribeNode(Structure structure) => new(
        structure.Id,
        World.DisplayNameOf(structure),
        structure.Kind switch
        {
            StructureKind.PoliticalEntity => structure.Level switch
            {
                EntityLevel.State => StructureNodeKind.State,
                EntityLevel.Prefecture => StructureNodeKind.Prefecture,
                _ => StructureNodeKind.Commune,
            },
            StructureKind.Organization => StructureNodeKind.Organization,
            _ => StructureNodeKind.Building,
        },
        World.Laws.Where(l => l.StructureId == structure.Id).Select(DescribeLaw).ToList(),
        ChildrenOf(structure).Select(DescribeNode).ToList(),
        structure.Ownership,
        structure.TypeId is { } typeId && World.BuildingTypes.TryGetValue(typeId, out var type) ? type.Category : null,
        structure.TypeId,
        structure.Production?.ProductId,
        structure.StateOwned);

    /// <summary>
    /// Les lois qui s'appliquent à une structure : une loi créée dans une structure s'applique à tout ce qu'elle
    /// contient. De la plus large (l'État) à la structure elle-même.
    /// </summary>
    public IReadOnlyList<LawView> LawsApplyingTo(string structureId)
    {
        var chain = new List<string>();
        for (var current = World.Structures.GetValueOrDefault(structureId); current is not null;
             current = current.ParentId is { } parentId ? World.Structures.GetValueOrDefault(parentId) : null)
            chain.Insert(0, current.Id);

        return chain.SelectMany(id => World.Laws.Where(l => l.StructureId == id)).Select(DescribeLaw).ToList();
    }

    private LawView DescribeLaw(Law law)
    {
        var book = World.LawBook;
        var bricks = law.Bricks.Select(setting => DescribeBrick(book, law, setting)).ToList();
        return new LawView(
            law.Id,
            law.Name,
            law.StructureId,
            World.Structures.TryGetValue(law.StructureId, out var structure) ? structure.Name : law.StructureId,
            bricks.SelectMany(b => b.Poles).Distinct().ToList(),
            law.Domain,
            World.LawCatalogue.DomainOf(law.Domain)?.Regalian == true && structure is { IsNational: false },
            bricks);
    }

    private static BrickView DescribeBrick(LawBook book, Law law, BrickSetting setting)
    {
        var movement = book.MovementOf(law, setting);
        return new BrickView(
            setting.Brick,
            movement?.Brick.Name ?? setting.Brick,
            setting.Subject,
            setting.Value,
            movement?.Reference ?? setting.Value,
            movement?.Intensity ?? 0,
            setting.Locked,
            movement is { Intensity: > 0 } m ? m.Poles.ToList() : []);
    }

    /// <summary>Les modèles de lois du catalogue, à proposer dans le menu des modèles.</summary>
    public IReadOnlyList<LawTemplate> LawTemplates() => World.LawCatalogue.Templates.ToList();

    /// <summary>Toutes les lois en vigueur, de tous les niveaux (le code civil).</summary>
    public IReadOnlyList<LawView> Laws() => World.Laws.Select(DescribeLaw).ToList();

    /// <summary>Les briques du catalogue : famille, bornes, valeur par défaut, poids et description de chaque curseur.</summary>
    public IReadOnlyList<BrickDefinition> LawBricks() => World.LawCatalogue.Bricks.ToList();

    /// <summary>Les domaines du droit, avec ceux qui sont régaliens.</summary>
    public IReadOnlyList<LawDomain> LawDomains() => World.LawCatalogue.Domains.ToList();

    /// <summary>Les brouillons de la commission des lois, avec leur coût s'ils étaient votés maintenant.</summary>
    public IReadOnlyList<LawDraftView> LawDrafts() => World.LawCommission.Drafts
        .Select(d => new LawDraftView(d.Id, d.Kind, DescribeLaw(d.Law), new Dictionary<Orientation, double>(simulation.CostOf(d.Id)), false))
        .ToList();

    /// <summary>Les changements votés, en attente du 1er du mois, avec ce qu'ils ont coûté.</summary>
    public IReadOnlyList<LawDraftView> VotedLawChanges() => World.LawCommission.Voted
        .Select(v => new LawDraftView(v.Draft.Id, v.Draft.Kind, DescribeLaw(v.Draft.Law), new Dictionary<Orientation, double>(v.Paid), true))
        .ToList();
}

public enum StructureNodeKind
{
    State,
    Commune,
    Organization,
    Building,

    /// <summary>Entité intermédiaire entre l'État et les communes ; contient des communes ou des préfectures.</summary>
    Prefecture,
}

/// <summary>
/// Une structure dans l'arbre de l'État, ses lois, ce qu'elle contient, son propriétaire (État, SCOP ou privé) et, pour
/// un bâtiment, la catégorie de son type (Extraction, Production…).
/// </summary>
public sealed record StructureNode(
    string Id,
    string Name,
    StructureNodeKind Kind,
    IReadOnlyList<LawView> Laws,
    IReadOnlyList<StructureNode> Children,
    Ownership Ownership,
    string? Category = null,
    string? TypeId = null,
    string? ProductId = null,
    bool StateOwned = false);

/// <summary>
/// Une loi vue par le joueur : où elle a été créée, ses pôles idéologiques (ceux de ses briques, selon le sens de leurs
/// curseurs), son domaine, la marque d'une loi régalienne votée sous l'État, et ses briques.
/// </summary>
public sealed record LawView(
    string Id,
    string Name,
    string StructureId,
    string StructureName,
    IReadOnlyList<Orientation> Orientations,
    string Domain = "",
    bool RegalianBelowState = false,
    IReadOnlyList<BrickView>? Bricks = null);

/// <summary>Une brique d'une loi : son sujet, son curseur, la valeur héritée des niveaux au-dessus, son écart et ses pôles.</summary>
public sealed record BrickView(
    string Id,
    string Name,
    LawSubject Subject,
    double Value,
    double Reference,
    double Intensity,
    bool Locked,
    IReadOnlyList<Orientation> Poles);

/// <summary>Un brouillon de la commission, ou un changement voté en attente du 1er du mois, et son coût par pôle.</summary>
public sealed record LawDraftView(
    string Id,
    LawChangeKind Kind,
    LawView Law,
    IReadOnlyDictionary<Orientation, double> Cost,
    bool Voted);

/// <summary>Les ressources d'une commune : sa caisse et ses produits stockés, par propriétaire.</summary>
public sealed record CommuneResourcesView(string CommuneId, string CommuneName, double Fund, IReadOnlyList<ResourceLineView> Products);

/// <summary>Un produit stocké dans une commune : au stock de l'État, à celui de la commune, et au privé et aux SCOP.</summary>
public sealed record ResourceLineView(string ProductId, double State, double Commune, double Private)
{
    public double Total => State + Commune + Private;
}

/// <summary>Une commune vue par le joueur, à un instant donné.</summary>
public sealed record CommuneView(
    string Id,
    string Name,
    double Residents,
    int HousingPlaces,
    double JobsFilled,
    int Jobs,
    double PollutionPerResident,
    bool IsGhostTown,
    double Fund,
    double TaxRate,
    double Stored,
    int StorageCapacity,
    IReadOnlyDictionary<string, double> Stock,
    IReadOnlyDictionary<string, double> StateStock,
    IReadOnlyDictionary<string, double> CommuneStock,
    IReadOnlyList<SocialClassView> Classes);

/// <summary>
/// Un chantier en cours : le bâtiment à venir, son type, sa commune, les jours qu'il reste et la durée des travaux du type
/// (16 décembre 2026 : progression sur la carte).
/// </summary>
public sealed record ConstructionSiteView(string BuildingId, string Name, string? TypeId, string? CommuneId, int DaysLeft, int WorkDays)
{
    /// <summary>La part des travaux faite, de 0 à 1 (0 tant que les matériaux sont en route).</summary>
    public double Progress => WorkDays <= 0 ? 0 : System.Math.Clamp(1 - (double)DaysLeft / WorkDays, 0, 1);
}

/// <summary>
/// Un groupe local (une classe dans sa commune) vu par le joueur, à un instant donné : son rang, le multiplicateur de
/// son impôt fixé par les lois (1,5 = +50 %), et les impôts (État et commune) payés depuis le début de la saison ; son
/// idéologie (un pôle par axe, et son nom), ses chômeurs, ses revenus de la saison, la part moyenne de ses besoins non
/// couverte faute d'argent et faute de produits depuis le début de la saison, la part de ses membres sans logement faute
/// de places, sa richesse par membre et ses lieux de travail.
/// </summary>
public sealed record SocialClassView(
    string Id,
    string Name,
    long Population,
    double Wealth,
    double NeedsSatisfaction,
    double HousingCoverage,
    double Adhesion,
    double EducationPoints,
    double AdvancedEducationPoints,
    Rank Rank = Rank.Workers,
    double TaxFactor = 1,
    double SeasonTaxes = 0,
    IReadOnlyList<Orientation>? Poles = null,
    string IdeologyName = "",
    double Unemployed = 0,
    double SeasonIncome = 0,
    double MoneyShortfall = 0,
    double SupplyShortage = 0,
    double HousingPlaceShortage = 0,
    double WealthPerMember = 0,
    IReadOnlyList<WorkplaceView>? Workplaces = null,
    IReadOnlyList<PossessionView>? Possessions = null,
    IReadOnlyDictionary<string, NeedRecord>? NeedDetails = null,
    IReadOnlyList<LawStanceView>? LawStances = null,
    double SeasonTaxRate = 0,
    double? WealthPerMemberLastSeason = null);

/// <summary>
/// Une loi en vigueur jugée par un groupe au dernier jour (décidé le 21 novembre 2026) : la part qu'il en accepte et le
/// poids de son jugement (ce que la loi pèse pour lui) ; les plus rejetées d'abord.
/// </summary>
public sealed record LawStanceView(string LawId, string LawName, double Share, double Weight);

/// <summary>
/// Les objets durables d'un groupe pour un besoin (décidé le 20 novembre 2026) : ce qu'il possède, sa possession visée
/// (membres × possession par personne) et ce qui s'use par jour, en tout pour le groupe.
/// </summary>
public sealed record PossessionView(string NeedId, double Owned, double Target, double WearPerDay);

/// <summary>Un lieu de travail d'un groupe local : la structure et le nombre de membres qui y travaillent.</summary>
public sealed record WorkplaceView(string StructureId, string Name, double Members);

/// <summary>
/// Extension d'une entité politique vue par le joueur : ce qu'elle gère (population comptée, bâtiments publics en
/// direct, bâtiments autonomes), sa charge (1 = la limite de ce qu'elle gère sans perte) et son efficacité propre ; puis
/// les préfectures traversées depuis l'État et l'efficacité qu'ont ici les décisions de l'État.
/// </summary>
public sealed record EntityLoadView(
    string Id,
    string Name,
    EntityLevel Level,
    string? ParentId,
    double CountedPopulation,
    int DirectBuildings,
    int AutonomousBuildings,
    double Charge,
    double Efficiency,
    int PrefecturesFromState,
    double StateEfficiencyHere);

/// <summary>
/// Une préfecture vue par le joueur : son parent, son chef-lieu, les entités qu'elle contient, son bâtiment (null tant
/// qu'il est en chantier, avec les jours restants), ses emplois et ses salaires par jour (payés par le trésor).
/// </summary>
/// <param name="Staffing">Part des postes pourvus au siège (0 en chantier) : à 0, la préfecture ne soulage pas l'État.</param>
/// <param name="Fund">Sa caisse, qui paie ses routes et l'aide aux chantiers de ses communes.</param>
/// <param name="Residents">Les habitants de ses communes, à toute profondeur.</param>
/// <param name="MonthlyGrant">La dotation que l'État lui verse chaque mois (0 tant que le siège est en chantier).</param>
public sealed record PrefectureView(
    string Id,
    string Name,
    string? ParentId,
    string? SeatId,
    string? SeatName,
    IReadOnlyList<string> MemberIds,
    string? BuildingId,
    int ConstructionDaysLeft,
    int Jobs,
    double DailyWages,
    double Staffing = 0,
    double Fund = 0,
    double Residents = 0,
    double MonthlyGrant = 0);

/// <summary>
/// Coût d'une préfecture : matériaux et durée du chantier, légitimité de fondation et de rattachement, nombre minimal
/// d'entités, emplois (de base et par entité contenue) et salaires par emploi productif et par jour.
/// </summary>
public sealed record PrefectureCostView(
    string? MaterialProductId,
    double MaterialQuantity,
    int ConstructionDays,
    double FoundingLegitimacy,
    double AttachLegitimacy,
    int MinimumMembers,
    int BaseJobs,
    int JobsPerEntity,
    double WageBillPerJob);

/// <summary>Ce qui circule entre deux communes en un mois (produits, dans les deux sens) et la perte de transport entre elles.</summary>
public sealed record TradeFlowView(string A, string B, double MonthlyQuantity, double Loss);

/// <summary>
/// Un bâtiment de la chaîne de production d'une commune : son produit (et le besoin des habitants qu'il couvre, s'il y
/// en a un), ses matières, ses travailleurs de production, sa production du dernier jour, et la part de sa production
/// que ses matières (<see cref="SupplyShare"/>) et son énergie (<see cref="EnergyShare"/>) ont permise.
/// </summary>
public sealed record ChainBuildingView(
    string Id,
    string Name,
    Ownership Ownership,
    string ProductId,
    string ProductName,
    string? NeedId,
    IReadOnlyList<ChainInputView> Inputs,
    double Workers,
    double ProducedToday,
    double SupplyShare,
    double EnergyShare,
    bool FuelsBuildings = false,
    string? TypeId = null,
    string? Category = null);

/// <summary>Où se trouve un autre bâtiment ou une autre commune : la même commune, une autre de la même préfecture, une autre préfecture.</summary>
public enum PlaceRelation
{
    SameCommune,
    OtherCommune,
    OtherPrefecture,
}

/// <summary>
/// La sorte d'un bout de flux : une ligne d'approvisionnement, un bâtiment qui passe par le marché de la commune, les
/// habitants (un besoin), les autres communes (échanges), ou aucun producteur.
/// </summary>
public enum FlowKind
{
    Line,
    Market,
    Habitants,
    Export,
    Missing,
}

/// <summary>
/// Un bout de flux d'un bâtiment : l'autre bâtiment (ou null : habitants, autres communes, aucun producteur), son nom,
/// son propriétaire, le produit, un détail (pour les habitants : l'identifiant du besoin), et où il se trouve.
/// </summary>
public sealed record FlowEndView(string? StructureId, string Name, Ownership? Ownership, string ProductName, string Detail,
    PlaceRelation Relation, FlowKind Kind, bool Blocked = false);

/// <summary>
/// Les réglages d'achat et de vente d'un bâtiment public, si les lois lui permettent de refuser les entreprises privées
/// et les SCOP, s'il a une recette, et combien de lignes d'approvisionnement le livrent.
/// </summary>
public sealed record SupplySettingsView(SupplySettings Settings, bool MayRefusePrivate, bool MayRefuseCooperative, bool HasRecipe, int IncomingLines);

/// <summary>D'où viennent les matières d'un bâtiment et où part sa production.</summary>
public sealed record BuildingFlowView(string BuildingId, string CommuneId, string? ProductId, IReadOnlyList<FlowEndView> Sources,
    IReadOnlyList<FlowEndView> Destinations, bool HasMaterials);

/// <summary>Un bâtiment sans recette et ce qu'il offre : places de logement, places d'école, capacité de stockage.</summary>
public sealed record PlainBuildingView(string Id, string Name, Ownership Ownership, int HousingPlaces, int SchoolPlaces, int StorageCapacity, string? TypeId = null, string? Category = null);

/// <summary>
/// Une matière d'une recette : par unité produite, ce qu'il en faudrait à plein régime par jour, le stock de la commune,
/// et la réserve du bâtiment (livrée par ses lignes d'approvisionnement).
/// </summary>
public sealed record ChainInputView(string ProductId, string ProductName, double PerUnit, double NeededPerDay, double Stock, double Reserved = 0);

/// <summary>
/// Une ligne d'approvisionnement vue par le joueur : le fournisseur et le client (avec leurs communes), le produit, la
/// part de la production envoyée, ce qui est arrivé le dernier jour, la perte de transport (0 dans la même commune) et
/// si elle livre (la recette du client utilise encore le produit ; <see cref="MissingLogistics"/> : entre deux communes dont
/// aucune n'a de bâtiment logistique, elle ne livre pas).
/// </summary>
public sealed record SupplyLineView(
    string Id,
    string SupplierId,
    string SupplierName,
    string SupplierCommune,
    string ClientId,
    string ClientName,
    string ClientCommune,
    string ProductName,
    double Share,
    double DeliveredLastDay,
    double Loss,
    bool IsActive,
    bool MissingLogistics = false);

/// <summary>
/// La capacité d'envoi d'une commune : par jour (bâtiments et charrettes), utilisée le dernier jour, la part des
/// charrettes, et les bâtiments qui la donnent.
/// </summary>
public sealed record ShippingCapacityView(double PerDay, double UsedLastDay, double FromCarts, IReadOnlyList<string> Buildings);

/// <summary>Un bâtiment neuf à une taille choisie : ses emplois, ses places, son stockage et son coût en matériaux.</summary>
public sealed record SizedBuildingView(int Jobs, int HousingPlaces, int SchoolPlaces, int StorageCapacity, double Materials,
    string MaterialsText = "");

/// <summary>Les charrettes d'une commune : voulues, en service, leur durée d'usage et leur prix.</summary>
public sealed record CartsView(int Wanted, double InService, double UsageDays, double Price);

/// <summary>
/// Un chargement en route entre deux communes : le produit, la quantité (après la perte en route), d'où et vers où, le
/// jour du départ et celui de l'arrivée, et le bâtiment client s'il vient d'une ligne d'approvisionnement.
/// </summary>
public sealed record ShipmentView(string ProductName, double Quantity, string OriginName, string DestinationName,
    DateOnly DepartedOn, DateOnly ArrivesOn, string? ClientName);

/// <summary>
/// Un fournisseur possible pour un client : un bâtiment public qui produit une de ses matières, et la perte en route ;
/// <see cref="MissingLogistics"/> si aucune des deux communes n'a de bâtiment logistique (la ligne ne livrerait pas encore).
/// </summary>
public sealed record SupplierCandidateView(string Id, string Name, string CommuneName, string ProductName, double Loss, bool MissingLogistics = false);

/// <summary>
/// Un produit dans une commune, en totaux depuis le début de la partie : produit, utilisé, envoyé vers une autre commune,
/// perdu au stockage (<see cref="Lost"/>), perdu en route depuis cette commune (<see cref="LostInTransit"/>, une part de
/// l'envoyé) ; ce qui est parti de la commune et encore en route (<see cref="InTransit"/>, au moment du relevé) ; et son
/// stock et son prix du moment.
/// </summary>
public sealed record ProductFlowView(
    string CommuneId,
    string ProductId,
    string ProductName,
    double Produced,
    double Used,
    double Sent,
    double Lost,
    double LostInTransit,
    double InTransit,
    double Stock,
    double Price);
