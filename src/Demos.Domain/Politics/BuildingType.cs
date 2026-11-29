namespace Demos.Domain.Politics;

/// <summary>
/// Type de bâtiment du catalogue, avec ses paramètres par défaut. Le niveau indique la version améliorée
/// d'un même usage (une ferme devient une entreprise agricole). Un bâtiment de production peut être polyvalent :
/// ses recettes sont les productions possibles (un atelier fait du pain, des vêtements ou des meubles…), et chaque
/// bâtiment construit en choisit une ; la première est celle par défaut. Le tier est la « liste » du bâtiment, son niveau
/// technique : 1 pour les bâtiments chauffés et alimentés en eau, 2 pour ceux qui auront besoin d'électricité, 3 pour
/// ceux qui auront besoin d'internet. Un bâtiment à chauffage constant (la forge) chauffe autant toute l'année, au
/// lieu de suivre les saisons. Le rang productif est celui des ouvriers d'ordinaire, celui des professions
/// intermédiaires dans un bâtiment de services ; les proportions d'emplois et le salaire sont fixés pour chaque rang.
/// </summary>
public sealed record BuildingType(
    string Id,
    string Name,
    string Category,
    int Level,
    string Description,
    int Jobs = 0,
    double DailyWage = 0,
    Production? Production = null,
    int HousingPlaces = 0,
    double DailyRent = 0,
    int Posts = 0,
    int SchoolPlaces = 0,
    double DailyTuition = 0,
    Economy.EducationLevel SchoolLevel = Economy.EducationLevel.Basic,
    double PointsPerPupil = 1,
    double PollutionPerWorker = 0,
    int StorageCapacity = 0,
    Economy.StorageKind StorageKind = Economy.StorageKind.General,
    string? StorageProductId = null,
    IReadOnlyList<Production>? Recipes = null,
    int Tier = 1,
    bool ConstantHeating = false,
    Population.Rank MainRank = Population.Rank.Workers,
    IReadOnlyDictionary<Population.Rank, double>? StaffRatios = null,
    IReadOnlyDictionary<Population.Rank, double>? Wages = null,
    Economy.ConstructionCost? Construction = null,
    double HousingQuality = 1)
{
    /// <summary>
    /// Un type sans coût de construction (la liste 3, pour l'instant) ne peut pas être construit. Un chantier sans matière
    /// (le camp de bûcheron, décidé le 28 novembre 2026) se construit quand même : il lui suffit d'une durée.
    /// </summary>
    public bool CanBeBuilt => Construction is { Days: > 0 };

    /// <summary>Les productions possibles de ce type : ses recettes, ou sa seule production.</summary>
    public IReadOnlyList<Production> AvailableRecipes =>
        Recipes is { Count: > 0 } recipes ? recipes : Production is { } production ? [production] : [];

    /// <summary>La production d'un bâtiment neuf : la première recette.</summary>
    public Production? DefaultProduction => AvailableRecipes.Count > 0 ? AvailableRecipes[0] : null;

    /// <summary>Un bâtiment est fonctionnel quand il a un effet dans la simulation : des emplois, des places ou du stockage.</summary>
    public bool IsFunctional => Jobs > 0 || HousingPlaces > 0 || SchoolPlaces > 0 || StorageCapacity > 0;

    /// <summary>Crée un bâtiment de ce type dans une structure, avec les paramètres par défaut.</summary>
    public Structure Build(string id, string parentId, Ownership ownership = Ownership.Public, string? ownerClassId = null, string? name = null) =>
        new(id, name ?? Name, StructureKind.Building, parentId, ownership, ownerClassId,
            DefaultProduction, Jobs, DailyWage, HousingPlaces, DailyRent, TypeId: Id, Posts: Posts,
            SchoolPlaces: SchoolPlaces, DailyTuition: DailyTuition, SchoolLevel: SchoolLevel, PointsPerPupil: PointsPerPupil,
            PollutionPerWorker: PollutionPerWorker, StorageCapacity: StorageCapacity,
            StorageKind: StorageKind, StorageProductId: StorageProductId, MainRank: MainRank,
            StaffRatios: StaffRatios, Wages: Wages, HousingQuality: HousingQuality);

    /// <summary>
    /// Un bâtiment de ce type à une taille choisie (décidé le 20 novembre 2026) : de 10 % à 100 % du type ; ses emplois,
    /// ses places et sa capacité de stockage suivent cette part, au moins <see cref="Economy.BalanceSettings.BuildingMinUnits"/>.
    /// </summary>
    public Structure Sized(Structure building, double size)
    {
        size = Math.Clamp(size, 0.1, 1);
        if (size >= 1)
            return building;
        var minimum = Economy.Balance.Current.BuildingMinUnits;
        int Scale(int value) => value <= 0 ? 0 : Math.Min(value, Math.Max(minimum, (int)Math.Round(value * size)));
        return building with
        {
            Jobs = Scale(building.Jobs),
            HousingPlaces = Scale(building.HousingPlaces),
            SchoolPlaces = Scale(building.SchoolPlaces),
            StorageCapacity = Scale(building.StorageCapacity),
        };
    }

    /// <summary>Le coût en matière principale du chantier à une taille choisie (voir <see cref="ConstructionMaterials"/>).</summary>
    public double ConstructionQuantity(double size) => Construction is { } cost ? Scaled(cost.Quantity, size) : 0;

    /// <summary>
    /// Les matières du chantier à une taille choisie : chacune en proportion, au moins le minimum des réglages, sans
    /// dépasser le coût entier ; vide pour un chantier qui ne demande rien.
    /// </summary>
    public IReadOnlyList<Economy.MaterialCost> ConstructionMaterials(double size) =>
        Construction?.Materials.Select(m => m with { Quantity = Scaled(m.Quantity, size) }).ToList() ?? [];

    private static double Scaled(double quantity, double size) => quantity <= 0 ? 0
        : Math.Min(quantity, Math.Max(Economy.Balance.Current.BuildingMinMaterials, Math.Round(quantity * Math.Clamp(size, 0.1, 1))));

    /// <summary>Crée un bâtiment de ce type qui fabrique un produit précis, avec la première recette qui le fait.</summary>
    public Structure BuildFor(string productId, string id, string parentId, Ownership ownership = Ownership.Public, string? ownerClassId = null, string? name = null) =>
        Build(id, parentId, ownership, ownerClassId, name) with { Production = AvailableRecipes.First(r => r.ProductId == productId) };
}
