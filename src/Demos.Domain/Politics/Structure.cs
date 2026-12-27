using Demos.Domain.Economy;

namespace Demos.Domain.Politics;

public enum StructureKind
{
    PoliticalEntity,
    Organization,
    Building,
}

/// <summary>
/// Public : communal (par défaut) ou de l'État (<see cref="Structure.StateOwned"/>, décidé le 8 décembre 2026) ; le
/// propriétaire paie les salaires, touche les ventes et garde la production dans son stock (voir
/// <see cref="Economy.PublicOwnership"/>).
/// Privé et coopératif (droit privé, autogestionnaire, scop) : la production est vendue sur le marché
/// et les salaires sont payés par la classe propriétaire, qui touche les ventes.
/// </summary>
public enum Ownership
{
    Public,
    Private,
    Cooperative,
}

/// <summary>
/// Type d'une entité politique. L'État et la commune sont les unités de base ; la préfecture est la seule entité
/// intermédiaire, que le joueur crée et imbrique comme il veut (des communes ou des préfectures dans une préfecture).
/// </summary>
public enum EntityLevel
{
    State,
    Prefecture,
    Commune,
}

/// <summary>Matière consommée par une recette : quantité par unité produite.</summary>
public readonly record struct RecipeInput(string ProductId, double Quantity);

/// <summary>
/// Recette d'une structure : ce qu'elle produit chaque jour par travailleur, et les matières qu'elle consomme pour
/// chaque unité produite (aucune pour une extraction : ferme, mine, carrière…).
/// </summary>
public readonly record struct Production(string ProductId, double QuantityPerWorker, IReadOnlyList<RecipeInput>? Inputs = null)
{
    public IReadOnlyList<RecipeInput> Materials => Inputs ?? [];

    /// <summary>Nom lisible de la recette, par exemple « vetements ← tissus ».</summary>
    public string Label => Materials.Count == 0 ? ProductId : $"{ProductId} ← {string.Join(" + ", Materials.Select(m => m.ProductId))}";
}

/// <summary>
/// Entité politique, organisme ou bâtiment. Les structures s'emboîtent :
/// l'État contient des communes, une commune des organismes et des bâtiments…
/// Une loi créée dans une structure s'applique à tout ce qu'elle contient.
/// </summary>
/// <param name="ParentId">Structure qui la contient ; null pour l'État, qui couvre toute la nation.</param>
/// <param name="OwnerClassId">Classe propriétaire d'une structure privée ou coopérative.</param>
/// <param name="Jobs">Nombre d'emplois de production ; les emplois d'encadrement et de direction en découlent.</param>
/// <param name="DailyWage">Salaire de base versé par emploi et par jour.</param>
/// <param name="HousingPlaces">Places de logement offertes dans la commune.</param>
/// <param name="DailyRent">Loyer d'une place par jour, versé au propriétaire.</param>
/// <param name="TypeId">Type de bâtiment du catalogue dont il est issu, s'il y en a un.</param>
/// <param name="Posts">
/// Nombre de postes de personnages. À ne pas confondre avec les emplois : un poste est occupé par un personnage
/// et apporte un bonus, mais la structure fonctionne sans personne au poste. Le recrutement reste à écrire.
/// </param>
/// <param name="SchoolPlaces">Places d'élèves offertes dans la commune ; chaque place occupée rapporte des points d'éducation.</param>
/// <param name="DailyTuition">Frais de scolarité d'une place par jour, versés au propriétaire (0 pour une école gratuite).</param>
/// <param name="SchoolLevel">Éducation produite : de base (école, lycée) ou avancée (université).</param>
/// <param name="PointsPerPupil">Points d'éducation rapportés par élève et par jour (un lycée en rapporte plus qu'une école).</param>
/// <param name="PollutionPerWorker">Pollution produite par travailleur de production et par jour.</param>
/// <param name="StorageCapacity">Quantité de produits que le bâtiment peut stocker pour sa commune.</param>
/// <param name="StorageKind">Ce que le stockage accepte : tout, l'alimentaire, le non alimentaire, ou un seul produit.</param>
/// <param name="StorageProductId">Le produit accepté par un stockage spécifique.</param>
/// <param name="StorageLimits">Quantité maximale de certains produits dans ce stockage ; un produit absent n'est pas limité.</param>
/// <param name="HeatingProductId">Combustible du chauffage (bois ou charbon) ; le bois par défaut.</param>
/// <param name="MainRank">
/// Rang productif : celui des emplois dont dépend la production (les ouvriers d'ordinaire, les professions intermédiaires
/// dans un bâtiment de services). <c>Jobs</c> compte ces emplois productifs.
/// </param>
/// <param name="StaffRatios">Emplois des autres rangs par emploi productif ; null pour les proportions par défaut.</param>
/// <param name="Wages">Salaire par jour de chaque rang ; null pour le salaire de base × multiplicateur.</param>
/// <param name="Capacity">
/// Capacité : les emplois productifs du bâtiment à sa construction ; null si elle est égale à <c>Jobs</c>. <c>Jobs</c> compte
/// les postes ouverts, qui baissent quand l'entreprise licencie et remontent quand elle réembauche (voir
/// <see cref="Economy.Layoffs"/>), sans dépasser la capacité.
/// </param>
/// <param name="JobsSetByPlayer">Postes ouverts fixés à la main par le joueur (bâtiment public) : ils ne bougent plus seuls.</param>
/// <param name="WageCut">Baisse des salaires d'une SCOP en difficulté (0,2 pour −20 %).</param>
/// <param name="Laws">Ce que les lois en vigueur imposent au bâtiment (salaires, production, loyer…), recalculé chaque jour.</param>
/// <param name="EntityType">
/// Type d'une entité politique ; null vaut commune pour une entité qui a un parent (l'entité sans parent est l'État).
/// </param>
/// <param name="SeatId">
/// Chef-lieu d'une préfecture : la commune où se trouvent ses bâtiments et où vivent leurs employés. Pour l'État, la
/// capitale (la première commune de la partie de départ).
/// </param>
/// <param name="StateOwned">
/// Pour un bâtiment public : il appartient à l'État, et non à sa commune (décidé le 8 décembre 2026). Par défaut, un bâtiment
/// public est communal : la caisse de sa commune paie ses salaires et touche ses ventes, sa production va au stock de la
/// commune. Un bâtiment de l'État est payé par le trésor, qui touche ses ventes ; sa production va au stock de l'État.
/// </param>
/// <param name="OrganizationId">
/// L'organisme qui gère ce bâtiment public (décidé le 27 décembre 2026) : sa caisse paie les salaires, l'énergie et les outils
/// du bâtiment et touche ses ventes. Un organisme porte son propre identifiant : il se paie lui-même.
/// </param>
public sealed record Structure(
    string Id,
    string Name,
    StructureKind Kind,
    string? ParentId,
    Ownership Ownership = Ownership.Public,
    string? OwnerClassId = null,
    Production? Production = null,
    int Jobs = 0,
    double DailyWage = 0,
    int HousingPlaces = 0,
    double DailyRent = 0,
    string? TypeId = null,
    int Posts = 0,
    int SchoolPlaces = 0,
    double DailyTuition = 0,
    EducationLevel SchoolLevel = EducationLevel.Basic,
    double PointsPerPupil = 1,
    double PollutionPerWorker = 0,
    int StorageCapacity = 0,
    StorageKind StorageKind = StorageKind.General,
    string? StorageProductId = null,
    IReadOnlyDictionary<string, double>? StorageLimits = null,
    string? HeatingProductId = null,
    Population.Rank MainRank = Population.Rank.Workers,
    IReadOnlyDictionary<Population.Rank, double>? StaffRatios = null,
    IReadOnlyDictionary<Population.Rank, double>? Wages = null,
    int? Capacity = null,
    bool JobsSetByPlayer = false,
    double WageCut = 0,
    AppliedLaws? Laws = null,
    EntityLevel? EntityType = null,
    string? SeatId = null,
    double HousingQuality = 1,
    bool StateOwned = false,
    string? OrganizationId = null)
{
    public bool IsNational => ParentId is null;

    /// <summary>Type de l'entité politique (État, préfecture, commune) ; null pour un organisme ou un bâtiment.</summary>
    public EntityLevel? Level => Kind != StructureKind.PoliticalEntity ? null
        : IsNational ? EntityLevel.State
        : EntityType ?? EntityLevel.Commune;

    public bool IsCommune => Level == EntityLevel.Commune;

    public bool IsPrefecture => Level == EntityLevel.Prefecture;

    /// <summary>Ce que les lois imposent au bâtiment ; rien sans loi.</summary>
    public AppliedLaws Rules => Laws ?? AppliedLaws.None;

    /// <summary>Loyer d'une place par jour, une fois le loyer maximum des lois appliqué.</summary>
    public double RentDue => Rules.RentFor(DailyRent);

    /// <summary>Le plus grand nombre de postes que le bâtiment peut ouvrir.</summary>
    public int JobCapacity => Math.Max(Capacity ?? Jobs, Jobs);
}
