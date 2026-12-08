using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Tests.Application;

/// <summary>
/// L'aide de l'État aux communes pauvres (décidé le 8 décembre 2026) : la dotation de projet pour un chantier communal,
/// la rallonge de dotation et le prêt aux communes, ouvert par une loi.
/// </summary>
public class CommuneAidTests
{
    private const string Capital = PrototypeScenario.FirstCommuneId;
    private const string Materials = "materiaux-de-construction";
    private static readonly Orientation LI = Orientation.FromCode("LI");

    /// <summary>
    /// La capitale sans réserve ni stock de matériaux : tout s'achète au stock de l'État, au prix du marché. Sa caisse est
    /// vidée puis remise à <paramref name="share"/> de ce que coûte un grenier.
    /// </summary>
    private static (Simulation Simulation, BuildingType Type, double Cost) PoorCommune(double share)
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var world = simulation.World;
        world.ConstructionReserveOf(Capital).Keep(Materials, 0);
        world.MarketOf(Capital).Keep(Materials, 0);
        world.MarketOf(Capital).Offer(Materials, 5_000, Market.StateSellerId(Capital));
        var type = world.BuildingTypes["grenier"];
        var cost = simulation.PlanConstruction(type, Capital).Money;
        var fund = world.CommuneFundOf(Capital);
        fund.TrySpend(fund.Balance);
        fund.Deposit(cost * share);
        return (simulation, type, cost);
    }

    [Fact]
    public void La_dotation_de_projet_paie_une_part_du_chantier_communal_quand_la_caisse_ne_suffit_pas()
    {
        var (simulation, type, cost) = PoorCommune(0.3);
        var world = simulation.World;
        Assert.True(cost > 0);
        Assert.True(simulation.NeedsProjectGrant(type, Capital));
        Assert.False(simulation.Build(type.Build("grenier-a", Capital), PaymentMode.StockFirst).Started);

        var envelope = world.EnvelopeOf(BudgetItem.Construction).Balance;
        // Demandé à 100 % : le plafond (80 %) s'applique ; la commune paie les 20 % qui restent.
        var outcome = simulation.Build(type.Build("grenier-b", Capital), PaymentMode.StockFirst, projectGrantShare: 1);

        Assert.True(outcome.Started, outcome.Problem);
        Assert.Equal(envelope - cost * Simulation.ProjectGrantMaxShare, world.EnvelopeOf(BudgetItem.Construction).Balance, 3);
        Assert.Equal(cost * (0.3 - (1 - Simulation.ProjectGrantMaxShare)), world.CommuneFundBalanceOf(Capital), 3);
        Assert.False(world.Structures.ContainsKey("grenier-b") && world.Structures["grenier-b"].StateOwned);
    }

    [Fact]
    public void La_dotation_de_projet_n_est_pas_prise_quand_la_caisse_suffit()
    {
        var (simulation, type, cost) = PoorCommune(1.5);
        var world = simulation.World;
        Assert.False(simulation.NeedsProjectGrant(type, Capital));
        var envelope = world.EnvelopeOf(BudgetItem.Construction).Balance;

        var outcome = simulation.Build(type.Build("grenier-a", Capital), PaymentMode.StockFirst, projectGrantShare: 0.5);

        Assert.True(outcome.Started, outcome.Problem);
        Assert.Equal(envelope, world.EnvelopeOf(BudgetItem.Construction).Balance, 6);
        Assert.Equal(cost * 0.5, world.CommuneFundBalanceOf(Capital), 3);
    }

    [Fact]
    public void Trop_peu_pour_sa_part_la_commune_ne_lance_pas_le_chantier_meme_aidee()
    {
        var (simulation, type, _) = PoorCommune(0.1);

        var outcome = simulation.Build(type.Build("grenier-a", Capital), PaymentMode.StockFirst, projectGrantShare: 0.8);

        Assert.False(outcome.Started);
        Assert.Contains("dotation de projet", outcome.Problem);
    }

    [Fact]
    public void La_rallonge_est_versee_chaque_mois_avec_la_dotation_puis_s_arrete()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var world = simulation.World;
        Assert.True(simulation.SetCommuneSupplement(Capital, 24, 2));
        var expected = 24.0 / 12 * world.Residents(Capital);

        simulation.AdvanceDay();

        Assert.Equal(expected, world.Budget.SpentOn(BudgetItem.Supplements), 3);
        Assert.Equal(1, world.CommuneAid.SupplementOf(Capital)!.MonthsLeft);
        for (var month = 0; month < 2; month++)
        {
            var current = simulation.Clock.Today.Month;
            while (simulation.Clock.Today.Month == current)
                simulation.AdvanceDay();
        }
        Assert.Null(world.CommuneAid.SupplementOf(Capital));
    }

    [Fact]
    public void Sans_poste_Rallonges_la_rallonge_est_prise_sur_les_dotations()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var world = simulation.World;
        var budget = world.Budget;
        budget.Record(BudgetItem.Supplements, budget.Current[BudgetItem.Supplements]);
        simulation.SetCommuneSupplement(Capital, 24, 3);
        var grants = world.Communes.Sum(c => budget.Current[BudgetItem.Grants] / 12 * world.Residents(c.Id));
        var before = world.Communes.Sum(c => world.CommuneFundBalanceOf(c.Id));

        simulation.AdvanceDay();

        // Les dotations ne dépensent pas plus : la rallonge vient de leur part (une seule commune ici).
        Assert.Equal(grants, budget.SpentOn(BudgetItem.Grants), 3);
        Assert.Equal(budget.Current[BudgetItem.Supplements], budget.SpentOn(BudgetItem.Supplements), 6);
        Assert.True(world.Communes.Sum(c => world.CommuneFundBalanceOf(c.Id)) - before <= grants + 1e-3);
    }

    [Fact]
    public void Sans_loi_l_Etat_ne_prete_pas_aux_communes()
    {
        var simulation = PrototypeScenario.Create(GameData.Content(), StartingLaws.None);

        Assert.Null(simulation.CommuneLoanTerms);
        Assert.Equal(CommuneLoanOutcome.NoLaw, simulation.TryLendToCommune(Capital, 1_000));
    }

    [Fact]
    public void Avec_la_loi_l_Etat_prete_et_retient_la_mensualite_sur_la_dotation()
    {
        var simulation = PrototypeScenario.Create(GameData.Content(), StartingLaws.None);
        var world = simulation.World;
        world.Legitimacy.Add(LI, 500);
        var draftId = simulation.DraftFromTemplate("prets-communes")!;
        Assert.Contains(LI, simulation.CostOf(draftId).Keys);
        Assert.Equal(LawVoteOutcome.Voted, simulation.TryVote(draftId));
        var month = simulation.Clock.Today.Month;
        while (simulation.Clock.Today.Month == month)
            simulation.AdvanceDay();

        var terms = simulation.CommuneLoanTerms!;
        Assert.Equal(30_000, terms.Ceiling, 6);
        Assert.Equal(0.05, terms.AnnualRate, 6);
        Assert.Equal(24, terms.Months);

        Assert.Equal(CommuneLoanOutcome.AboveCeiling, simulation.TryLendToCommune(Capital, 40_000));
        var fund = world.CommuneFundBalanceOf(Capital);
        var investment = world.Budget.SpentOn(BudgetItem.Investment);
        Assert.Equal(CommuneLoanOutcome.Lent, simulation.TryLendToCommune(Capital, 12_000));
        Assert.Equal(fund + 12_000, world.CommuneFundBalanceOf(Capital), 3);
        Assert.Equal(investment + 12_000, world.Budget.SpentOn(BudgetItem.Investment), 3);
        Assert.Equal(CommuneLoanOutcome.AlreadyIndebted, simulation.TryLendToCommune(Capital, 1_000));

        var loan = world.CommuneAid.LoanOf(Capital)!;
        Assert.Equal(CommuneAid.MonthlyPaymentOf(12_000, 0.05, 24), loan.MonthlyPayment, 6);
        Assert.True(loan.Owed > 12_000);

        month = simulation.Clock.Today.Month;
        while (simulation.Clock.Today.Month == month)
            simulation.AdvanceDay();
        Assert.Equal(loan.Owed - loan.MonthlyPayment, world.CommuneAid.LoanOf(Capital)!.Owed, 3);
    }

    [Fact]
    public void La_mensualite_rembourse_le_capital_et_les_interets()
    {
        Assert.Equal(1_000, CommuneAid.MonthlyPaymentOf(12_000, 0, 12), 9);
        var payment = CommuneAid.MonthlyPaymentOf(12_000, 0.06, 12);
        Assert.Equal(1_032.80, payment, 2);

        var aid = new CommuneAid();
        aid.Lend("c", 12_000, new LoanTerms(20_000, 0, 12));
        Assert.Equal(400, aid.Repay("c", 400), 9);
        Assert.Equal(1_000, aid.Repay("c", 5_000), 9);
        Assert.Equal(0, aid.Repay("c", 0), 9);
        Assert.Equal(12_000 - 1_400, aid.LoanOf("c")!.Owed, 9);
    }
}
