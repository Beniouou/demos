namespace Demos.Application;

/// <summary>Ce qu'un motif a fait entrer et sortir du trésor sur les derniers jours.</summary>
public sealed record TreasuryFlowView(TreasuryFlow Flow, double In, double Out);

/// <summary>Les mouvements du trésor sur les derniers jours (au plus 30), par motif, depuis <paramref name="Since"/>.</summary>
public sealed record TreasuryFlowsView(DateOnly? Since, int Days, IReadOnlyList<TreasuryFlowView> Flows)
{
    public double In => Flows.Sum(f => f.In);
    public double Out => Flows.Sum(f => f.Out);
}

/// <summary>
/// Le mois du trésor pour Économie → Budget (22 décembre 2026, Socle, « Données affichées, Économie ») : les mouvements du
/// relevé (30 derniers jours), le solde du mois et, au rythme actuel, le jour où le trésor serait vide.
/// </summary>
public sealed record TreasuryOutlookView(TreasuryFlowsView Flows, double Balance, DateOnly Today)
{
    /// <summary>Au-delà, le trésor ne se viderait pas avant un siècle : on ne donne pas de date.</summary>
    public const int HorizonDays = 36_500;

    /// <summary>Les entrées moins les sorties sur les jours du relevé.</summary>
    public double Net => Flows.In - Flows.Out;

    /// <summary>Le solde moyen par jour (0 sans relevé).</summary>
    public double DailyNet => Flows.Days > 0 ? Net / Flows.Days : 0;

    /// <summary>Vrai si le trésor monte (ou ne bouge pas) au rythme actuel.</summary>
    public bool Rising => DailyNet >= 0;

    /// <summary>
    /// Au rythme actuel, le jour où le trésor serait vide (aujourd'hui s'il l'est déjà) ; null s'il monte, sans relevé,
    /// ou au-delà d'un siècle.
    /// </summary>
    public DateOnly? EmptyOn
    {
        get
        {
            if (Flows.Days == 0 || DailyNet >= 0)
                return null;
            if (Balance <= 0)
                return Today;
            var days = Math.Ceiling(Balance / -DailyNet);
            return days > HorizonDays ? null : Today.AddDays((int)days);
        }
    }
}

/// <summary>Le relevé du trésor, en lecture (16 décembre 2026), pour le détail au survol de la barre du haut.</summary>
public sealed partial class GameView
{
    /// <summary>Le mois du trésor : relevé, solde et date à laquelle il serait vide (Économie → Budget).</summary>
    public TreasuryOutlookView TreasuryOutlook() => new(TreasuryFlows(), TreasuryBalance, Today);

    public TreasuryFlowsView TreasuryFlows()
    {
        var ledger = World.Treasury.Ledger;
        var since = ledger.Since;
        var days = since is { } start ? Today.DayNumber - start.DayNumber + 1 : 0;
        var flows = ledger.Totals().Select(t => new TreasuryFlowView(t.Key, t.Value.In, t.Value.Out)).OrderBy(f => f.Flow).ToList();
        return new TreasuryFlowsView(since, Math.Max(0, days), flows);
    }
}
