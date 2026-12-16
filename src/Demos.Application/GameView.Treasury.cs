namespace Demos.Application;

/// <summary>Ce qu'un motif a fait entrer et sortir du trésor sur les derniers jours.</summary>
public sealed record TreasuryFlowView(TreasuryFlow Flow, double In, double Out);

/// <summary>Les mouvements du trésor sur les derniers jours (au plus 30), par motif, depuis <paramref name="Since"/>.</summary>
public sealed record TreasuryFlowsView(DateOnly? Since, int Days, IReadOnlyList<TreasuryFlowView> Flows)
{
    public double In => Flows.Sum(f => f.In);
    public double Out => Flows.Sum(f => f.Out);
}

/// <summary>Le relevé du trésor, en lecture (16 décembre 2026), pour le détail au survol de la barre du haut.</summary>
public sealed partial class GameView
{
    public TreasuryFlowsView TreasuryFlows()
    {
        var ledger = World.Treasury.Ledger;
        var since = ledger.Since;
        var days = since is { } start ? Today.DayNumber - start.DayNumber + 1 : 0;
        var flows = ledger.Totals().Select(t => new TreasuryFlowView(t.Key, t.Value.In, t.Value.Out)).OrderBy(f => f.Flow).ToList();
        return new TreasuryFlowsView(since, Math.Max(0, days), flows);
    }
}
