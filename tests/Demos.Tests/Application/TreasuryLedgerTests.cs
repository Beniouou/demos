using Demos.Application;

namespace Demos.Tests.Application;

/// <summary>Le relevé du trésor (16 décembre 2026) : ses entrées et sorties expliquent l'écart du trésor, sur 30 jours.</summary>
public class TreasuryLedgerTests
{
    [Fact]
    public void Le_releve_ne_garde_que_les_30_derniers_jours()
    {
        var ledger = new TreasuryLedger();
        var start = new DateOnly(1900, 1, 1);
        for (var day = 0; day < 40; day++)
        {
            ledger.BeginDay(start.AddDays(day));
            ledger.Note(TreasuryFlow.Taxes, 10);
            ledger.Note(TreasuryFlow.Grants, -4);
        }

        Assert.Equal(start.AddDays(10), ledger.Since);
        Assert.Equal((300, 0), ledger.Totals()[TreasuryFlow.Taxes]);
        Assert.Equal((0, 120), ledger.Totals()[TreasuryFlow.Grants]);
    }

    [Fact]
    public void Les_entrees_moins_les_sorties_font_l_ecart_du_tresor()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var view = new GameView(simulation);
        var before = view.TreasuryBalance;

        for (var day = 0; day < 20; day++)
            simulation.AdvanceDay();

        var flows = view.TreasuryFlows();
        Assert.Equal(20, flows.Days);
        Assert.Equal(view.TreasuryBalance - before, flows.In - flows.Out, precision: 3);
        Assert.Contains(flows.Flows, f => f.Flow == TreasuryFlow.Taxes && f.In > 0);
    }
}
