using Demos.Domain.Politics;

namespace Demos.Domain.Economy;

/// <summary>Sorte de stockage : ce qu'un bâtiment de stockage accepte.</summary>
public enum StorageKind
{
    /// <summary>Accepte tous les produits (le camp de base, le dépôt logistique).</summary>
    General,

    /// <summary>Produits alimentaires et périssables seulement (le grenier).</summary>
    Food,

    /// <summary>Produits non alimentaires et non périssables seulement (l'entrepôt).</summary>
    NonFood,

    /// <summary>Un seul produit, choisi pour le bâtiment (un silo à pierre, par exemple).</summary>
    Specific,

    /// <summary>
    /// Le stock propre d'un bâtiment de production (décidé le 28 novembre 2026) : sa seule production, qui y dure sa durée
    /// de base. Pas une sorte de bâtiment du catalogue : le jeu le donne à chaque bâtiment qui produit.
    /// </summary>
    Own,
}

/// <summary>Ce que le stockage d'une commune contient, bâtiment par bâtiment et produit par produit.</summary>
public sealed class StorageAllocation
{
    private readonly Dictionary<string, Dictionary<string, double>> _byBuilding = [];
    private readonly Dictionary<string, double> _freeByBuilding = [];
    private readonly List<Structure> _buildings;
    private readonly Func<string, ProductDefinition?> _productOf;

    internal StorageAllocation(List<Structure> buildings, Func<string, ProductDefinition?> productOf)
    {
        _buildings = buildings;
        _productOf = productOf;
        foreach (var building in buildings)
        {
            _byBuilding[building.Id] = [];
            _freeByBuilding[building.Id] = building.StorageCapacity;
        }
    }

    /// <summary>Quantité de chaque produit rangée dans un bâtiment.</summary>
    public IReadOnlyDictionary<string, double> In(string buildingId) =>
        _byBuilding.TryGetValue(buildingId, out var contents) ? contents : new Dictionary<string, double>();

    /// <summary>Quantité de chaque produit qui a trouvé une place dans la commune.</summary>
    public Dictionary<string, double> Stored { get; } = [];

    /// <summary>Place encore libre pour un produit, en tenant compte des sortes de stockage et des limites.</summary>
    public double FreeFor(string productId) => _buildings
        .Where(b => Storage.Accepts(b, _productOf(productId), productId))
        .Sum(b => Math.Min(_freeByBuilding[b.Id], Storage.LimitOf(b, productId) - In(b.Id).GetValueOrDefault(productId)));

    internal void Put(Structure building, string productId, double quantity)
    {
        var contents = _byBuilding[building.Id];
        contents[productId] = contents.GetValueOrDefault(productId) + quantity;
        _freeByBuilding[building.Id] -= quantity;
        Stored[productId] = Stored.GetValueOrDefault(productId) + quantity;
    }

    internal double FreeIn(Structure building) => _freeByBuilding[building.Id];

    internal IEnumerable<Structure> Buildings => _buildings;
}

/// <summary>
/// Une commune ne garde que ce que ses bâtiments de stockage contiennent : tous les produits de son marché, ceux
/// des classes comme ceux de l'État. Chaque bâtiment n'accepte que sa sorte de produits (général, alimentaire, non
/// alimentaire, ou un produit précis), et peut limiter la quantité de chaque produit (sans limite par défaut).
/// Les produits sont rangés d'abord dans les stockages spécifiques, puis alimentaires et non alimentaires, puis
/// généraux. En fin de journée, ce qui n'a pas trouvé de place est perdu. Les produits périssables (pain, farine,
/// alcool…) se perdent aussi peu à peu : chaque jour, un bâtiment en perd 1 ÷ leur durée de vie, durée qui est
/// triplée dans un stockage spécifique et doublée dans un grenier. Un produit qui ne se stocke pas d'ordinaire (l'eau)
/// n'entre que dans un stockage fait pour lui (le château d'eau) ; sinon il est perdu le soir même. Les produits déjà
/// chez les habitants ne comptent pas.
/// </summary>
public static class Storage
{
    /// <summary>La place de stockage d'une commune : ses bâtiments de stockage et le stock propre de ses bâtiments de production.</summary>
    public static int CapacityOf(string communeId, IReadOnlyDictionary<string, Structure> structures, IReadOnlyList<ProductDefinition>? products = null) =>
        StorageBuildings(communeId, structures, products).Sum(s => s.StorageCapacity);

    public static bool Accepts(Structure building, ProductDefinition? product, string productId) => building.StorageKind switch
    {
        // Ce qui ne se stocke pas d'ordinaire (l'eau) n'entre que dans un stockage fait pour lui (le château d'eau).
        _ when product is { Stockable: false } => building.StorageKind == StorageKind.Specific && building.StorageProductId == productId,
        StorageKind.Food => IsFood(product),
        StorageKind.NonFood => !IsFood(product),
        StorageKind.Specific or StorageKind.Own => building.StorageProductId == productId,
        _ => true,
    };

    /// <summary>Ce que le grenier accepte : ce qui nourrit, et tout ce qui se périme.</summary>
    public static bool IsFood(ProductDefinition? product) => product is not null && (product.Need == NeedCategory.Food || product.IsPerishable);

    /// <summary>Durée de vie d'un produit périssable dans un bâtiment : triplée en stockage spécifique, doublée au grenier.</summary>
    public static double ShelfLifeIn(Structure building, ProductDefinition product) =>
        (product.ShelfLifeDays ?? double.PositiveInfinity) * building.StorageKind switch
        {
            StorageKind.Specific => 3,
            StorageKind.Food => 2,
            _ => 1,
        };

    public static double LimitOf(Structure building, string productId) =>
        building.StorageLimits is { } limits && limits.TryGetValue(productId, out var limit) ? limit : double.PositiveInfinity;

    /// <summary>Range les produits présents dans les bâtiments de stockage de la commune.</summary>
    public static StorageAllocation Allocate(
        string communeId,
        IReadOnlyDictionary<string, Structure> structures,
        IReadOnlyList<ProductDefinition> products,
        IReadOnlyDictionary<string, double> held)
    {
        ProductDefinition? ProductOf(string id) => products.FirstOrDefault(p => p.Id == id);

        var buildings = StorageBuildings(communeId, structures, products)
            .OrderBy(b => b.StorageKind switch { StorageKind.Own => 0, StorageKind.Specific => 0, StorageKind.General => 2, _ => 1 })
            .ToList();
        var allocation = new StorageAllocation(buildings, ProductOf);
        var remaining = held.Where(h => h.Value > 0).ToDictionary(h => h.Key, h => h.Value);

        foreach (var building in buildings)
        {
            // Plusieurs passes : la place laissée par un produit limité revient aux autres.
            for (var pass = 0; pass < 5; pass++)
            {
                var free = allocation.FreeIn(building);
                var rooms = remaining
                    .Where(r => r.Value > 1e-9 && Accepts(building, ProductOf(r.Key), r.Key))
                    .ToDictionary(r => r.Key, r => Math.Min(r.Value, LimitOf(building, r.Key) - allocation.In(building.Id).GetValueOrDefault(r.Key)))
                    .Where(r => r.Value > 1e-9)
                    .ToList();
                var totalRoom = rooms.Sum(r => r.Value);
                if (free <= 1e-9 || totalRoom <= 1e-9)
                    break;

                foreach (var (productId, room) in rooms)
                {
                    var put = Math.Min(room, free * room / totalRoom);
                    allocation.Put(building, productId, put);
                    remaining[productId] -= put;
                }
            }
        }

        return allocation;
    }

    /// <summary>
    /// Fin de journée : ce qui n'a pas trouvé de place dans le stockage de chaque commune est perdu, produit par
    /// produit, et les produits périssables perdent une part selon leur durée de vie dans le bâtiment qui les garde.
    /// Renvoie le rangement de chaque commune, pour l'affichage.
    /// </summary>
    public static Dictionary<string, StorageAllocation> ApplyDaily(
        IEnumerable<string> communeIds,
        IReadOnlyDictionary<string, Structure> structures,
        IReadOnlyList<ProductDefinition> products,
        Func<string, Market> marketOf)
    {
        var result = new Dictionary<string, StorageAllocation>();
        foreach (var communeId in communeIds)
        {
            var market = marketOf(communeId);
            var held = new Dictionary<string, double>(market.Contents);
            var allocation = Allocate(communeId, structures, products, held);

            foreach (var (productId, quantity) in held)
            {
                // Ce qui a trouvé une place, moins ce qui se périme dans chaque bâtiment.
                var stored = allocation.Stored.GetValueOrDefault(productId);
                if (products.FirstOrDefault(p => p.Id == productId) is { IsPerishable: true } product)
                {
                    foreach (var building in allocation.Buildings)
                        stored -= allocation.In(building.Id).GetValueOrDefault(productId) / ShelfLifeIn(building, product);
                }

                var kept = quantity > 0 ? Math.Clamp(stored / quantity, 0, 1) : 1;
                if (kept >= 1)
                    continue;

                market.Keep(productId, kept);
            }

            result[communeId] = allocation;
        }

        return result;
    }

    /// <summary>
    /// Un stock gardé hors des bâtiments de stockage (réserve d'une ligne d'approvisionnement, réserve de combustible,
    /// réserve de chantier, produits reçus en nature par les habitants ; décidé le 20 novembre 2026) : il ne prend pas
    /// de place, mais ses produits périssables se périment comme dans un stockage général, de 1 ÷ leur durée de vie de
    /// base chaque jour. Renvoie ce qui s'est perdu, par produit.
    /// </summary>
    public static Dictionary<string, double> SpoilOutsideStorage(Inventory stock, IReadOnlyList<ProductDefinition> products)
    {
        var lost = new Dictionary<string, double>();
        foreach (var (productId, quantity) in stock.Contents.ToList())
        {
            if (quantity <= 0 || products.FirstOrDefault(p => p.Id == productId) is not { IsPerishable: true } product)
                continue;

            var share = Math.Min(1, 1 / product.ShelfLifeDays!.Value);
            stock.Keep(productId, 1 - share);
            lost[productId] = quantity * share;
        }

        return lost;
    }

    /// <summary>
    /// Les stockages d'une commune : ses bâtiments de stockage, puis le stock propre de chaque bâtiment qui produit et n'a
    /// pas déjà de stockage (décidé le 28 novembre 2026) : <see cref="BalanceSettings.OwnStockDays"/> jours de sa production
    /// à plein régime, pour son seul produit (s'il se stocke).
    /// </summary>
    private static IEnumerable<Structure> StorageBuildings(string communeId, IReadOnlyDictionary<string, Structure> structures,
        IReadOnlyList<ProductDefinition>? products = null)
    {
        foreach (var structure in structures.Values.Where(s => Communes.CommuneOf(s, structures) == communeId))
        {
            if (structure.StorageCapacity > 0)
                yield return structure;
            else if (OwnStockOf(structure, products) is { } own)
                yield return own;
        }
    }

    /// <summary>Le stock propre d'un bâtiment de production, comme un stockage de son seul produit ; null s'il n'en a pas.</summary>
    public static Structure? OwnStockOf(Structure building, IReadOnlyList<ProductDefinition>? products = null)
    {
        if (building.Kind != StructureKind.Building || building.Production is not { } recipe || building.JobCapacity <= 0)
            return null;
        if (products?.FirstOrDefault(p => p.Id == recipe.ProductId) is { Stockable: false })
            return null;
        var capacity = (int)Math.Round(Balance.Current.OwnStockDays * building.JobCapacity * recipe.QuantityPerWorker);
        return capacity <= 0 ? null
            : building with { StorageCapacity = capacity, StorageKind = StorageKind.Own, StorageProductId = recipe.ProductId, StorageLimits = null };
    }
}
