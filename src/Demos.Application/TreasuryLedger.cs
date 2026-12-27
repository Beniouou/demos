using Demos.Domain.Economy;

namespace Demos.Application;

/// <summary>D'où vient et où va l'argent du trésor, pour le détail au survol de la barre du haut (16 décembre 2026).</summary>
public enum TreasuryFlow
{
    /// <summary>L'impôt d'État sur la richesse des habitants.</summary>
    Taxes,

    /// <summary>La TVA payée par les entreprises sur leurs ventes.</summary>
    Vat,

    /// <summary>Ce que les bâtiments de l'État vendent au marché.</summary>
    StateSales,

    /// <summary>La vente d'un bâtiment de l'État (privatisation).</summary>
    BuildingSales,

    /// <summary>Ce que coûtent et rapportent chaque jour les bâtiments de l'État, hors ventes au marché : salaires, matières,
    /// lignes d'approvisionnement, énergie, outils, charrettes, loyers des logements, école.</summary>
    StateBuildings,

    /// <summary>L'allocation chômage payée par l'État et les préfectures.</summary>
    Unemployment,

    /// <summary>Les postes du budget voté.</summary>
    Grants,
    Construction,
    Roads,
    Investment,
    Supplements,
    Prefectures,

    /// <summary>Le budget des organismes du pays, et le surplus qu'ils rendent (décidé le 27 décembre 2026).</summary>
    Organizations,

    /// <summary>L'eau que l'État et les préfectures paient, d'après une loi « Eau gratuite » (décidé le 27 décembre 2026).</summary>
    FreeWater,

    /// <summary>Ce que l'État achète pour les membres du Service commun (décidé le 27 décembre 2026).</summary>
    CommonService,

    /// <summary>Le reste (actions rares, épreuves, déménagements…).</summary>
    Other,
}

/// <summary>
/// Le relevé des mouvements du trésor, jour par jour, sur les <see cref="Days"/> derniers jours : ce qui est entré et ce qui
/// est sorti, par motif. Sans effet sur la partie : le trésor (<see cref="LedgerTreasury"/>) note chaque mouvement sous le
/// motif que la simulation a ouvert (<see cref="LedgerTreasury.Counting"/>).
/// </summary>
public sealed class TreasuryLedger
{
    public const int Days = 30;

    private readonly List<(DateOnly Day, Dictionary<TreasuryFlow, (double In, double Out)> Flows)> _days = [];

    /// <summary>Ouvre un jour : les mouvements suivants y sont notés. Oublie ce qui a plus de <see cref="Days"/> jours.</summary>
    public void BeginDay(DateOnly day)
    {
        if (_days.Count > 0 && _days[^1].Day == day)
            return;
        _days.Add((day, []));
        _days.RemoveAll(d => d.Day.DayNumber <= day.DayNumber - Days);
    }

    /// <summary>Note un mouvement : positif s'il entre, négatif s'il sort.</summary>
    public void Note(TreasuryFlow flow, double amount)
    {
        if (amount == 0 || double.IsNaN(amount))
            return;
        // Avant la première journée (dépôt de départ, actions du jour 0), rien n'est noté : ce n'est pas un mouvement du jeu.
        if (_days.Count == 0)
            return;
        var flows = _days[^1].Flows;
        var (income, expense) = flows.GetValueOrDefault(flow);
        flows[flow] = amount > 0 ? (income + amount, expense) : (income, expense - amount);
    }

    /// <summary>Le premier jour relevé (null avant le premier mouvement).</summary>
    public DateOnly? Since => _days.Count == 0 ? null : _days[0].Day;

    /// <summary>Les entrées et sorties de chaque motif, cumulées sur les jours relevés.</summary>
    public IReadOnlyDictionary<TreasuryFlow, (double In, double Out)> Totals()
    {
        var totals = new Dictionary<TreasuryFlow, (double In, double Out)>();
        foreach (var (_, flows) in _days)
        {
            foreach (var (flow, (income, expense)) in flows)
            {
                var (i, o) = totals.GetValueOrDefault(flow);
                totals[flow] = (i + income, o + expense);
            }
        }
        return totals;
    }

    public static TreasuryFlow FlowOf(BudgetItem item) => item switch
    {
        BudgetItem.Grants => TreasuryFlow.Grants,
        BudgetItem.Construction => TreasuryFlow.Construction,
        BudgetItem.Roads => TreasuryFlow.Roads,
        BudgetItem.Investment => TreasuryFlow.Investment,
        BudgetItem.Supplements => TreasuryFlow.Supplements,
        BudgetItem.Prefectures => TreasuryFlow.Prefectures,
        _ => TreasuryFlow.Other,
    };
}

/// <summary>
/// Le trésor de l'État, qui note chaque mouvement dans son relevé (<see cref="TreasuryLedger"/>) sous le motif ouvert.
/// Il se comporte exactement comme un <see cref="Treasury"/>.
/// </summary>
public sealed class LedgerTreasury : Treasury
{
    public TreasuryLedger Ledger { get; } = new();

    private TreasuryFlow _flow = TreasuryFlow.Other;

    public override void Deposit(double amount)
    {
        base.Deposit(amount);
        Ledger.Note(_flow, amount);
    }

    public override bool TrySpend(double amount)
    {
        if (!base.TrySpend(amount))
            return false;
        Ledger.Note(_flow, -amount);
        return true;
    }

    /// <summary>Ouvre un motif jusqu'à la fin du <c>using</c> ; le motif d'avant revient ensuite.</summary>
    public Scope Counting(TreasuryFlow flow)
    {
        var previous = _flow;
        _flow = flow;
        return new Scope(this, previous);
    }

    /// <summary>Le trésor vu sous un motif fixe : chaque mouvement par lui est noté sous ce motif.</summary>
    public Treasury Under(TreasuryFlow flow) => new Tagged(this, flow);

    public readonly struct Scope(LedgerTreasury treasury, TreasuryFlow previous) : IDisposable
    {
        public void Dispose() => treasury._flow = previous;
    }

    private sealed class Tagged(LedgerTreasury treasury, TreasuryFlow flow) : Treasury
    {
        public override double Balance => treasury.Balance;

        public override void Deposit(double amount)
        {
            using var _ = treasury.Counting(flow);
            treasury.Deposit(amount);
        }

        public override bool TrySpend(double amount)
        {
            using var _ = treasury.Counting(flow);
            return treasury.TrySpend(amount);
        }
    }
}
