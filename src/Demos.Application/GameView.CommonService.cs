using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Application;

/// <summary>
/// Le Service commun d'une commune au dernier jour joué : la part promise, les membres (en tout et par rang) et les habitants,
/// la valeur distribuée, achetée et manquante (<paramref name="Unfunded"/> : faute d'argent ; le reste, faute de produits), et sa
/// caisse. <paramref name="HasDay"/> est faux avant la première journée sous la loi.
/// </summary>
public sealed record CommonServiceCommuneView(string CommuneId, string Name, double Share, double Members, double Residents,
    IReadOnlyDictionary<Rank, double> MembersByRank, double Given, double Bought, double Lacking, double Unfunded, double Fund, bool HasDay)
{
    /// <summary>La part de ce qui est promis que les membres ont reçue, en valeur (1 quand rien n'est dû).</summary>
    public double Served => Given + Lacking > 0 ? Given / (Given + Lacking) : 1;

    /// <summary>Les jours d'achats que la caisse peut payer sans nouvelle recette, y compris ce qui a manqué faute d'argent ; null s'il n'y a rien à acheter.</summary>
    public double? DaysOfFund => Bought + Unfunded > 0 ? Math.Max(0, Fund) / (Bought + Unfunded) : null;
}

/// <summary>Une entité qui a voté le Service commun : son surplus de production et ses communes. Le trésor complète si ce n'est pas une commune.</summary>
public sealed record CommonServiceEntityView(string PayerId, string Name, bool TreasuryCompletes, double Surplus, double SurplusMax,
    IReadOnlyList<CommonServiceCommuneView> Communes);

/// <summary>Un niveau où une loi peut se voter : l'État, une préfecture ou une commune.</summary>
public sealed record LawLevelView(string Id, string Name);

/// <summary>Les lectures du Service commun (27 décembre 2026). Lecture seule.</summary>
public sealed partial class GameView
{
    /// <summary>Chaque entité dont la loi « Service commun » s'applique, avec les communes qu'elle sert. Vide sans la loi.</summary>
    public IReadOnlyList<CommonServiceEntityView> CommonServices()
    {
        var laws = World.LawBook;
        return World.Communes
            .Select(c => (Commune: c, Terms: laws.CommonServiceOf(c.Id)))
            .Where(c => c.Terms is not null)
            .GroupBy(c => c.Terms!.Value.PayerId, c => DescribeCommonService(c.Commune, c.Terms!.Value.Share))
            .Select(g => new CommonServiceEntityView(g.Key, NameOf(g.Key), !World.Structures[g.Key].IsCommune,
                World.CommonServiceSurplusOf(g.Key), Demos.Domain.Economy.Balance.Current.CommonServiceSurplusMax, g.ToList()))
            .ToList();
    }

    /// <summary>Les lois votées, pas encore en vigueur, qui touchent au Service commun.</summary>
    public IReadOnlyList<LawDraftView> VotedCommonServiceLaws() => VotedLawChanges()
        .Where(v => v.Law.Bricks?.Any(b => b.Id is Bricks.CommonService or Bricks.FreeDistribution) == true)
        .ToList();

    /// <summary>L'État, les préfectures puis les communes, où la loi peut se préparer.</summary>
    public IReadOnlyList<LawLevelView> LawLevels() => World.Structures.Values
        .Where(s => s.Kind == StructureKind.PoliticalEntity)
        .OrderBy(s => s.IsNational ? 0 : s.IsCommune ? 2 : 1)
        .Select(s => new LawLevelView(s.Id, NameOf(s.Id)))
        .ToList();

    private CommonServiceCommuneView DescribeCommonService(Structure commune, double share)
    {
        var groups = World.Classes.Where(c => c.CommuneId == commune.Id && c.Population > 0).ToList();
        var day = World.CommonServiceDays.GetValueOrDefault(commune.Id);
        return new CommonServiceCommuneView(commune.Id, NameOf(commune.Id), share, day?.Members ?? 0, groups.Sum(g => (double)g.Population),
            groups.GroupBy(g => g.Rank).ToDictionary(g => g.Key, g => g.Sum(c => c.CommonServiceMembers)),
            day?.Given ?? 0, day?.Bought ?? 0, day?.Lacking ?? 0, day?.Unfunded ?? 0, World.CommuneFundOf(commune.Id).Balance, day is not null);
    }
}
