namespace Demos.Domain.Economy;

/// <summary>
/// Une rallonge de dotation (décidé le 8 décembre 2026) : un supplément par habitant et par an, versé chaque mois avec la
/// dotation, pendant les mois qui restent.
/// </summary>
public sealed record CommuneSupplement(double PerResidentPerYear, int MonthsLeft);

/// <summary>
/// Les conditions des prêts aux communes, fixées par la loi « Prêts aux communes » (décidé le 8 décembre 2026) : le
/// plafond par commune, le taux annuel et la durée en mois.
/// </summary>
public sealed record LoanTerms(double Ceiling, double AnnualRate, int Months);

/// <summary>
/// Un prêt de l'État à une commune : la somme prêtée, ses conditions au jour du prêt, la mensualité (capital et intérêts)
/// et ce qui reste dû.
/// </summary>
public sealed record CommuneLoan(double Principal, double AnnualRate, int Months, double MonthlyPayment, double Owed);

/// <summary>
/// L'aide de l'État aux communes pauvres (décidé le 8 décembre 2026) : les rallonges de dotation en cours et les prêts à
/// rembourser, commune par commune. Une commune n'a qu'un prêt à la fois.
/// </summary>
public sealed class CommuneAid
{
    private readonly Dictionary<string, CommuneSupplement> _supplements = [];
    private readonly Dictionary<string, CommuneLoan> _loans = [];

    public IReadOnlyDictionary<string, CommuneSupplement> Supplements => _supplements;

    public IReadOnlyDictionary<string, CommuneLoan> Loans => _loans;

    public CommuneSupplement? SupplementOf(string communeId) => _supplements.GetValueOrDefault(communeId);

    public CommuneLoan? LoanOf(string communeId) => _loans.GetValueOrDefault(communeId);

    /// <summary>Accorde (ou remplace) la rallonge d'une commune ; un montant ou une durée nuls l'arrêtent.</summary>
    public void SetSupplement(string communeId, double perResidentPerYear, int months)
    {
        if (perResidentPerYear <= 0 || months <= 0)
            _supplements.Remove(communeId);
        else
            _supplements[communeId] = new CommuneSupplement(perResidentPerYear, months);
    }

    /// <summary>Un mois de rallonge a été versé : il en reste un de moins ; à la fin, elle s'arrête d'elle-même.</summary>
    public void CountSupplementMonth(string communeId)
    {
        if (!_supplements.TryGetValue(communeId, out var supplement))
            return;
        if (supplement.MonthsLeft <= 1)
            _supplements.Remove(communeId);
        else
            _supplements[communeId] = supplement with { MonthsLeft = supplement.MonthsLeft - 1 };
    }

    /// <summary>Note un prêt : la mensualité rembourse le capital et les intérêts en <see cref="LoanTerms.Months"/> mois.</summary>
    public CommuneLoan Lend(string communeId, double amount, LoanTerms terms)
    {
        var payment = MonthlyPaymentOf(amount, terms.AnnualRate, terms.Months);
        var loan = new CommuneLoan(amount, terms.AnnualRate, terms.Months, payment, payment * terms.Months);
        _loans[communeId] = loan;
        return loan;
    }

    /// <summary>
    /// Retient la mensualité d'un prêt sur ce que la commune reçoit ce mois-ci (<paramref name="available"/>, sa dotation) :
    /// au plus la mensualité et ce qui reste dû. Renvoie la somme retenue ; le prêt remboursé disparaît.
    /// </summary>
    public double Repay(string communeId, double available)
    {
        if (!_loans.TryGetValue(communeId, out var loan) || available <= 0)
            return 0;
        var retained = Math.Min(available, Math.Min(loan.MonthlyPayment, loan.Owed));
        var owed = loan.Owed - retained;
        if (owed <= 1e-6)
            _loans.Remove(communeId);
        else
            _loans[communeId] = loan with { Owed = owed };
        return retained;
    }

    /// <summary>
    /// La mensualité constante qui rembourse <paramref name="principal"/> et ses intérêts en <paramref name="months"/> mois
    /// au taux annuel <paramref name="annualRate"/> (sans intérêts : le capital divisé par les mois).
    /// </summary>
    public static double MonthlyPaymentOf(double principal, double annualRate, int months)
    {
        months = Math.Max(1, months);
        var rate = annualRate / 12;
        return rate <= 1e-12 ? principal / months : principal * rate / (1 - Math.Pow(1 + rate, -months));
    }
}
