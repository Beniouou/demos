using Demos.Application;
using Demos.Domain.Politics;
using Demos.Domain.Population;
using Demos.Game;
using Demos.Tests.Application;

namespace Demos.Tests.Game;

/// <summary>La page Service commun (27 décembre 2026) : ce que la vue montre, et les textes.</summary>
public class CommonServiceTextTests
{
    private const string Capital = PrototypeScenario.FirstCommuneId;

    private static CommonServiceCommuneView Commune(double given, double lacking, double unfunded, double bought = 10, double fund = 100) =>
        new("c", "Port-Neuf", 1, 100, 200, new Dictionary<Rank, double>(), given, bought, lacking, unfunded, fund, true);

    private static CommonServiceEntityView Entity(bool treasury, CommonServiceCommuneView commune) => new("e", "État", treasury, 0.1, 0.5, [commune]);

    [Theory]
    [InlineData(Capital, false)]
    [InlineData(null, true)]
    public void La_vue_montre_l_entite_qui_paie_ses_membres_et_son_surplus(string? level, bool treasuryCompletes)
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var view = new GameView(simulation);
        Assert.Empty(view.CommonServices());
        level ??= simulation.World.Structures.Values.Single(s => s.IsNational).Id;
        Assert.True(simulation.EnactAtStart(new Law("service", "Service commun", "travail", level,
            [new(Bricks.CommonService, LawSubject.Everyone, 1), new(Bricks.FreeDistribution, LawSubject.Everyone, 1)])));

        Assert.False(Assert.Single(Assert.Single(view.CommonServices()).Communes).HasDay);
        simulation.AdvanceDay();
        simulation.World.SetCommonServiceSurplus(level, 0.3);

        var entity = Assert.Single(view.CommonServices());
        var commune = Assert.Single(entity.Communes);
        Assert.Equal((level, treasuryCompletes, 0.3), (entity.PayerId, entity.TreasuryCompletes, entity.Surplus));
        Assert.True(commune.HasDay && commune.Members > 0 && commune.Members < commune.Residents);
        Assert.Equal(commune.Members, commune.MembersByRank.Values.Sum(), 6);
        Assert.InRange(commune.Served, 0, 1);
        Assert.InRange(commune.Unfunded, 0, commune.Lacking);
    }

    [Fact]
    public void L_alerte_dit_si_l_argent_ou_les_produits_manquent()
    {
        var served = Commune(given: 98, lacking: 2, unfunded: 2);
        var poor = Commune(given: 60, lacking: 40, unfunded: 30);
        var empty = Commune(given: 60, lacking: 40, unfunded: 0);

        Assert.Null(CommonServiceText.Warning(Entity(true, served), served));
        Assert.Contains("L'argent manque : remplissez la caisse de la commune ou le trésor", CommonServiceText.Warning(Entity(true, poor), poor));
        Assert.DoesNotContain("trésor", CommonServiceText.Warning(Entity(false, poor), poor));
        Assert.Contains("60 %", CommonServiceText.Warning(Entity(true, empty), empty));
        Assert.Contains("Les produits manquent", CommonServiceText.Warning(Entity(true, empty), empty));
    }

    [Fact]
    public void Le_surplus_et_la_duree_de_la_caisse_se_lisent_en_mots()
    {
        Assert.Equal("0 % (strict nécessaire)", CommonServiceText.Surplus(0));
        Assert.Equal("+20 %", CommonServiceText.Surplus(0.2));
        Assert.Equal("10 jours", CommonServiceText.FundDays(Commune(1, 0, 0)));
        Assert.Equal("1 jour", CommonServiceText.FundDays(Commune(1, 0, 0, fund: 15)));
        Assert.Equal("moins d'un jour", CommonServiceText.FundDays(Commune(1, 0, 0, fund: 0)));
        Assert.Equal("plus d'un an", CommonServiceText.FundDays(Commune(1, 0, 0, fund: 10_000)));
        Assert.Equal("rien à acheter", CommonServiceText.FundDays(Commune(1, 0, 0, bought: 0)));
        // Une caisse vide n'achète rien, mais il y avait à acheter.
        Assert.Equal("moins d'un jour", CommonServiceText.FundDays(Commune(10, 40, 40, bought: 0, fund: 5)));
        var brick = new GameView(PrototypeScenario.Create(GameData.Content())).LawBricks().Single(b => b.Id == Bricks.FreeDistribution);
        Assert.Equal("80 %", EnergyLawText.Value(brick, 0.8));
    }
}
