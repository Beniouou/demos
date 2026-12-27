using Demos.Domain.Economy;
using Demos.Domain.Population;

namespace Demos.Domain.Politics;

/// <summary>Identifiants des briques que le code utilise directement.</summary>
public static class Bricks
{
    public const string PaymentInKind = "paiement-en-nature";
    public const string PrivateCompanies = "entreprises-privees";
    public const string Tax = "impot";
    public const string CompanyTax = "impot-entreprises";
    public const string MinimumWage = "salaire-minimum";
    public const string Wages = "salaires";
    public const string Layoffs = "facilite-licenciement";
    public const string MaximumRent = "loyer-maximum";
    public const string ReservedHousing = "logements-reserves";
    public const string Production = "production";
    public const string Pollution = "pollution";
    public const string SupplierChoice = "choix-fournisseurs";
    public const string Extension = "extension";
    public const string Clearing = "defrichement";
    public const string UnemploymentBenefit = "allocation-chomage";

    /// <summary>Le domaine « Énergie » (décidé le 27 décembre 2026) : l'eau payée par l'entité qui vote la loi.</summary>
    public const string FreeWater = "eau-gratuite";

    /// <summary>Le Service commun (décidé le 27 décembre 2026) : le travail public partagé, sans salaire.</summary>
    public const string CommonService = "service-commun";

    /// <summary>La part des besoins d'un ouvrier donnée aux membres du Service commun.</summary>
    public const string FreeDistribution = "distribution-gratuite";

    /// <summary>Quand l'eau ou le combustible manque, les logements passent d'abord.</summary>
    public const string HousingFirst = "logements-servis-d-abord";

    /// <summary>La brique qui permet ou interdit un combustible pour le chauffage (« chauffage-charbon »).</summary>
    public static string HeatingWith(string fuelId) => $"chauffage-{fuelId}";

    /// <summary>Prêts aux communes (décidé le 8 décembre 2026) : le plafond par commune ; 0 (sans loi) : pas de prêt.</summary>
    public const string CommuneLoanCeiling = "pret-communes";

    /// <summary>Prêts aux communes : le taux annuel.</summary>
    public const string CommuneLoanRate = "pret-communes-taux";

    /// <summary>Prêts aux communes : la durée du remboursement, en mois.</summary>
    public const string CommuneLoanMonths = "pret-communes-duree";
}

/// <summary>
/// Mouvement d'un curseur, de From à To, autour de sa valeur de référence (la valeur héritée des niveaux supérieurs, ou
/// celle par défaut). Une loi en vigueur est le mouvement de la référence à sa valeur ; changer un curseur, le mouvement
/// de l'ancienne valeur à la nouvelle ; abroger, le retour à la référence.
/// </summary>
public readonly record struct BrickMovement(BrickDefinition Brick, LawSubject Subject, double From, double To, double Reference)
{
    public bool IsRaise => To > From;

    /// <summary>
    /// Écart de 0 à 1 : la part du chemin parcourue entre la référence et la borne, de chaque côté de la référence
    /// (de 2 à 2,5 avec une borne à 4 : 0,25).
    /// </summary>
    public double Intensity
    {
        get
        {
            var low = Math.Min(From, To);
            var high = Math.Max(From, To);
            var above = Math.Max(0, high - Math.Max(low, Reference));
            var below = Math.Max(0, Math.Min(high, Reference) - low);
            return Share(above, Brick.Max - Reference) + Share(below, Reference - Brick.Min);
        }
    }

    /// <summary>Les pôles du mouvement : ceux d'une hausse ou ceux d'une baisse.</summary>
    public IReadOnlyList<Orientation> Poles => Brick.PolesOf(Subject, IsRaise);

    private static double Share(double moved, double range) => moved <= 0 ? 0 : range <= 0 ? 1 : Math.Min(1, moved / range);
}

/// <summary>
/// Les lois en vigueur, lues avec le catalogue et les structures : la valeur d'une brique à un endroit, la valeur
/// héritée par une loi, et les membres qu'une brique touche.
/// Une loi s'applique dans sa structure et tout ce qu'elle contient. Entre deux niveaux, pour un paramètre ou une
/// autorisation, le plus bas l'emporte ; les modificateurs s'additionnent. Une brique verrouillée ne peut plus être
/// changée par les niveaux en dessous.
/// </summary>
public sealed class LawBook(
    LawCatalogue catalogue,
    IReadOnlyList<Law> laws,
    IReadOnlyDictionary<string, Structure> structures,
    Func<Structure, string?>? categoryOf = null,
    Func<Structure, string?>? needOf = null,
    Extension? extension = null)
{
    public static LawBook Empty(IReadOnlyDictionary<string, Structure> structures) => new(LawCatalogue.Empty, [], structures);

    public LawCatalogue Catalogue { get; } = catalogue;
    public IReadOnlyList<Law> Laws { get; } = laws;
    public IReadOnlyDictionary<string, Structure> Structures { get; } = structures;

    /// <summary>
    /// Efficacité des entités politiques (extension et bureaucratie) : une loi ne s'applique qu'en partie là où son
    /// entité est débordée ou passe par des préfectures. Sans elle, les lois s'appliquent en entier.
    /// </summary>
    public Extension? Extension { get; } = extension;

    /// <summary>Part d'une loi votée dans <paramref name="levelId"/> qui s'applique à <paramref name="target"/>.</summary>
    public double EfficiencyFor(string levelId, Structure target) => Extension?.EfficiencyFor(levelId, target) ?? 1;

    /// <summary>Les structures qui contiennent celle-ci, de la plus large (l'État) à elle-même.</summary>
    public List<string> ChainOf(string structureId)
    {
        var chain = new List<string>();
        for (var current = Structures.GetValueOrDefault(structureId); current is not null;
             current = current.ParentId is { } parentId ? Structures.GetValueOrDefault(parentId) : null)
            chain.Insert(0, current.Id);
        return chain;
    }

    /// <summary>Valeur d'une brique pour un bâtiment, d'après les lois qui le couvrent et dont le sujet le vise.</summary>
    public double ValueFor(string brickId, Structure building) =>
        Catalogue.BrickOf(brickId) is { } brick ? Resolve(brick, ChainOf(building.Id), subject => Targets(subject, building), excluded: null, target: building).Value : 0;

    /// <summary>
    /// Valeur qu'une loi fixe pour une brique dans une structure, pour les sujets que <paramref name="applies"/> retient ;
    /// null si aucune loi n'y règle cette brique (un modificateur sans loi vaut alors 0, un paramètre sa valeur par défaut).
    /// </summary>
    public double? LegislatedValue(string brickId, string structureId, Func<LawSubject, bool> applies) =>
        Catalogue.BrickOf(brickId) is { } brick && Resolve(brick, ChainOf(structureId), applies, excluded: null, target: Structures.GetValueOrDefault(structureId)) is { Legislated: true } result
            ? result.Value
            : null;

    /// <summary>
    /// Ce que les lois imposent à un bâtiment : salaire minimum et niveau des salaires de chaque rang, production,
    /// pollution, facilité de licencier, loyer maximum, paiement en nature, impôt des entreprises, et si un bâtiment public
    /// peut refuser d'acheter aux entreprises privées ou aux SCOP.
    /// </summary>
    public AppliedLaws RulesFor(Structure building)
    {
        bool Targeted(LawSubject subject) => Targets(subject, building);
        var (banned, avoided) = FuelRulesFor(building);
        var freeWater = Math.Clamp(LegislatedValue(Bricks.FreeWater, building.Id, Targeted) ?? 0, 0, 1);
        double Factor(string brickId) => Math.Max(0, 1 + (LegislatedValue(brickId, building.Id, Targeted) ?? 0));

        Dictionary<Rank, double>? minimumWages = null;
        Dictionary<Rank, double>? wageFactors = null;
        foreach (var rank in Enum.GetValues<Rank>())
        {
            bool ForRank(LawSubject subject) => subject.Kind == SubjectKind.Rank ? subject.Values.Contains(rank.ToString()) : Targeted(subject);
            if (LegislatedValue(Bricks.MinimumWage, building.Id, ForRank) is { } minimum)
                (minimumWages ??= [])[rank] = minimum;
            if (LegislatedValue(Bricks.Wages, building.Id, ForRank) is { } change && change != 0)
                (wageFactors ??= [])[rank] = Math.Max(0, 1 + change);
        }

        return new AppliedLaws(
            minimumWages,
            wageFactors,
            Factor(Bricks.Production),
            Factor(Bricks.Pollution),
            Factor(Bricks.Layoffs),
            LegislatedValue(Bricks.MaximumRent, building.Id, Targeted),
            ValueFor(Bricks.PaymentInKind, building) >= 0.5,
            Factor(Bricks.CompanyTax),
            MayRefuse(Ownership.Private),
            MayRefuse(Ownership.Cooperative),
            banned,
            avoided,
            freeWater > 0 ? DecidingLaw(Bricks.FreeWater, building.Id, Targeted)?.StructureId : null,
            freeWater,
            building.HousingPlaces > 0 && LegislatedValue(Bricks.HousingFirst, building.Id, Targeted) >= 0.5,
            building.Ownership == Ownership.Public && Communes.CommuneOf(building, Structures) is { } communeId && CommonServiceOf(communeId) is not null);

        // La brique « Choix des fournisseurs publics » : son sujet est la sorte de vendeur refusée, pas le bâtiment.
        // Sans loi, le refus est permis.
        bool MayRefuse(Ownership seller) =>
            (LegislatedValue(Bricks.SupplierChoice, building.Id,
                subject => subject.Kind == SubjectKind.Everyone
                    || subject.Kind == SubjectKind.Ownership && subject.Values.Contains(seller.ToString())) ?? 1) >= 0.5;
    }

    /// <summary>Vrai si une loi interdit ce combustible pour le chauffage de ce bâtiment.</summary>
    public bool ForbidsHeating(string fuelId, Structure building) =>
        LegislatedValue(Bricks.HeatingWith(fuelId), building.Id, subject => Targets(subject, building)) < 0.25;

    /// <summary>Vrai si une loi demande d'éviter ce combustible, sans l'interdire.</summary>
    public bool DiscouragesHeating(string fuelId, Structure building) =>
        LegislatedValue(Bricks.HeatingWith(fuelId), building.Id, subject => Targets(subject, building)) is >= 0.25 and < 0.75;

    /// <summary>
    /// Le combustible interdit et le combustible à éviter pour ce bâtiment. Une interdiction l'emporte sur une demande. Quand des
    /// lois visent de même tous les combustibles, aucune ne compte : on ne laisse pas un bâtiment sans chauffage (le vote le
    /// refuse, mais un bâtiment construit plus tard peut s'y trouver), et tout éviter ne dit rien.
    /// </summary>
    private (string? Banned, string? Avoided) FuelRulesFor(Structure building)
    {
        var banned = Energy.HeatingFuels.Where(f => ForbidsHeating(f, building)).ToList();
        if (banned.Count > 0)
            return (banned.Count == 1 ? banned[0] : null, null);
        var avoided = Energy.HeatingFuels.Where(f => DiscouragesHeating(f, building)).ToList();
        return (null, avoided.Count == 1 ? avoided[0] : null);
    }

    /// <summary>
    /// La loi qui fixe une brique dans une structure : celle du niveau le plus bas qui légifère, sauf brique verrouillée plus
    /// haut ; null sans loi. Son niveau est l'entité qui paie, pour une loi qui coûte.
    /// </summary>
    public Law? DecidingLaw(string brickId, string structureId, Func<LawSubject, bool> applies)
    {
        Law? deciding = null;
        foreach (var level in ChainOf(structureId))
        {
            var here = Laws.Where(law => law.StructureId == level && law.Bricks.Any(s => s.Brick == brickId && applies(s.Subject))).ToList();
            if (here.Count == 0)
                continue;
            deciding = here[^1];
            if (here.Any(law => law.Bricks.Any(s => s.Brick == brickId && applies(s.Subject) && s.Locked)))
                break;
        }

        return deciding;
    }

    /// <summary>
    /// Vrai si les lois qui couvrent cette structure (une commune et les niveaux au-dessus) autorisent l'expansion : fonder
    /// une commune, poser un bâtiment d'extraction hors du ressort de la commune (brique « Extension », décidé le 23
    /// novembre 2026). Sans la brique dans le catalogue, l'expansion reste libre.
    /// </summary>
    public bool AllowsExtension(string structureId) =>
        Catalogue.BrickOf(Bricks.Extension) is not { } brick
        || (LegislatedValue(Bricks.Extension, structureId, subject => subject.Kind == SubjectKind.Everyone) ?? brick.Default) >= 0.5;

    /// <summary>
    /// Les conditions des prêts aux communes votées dans cette structure (d'ordinaire l'État), ou null sans loi qui ouvre
    /// les prêts (décidé le 8 décembre 2026 : il faut la loi « Prêts aux communes », au pôle LI). Le taux et la durée non
    /// votés prennent leur valeur par défaut.
    /// </summary>
    public LoanTerms? CommuneLoanTermsOf(string structureId)
    {
        static bool Everyone(LawSubject subject) => subject.Kind == SubjectKind.Everyone;
        if (Catalogue.BrickOf(Bricks.CommuneLoanCeiling) is null)
            return null;
        var ceiling = LegislatedValue(Bricks.CommuneLoanCeiling, structureId, Everyone) ?? 0;
        if (ceiling <= 0)
            return null;

        double ValueOf(string brickId, double fallback) =>
            LegislatedValue(brickId, structureId, Everyone) ?? Catalogue.BrickOf(brickId)?.Default ?? fallback;
        return new LoanTerms(ceiling, Math.Max(0, ValueOf(Bricks.CommuneLoanRate, 0.05)),
            Math.Max(1, (int)Math.Round(ValueOf(Bricks.CommuneLoanMonths, 24))));
    }

    /// <summary>
    /// Le coût en légitimité d'une fondation, par rapport au coût de base : 1 − le défrichement voté (brique
    /// « Défrichement » : +0,5 = moitié moins cher, −0,5 = moitié plus cher).
    /// </summary>
    public double FoundingCostFactor(string structureId) =>
        Math.Max(0, 1 - (LegislatedValue(Bricks.Clearing, structureId, subject => subject.Kind == SubjectKind.Everyone) ?? 0));

    /// <summary>Vrai si les lois de la commune d'une classe réservent des logements à son rang : elle est logée d'abord.</summary>
    public bool HasHousingPriority(SocialClass socialClass) =>
        socialClass.CommuneId is { } communeId
        && LegislatedValue(Bricks.ReservedHousing, communeId,
            subject => subject.Kind == SubjectKind.Rank && subject.Values.Contains(socialClass.Rank.ToString())) >= 0.5;

    /// <summary>
    /// Le Service commun d'une commune (décidé le 27 décembre 2026), ou null. Il faut les deux briques : sans « Distribution
    /// gratuite », personne ne serait nourri, et les salaires restent. La commune paie les achats ; si l'État ou une préfecture a voté la loi, le trésor complète.
    /// </summary>
    public CommonServiceTerms? CommonServiceOf(string communeId)
    {
        static bool Everyone(LawSubject subject) => subject.Kind == SubjectKind.Everyone;
        if (!(LegislatedValue(Bricks.CommonService, communeId, Everyone) >= 0.5))
            return null;
        var share = Math.Clamp(LegislatedValue(Bricks.FreeDistribution, communeId, Everyone) ?? 0, 0, 1);
        return share > 0 && DecidingLaw(Bricks.CommonService, communeId, Everyone) is { } law ? new CommonServiceTerms(law.StructureId, share) : null;
    }

    /// <summary>
    /// L'allocation chômage d'un groupe (décidé le 29 novembre 2026) : le montant par chômeur et par jour, et l'entité dont la
    /// loi fixe ce montant (le niveau le plus bas qui légifère, sauf brique verrouillée plus haut), qui la paie. (0, null) sans loi.
    /// </summary>
    public (double Amount, string? PayerId) UnemploymentBenefitOf(SocialClass socialClass)
    {
        var place = socialClass.CommuneId ?? Structures.Values.FirstOrDefault(s => s.IsNational)?.Id;
        if (place is null || Catalogue.BrickOf(Bricks.UnemploymentBenefit) is null)
            return (0, null);

        bool ForClass(LawSubject subject) => subject.Kind switch
        {
            SubjectKind.Everyone => true,
            SubjectKind.Rank => subject.Values.Contains(socialClass.Rank.ToString()),
            _ => false,
        };
        var payer = DecidingLaw(Bricks.UnemploymentBenefit, place, ForClass)?.StructureId;
        return payer is null ? (0, null) : (Math.Max(0, LegislatedValue(Bricks.UnemploymentBenefit, place, ForClass) ?? 0), payer);
    }

    /// <summary>Impôt d'une classe, par rapport au taux de base : 1 + le modificateur des lois de sa commune pour son rang.</summary>
    public double TaxFactorOf(SocialClass socialClass)
    {
        var place = socialClass.CommuneId ?? Structures.Values.FirstOrDefault(s => s.IsNational)?.Id;
        if (place is null)
            return 1;

        bool ForClass(LawSubject subject) => subject.Kind switch
        {
            SubjectKind.Everyone => true,
            SubjectKind.Rank => subject.Values.Contains(socialClass.Rank.ToString()),
            _ => false,
        };
        return Math.Max(0, 1 + (LegislatedValue(Bricks.Tax, place, ForClass) ?? 0));
    }

    /// <summary>
    /// Valeur de référence d'une brique d'une loi : celle que fixent les niveaux au-dessus de la loi, pour un sujet qui
    /// couvre le sien, ou la valeur par défaut. Pour un modificateur, 0 : les modificateurs s'additionnent.
    /// </summary>
    public double ReferenceOf(Law law, BrickSetting setting)
    {
        if (Catalogue.BrickOf(setting.Brick) is not { } brick)
            return 0;
        if (brick.Family == BrickFamily.Modifier)
            return 0;

        var above = ChainOf(law.StructureId);
        if (above.Count > 0)
            above.RemoveAt(above.Count - 1);
        return Resolve(brick, above, subject => subject.Covers(setting.Subject), excluded: law.Id).Value;
    }

    /// <summary>Vrai si un niveau au-dessus de la loi a verrouillé cette brique pour un sujet qui recoupe le sien.</summary>
    public bool IsLockedAbove(Law law, BrickSetting setting)
    {
        var above = ChainOf(law.StructureId);
        if (above.Count > 0)
            above.RemoveAt(above.Count - 1);

        return above.Any(level => Laws.Any(other => other.Id != law.Id && other.StructureId == level && other.Bricks.Any(s =>
            s.Brick == setting.Brick && s.Locked && (s.Subject.Covers(setting.Subject) || setting.Subject.Covers(s.Subject)))));
    }

    /// <summary>Le mouvement d'une brique en vigueur : de sa référence à sa valeur.</summary>
    public BrickMovement? MovementOf(Law law, BrickSetting setting) =>
        Catalogue.BrickOf(setting.Brick) is { } brick
            ? new BrickMovement(brick, setting.Subject, ReferenceOf(law, setting), setting.Value, ReferenceOf(law, setting))
            : null;

    /// <summary>
    /// Part des membres d'une classe que la brique touche, pondérée : ceux que vise son sujet comptent pour 1, les autres
    /// membres du niveau pour <paramref name="untargetedWeight"/>.
    /// </summary>
    public double WeightedShare(SocialClass socialClass, LawSubject subject, Structure level, double untargetedWeight)
    {
        var inLevel = level.IsPrefecture
            ? Math.Min(1, socialClass.Residence
                .Where(r => Structures.TryGetValue(r.Key, out var commune) && StructureTree.IsWithin(commune, level.Id, Structures))
                .Sum(r => r.Value))
            : socialClass.ShareSubjectTo(level);
        if (inLevel <= 0)
            return 0;

        var targeted = Math.Min(inLevel, TargetedShare(socialClass, subject, level, inLevel));
        return targeted + untargetedWeight * (inLevel - targeted);
    }

    /// <summary>Vrai si le sujet vise ce bâtiment (son statut, son type, sa catégorie, le besoin que couvre son produit).</summary>
    public bool Targets(LawSubject subject, Structure building) => subject.Kind switch
    {
        SubjectKind.Everyone => true,
        SubjectKind.Ownership => subject.Values.Contains(building.Ownership.ToString()),
        SubjectKind.BuildingType => building.TypeId is { } typeId && subject.Values.Contains(typeId),
        SubjectKind.Category => categoryOf?.Invoke(building) is { } category && subject.Values.Contains(category),
        SubjectKind.Need => needOf?.Invoke(building) is { } need && subject.Values.Contains(need),
        _ => false,
    };

    private double TargetedShare(SocialClass socialClass, LawSubject subject, Structure level, double inLevel) => subject.Kind switch
    {
        SubjectKind.Everyone => inLevel,
        SubjectKind.Rank => subject.Values.Contains(socialClass.Rank.ToString()) ? inLevel : 0,
        _ => socialClass.Employment
            .Where(job => Structures.TryGetValue(job.Key, out var building)
                && building.Kind == StructureKind.Building
                && StructureTree.IsWithin(building, level.Id, Structures)
                && Targets(subject, building))
            .Sum(job => job.Value),
    };

    /// <summary>
    /// Valeur d'une brique après les lois des niveaux donnés, du plus large au plus étroit. Avec une structure visée,
    /// chaque loi ne s'applique qu'en proportion de l'efficacité de son niveau à cet endroit : un paramètre ne fait
    /// qu'une part du chemin depuis la valeur précédente, un modificateur ne donne qu'une part de son pourcentage.
    /// Les autorisations et interdictions ne sont pas touchées. Sans structure visée (valeur héritée, coût), la valeur
    /// est celle que fixent les lois, sans perte.
    /// </summary>
    private (double Value, bool Legislated) Resolve(BrickDefinition brick, IReadOnlyList<string> levels, Func<LawSubject, bool> applies,
        string? excluded, Structure? target = null)
    {
        var value = brick.Family == BrickFamily.Modifier ? 0 : brick.Default;
        var legislated = false;
        foreach (var level in levels)
        {
            var settings = Laws
                .Where(law => law.Id != excluded && law.StructureId == level)
                .SelectMany(law => law.Bricks)
                .Where(s => s.Brick == brick.Id && applies(s.Subject))
                .ToList();
            if (settings.Count == 0)
                continue;

            var efficiency = target is null || brick.Family == BrickFamily.Permission ? 1 : EfficiencyFor(level, target);
            value = brick.Family == BrickFamily.Modifier
                ? value + efficiency * settings.Sum(s => s.Value)
                : value + efficiency * (settings[^1].Value - value);
            legislated = true;
            if (settings.Any(s => s.Locked))
                break;
        }

        return (value, legislated);
    }
}
