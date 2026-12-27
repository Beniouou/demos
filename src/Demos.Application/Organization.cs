using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Application;

/// <summary>La sorte d'une décision d'un organisme, pour le journal et la page Organisme.</summary>
public enum OrganizationDecisionKind
{
    /// <summary>Des postes ouverts ou fermés dans un bâtiment.</summary>
    Posts,

    /// <summary>Un autre combustible pour des bâtiments.</summary>
    Fuel,

    /// <summary>Un chantier lancé.</summary>
    Construction,

    /// <summary>Il aurait fallu agir, mais il ne le peut pas (argent, matériaux, règle de fonctionnement).</summary>
    Blocked,

    /// <summary>Sa direction est vide : il ne décide rien.</summary>
    NoDirection,

    /// <summary>Le surplus de l'année rendu à l'entité qui l'a créé.</summary>
    Surplus,
}

/// <summary>Une décision d'un organisme, avec sa raison en une phrase.</summary>
/// <param name="BuildingId">Le bâtiment touché, s'il n'y en a qu'un.</param>
public sealed record OrganizationDecision(DateOnly Date, string OrganizationId, OrganizationDecisionKind Kind, string Text, string? BuildingId = null);

/// <summary>La caisse d'un organisme : elle compte ses dépenses, qui fixent son plafond.</summary>
public sealed class OrganizationFund : Treasury
{
    /// <summary>Tout ce qui a été dépensé depuis la création.</summary>
    public double Spent { get; private set; }

    public override bool TrySpend(double amount)
    {
        if (!base.TrySpend(amount))
            return false;
        Spent += amount;
        return true;
    }

    /// <summary>Rend de l'argent sans le compter comme une dépense.</summary>
    public double GiveBack(double amount)
    {
        amount = Math.Clamp(amount, 0, Balance);
        return base.TrySpend(amount) ? amount : 0;
    }
}

/// <summary>
/// L'état d'un organisme (décidé le 27 décembre 2026) : ce que le joueur lui a fixé, sa caisse, ses résultats et ses
/// décisions. Sa structure (nom, direction) est dans <see cref="World.Structures"/>, sous le même identifiant.
/// </summary>
public sealed class Organization(string id, string managerId, OrganizationDomain domain, OrganizationSettings settings, DateOnly created)
{
    /// <summary>Le nombre de décisions gardées.</summary>
    public const int DecisionsKept = 24;

    private readonly List<OrganizationDecision> _decisions = [];
    private Dictionary<string, double> _sales = [];
    private Dictionary<string, double> _salesLastMonth = [];
    private readonly Queue<double> _spentByMonth = new();
    private double _spentBefore;
    private double _coveredUnits;
    private double _units;

    public string Id { get; } = id;

    /// <summary>L'entité qui l'a créé : son territoire, et la caisse qui le finance.</summary>
    public string ManagerId { get; } = managerId;

    public OrganizationDomain Domain { get; } = domain;

    public OrganizationSettings Settings { get; set; } = settings;

    public OrganizationFund Fund { get; } = new();

    /// <summary>Ses ventes du mois en cours, et du mois fini.</summary>
    public double SalesThisMonth { get; private set; }

    public double SalesLastMonth { get; private set; }

    /// <summary>Le dernier mois (année × 12 + mois) dont il a reçu le budget ; 0 avant le premier versement.</summary>
    public int PaidFor { get; set; }

    /// <summary>Le mois de sa dernière décision ; au départ, celui de sa création : il décide à partir du mois suivant.</summary>
    public int DecidedFor { get; set; } = MonthOf(created);

    /// <summary>Ses dépenses par mois, en moyenne sur les mois finis (12 au plus) ; 0 avant la fin du premier.</summary>
    public double MonthlySpending => _spentByMonth.Count > 0 ? _spentByMonth.Average() : 0;

    /// <summary>
    /// Le plafond de sa caisse (décidé le 27 décembre 2026) : quelques mois de dépenses, et jamais moins d'un mois de budget, sans
    /// quoi un organisme qui a tout fermé faute d'argent ne pourrait plus rouvrir. Au-dessus, le budget n'est plus versé.
    /// </summary>
    public double FundCeiling => Math.Max(MonthlySpending * Balance.Current.OrganizationReserveMonths, Settings.MonthlyBudget);

    /// <summary>
    /// Part des besoins de son domaine (énergie, ou élèves visés par son objectif) couverte dans son territoire, en moyenne sur le mois fini ; null avant la fin du premier mois.
    /// </summary>
    public double? CoverageLastMonth { get; private set; }

    /// <summary>La même part, depuis le début du mois en cours.</summary>
    public double? CoverageThisMonth => _units > 0 ? _coveredUnits / _units : null;

    /// <summary>Les bâtiments dont les postes étaient fixés à la main avant d'entrer dans l'organisme : ils le redeviennent en sortant.</summary>
    public HashSet<string> HandSetBefore { get; } = [];

    /// <summary>Les communes où une loi demande d'éviter un combustible : vrai si le secours y servait au dernier relevé.</summary>
    public Dictionary<string, bool> OnBackupFuel { get; } = [];

    /// <summary>Ses dernières décisions, la plus récente d'abord.</summary>
    public IReadOnlyList<OrganizationDecision> Decisions => _decisions;

    public static int MonthOf(DateOnly date) => date.Year * 12 + date.Month;

    public void Note(OrganizationDecision decision)
    {
        _decisions.Insert(0, decision);
        if (_decisions.Count > DecisionsKept)
            _decisions.RemoveRange(DecisionsKept, _decisions.Count - DecisionsKept);
    }

    /// <summary>Encaisse les ventes d'un de ses bâtiments.</summary>
    public void ReceiveSales(string buildingId, double amount)
    {
        Fund.Deposit(amount);
        SalesThisMonth += amount;
        _sales[buildingId] = _sales.GetValueOrDefault(buildingId) + amount;
    }

    /// <summary>À l'arrivée d'un bâtiment : ce que ses ventes rapportaient par mois chez son propriétaire.</summary>
    public void ExpectSales(string buildingId, double monthly) => _salesLastMonth[buildingId] = monthly;

    /// <summary>Ce que les ventes d'un bâtiment ont rapporté le mois fini.</summary>
    public double SalesOf(string buildingId) => _salesLastMonth.GetValueOrDefault(buildingId);

    public void RecordCoverage(double covered, double units)
    {
        _coveredUnits += covered;
        _units += units;
    }

    /// <summary>Ferme le mois : les ventes et la couverture du mois fini servent aux décisions du nouveau.</summary>
    public void CloseMonth()
    {
        _spentByMonth.Enqueue(Fund.Spent - _spentBefore);
        _spentBefore = Fund.Spent;
        if (_spentByMonth.Count > 12)
            _spentByMonth.Dequeue();
        CoverageLastMonth = CoverageThisMonth ?? CoverageLastMonth;
        SalesLastMonth = SalesThisMonth;
        _salesLastMonth = _sales;
        _sales = [];
        SalesThisMonth = _coveredUnits = _units = 0;
    }
}
