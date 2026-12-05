using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Tests.Domain;

/// <summary>L'allocation chômage et les loyers publics versés à la commune (décidé le 29 novembre 2026).</summary>
public class UnemploymentBenefitTests
{
    private static SocialClass Unemployed(long population)
    {
        // Sans emploi enregistré, tous les membres sont au chômage.
        var group = new SocialClass("ouvriers", "Ouvriers", Rank.Workers, new Ideology(Pole.A, Pole.A, Pole.A), population);
        group.SetResidence("commune", 1);
        return group;
    }

    [Fact]
    public void Chaque_chomeur_recoit_le_montant_paye_par_la_caisse_de_l_entite()
    {
        var group = Unemployed(100);
        var fund = new Treasury();
        fund.Deposit(1_000);

        var paid = UnemploymentBenefit.PayDaily([group], _ => (0.2, "commune"), _ => fund);

        Assert.Equal(20, paid["commune"], 6);
        Assert.Equal(20, group.Wealth, 6);
        Assert.Equal(980, fund.Balance, 6);
    }

    [Fact]
    public void Une_caisse_trop_petite_paie_au_prorata()
    {
        var group = Unemployed(100);
        var fund = new Treasury();
        fund.Deposit(5);

        UnemploymentBenefit.PayDaily([group], _ => (0.2, "commune"), _ => fund);

        Assert.Equal(5, group.Wealth, 6);
        Assert.Equal(0, fund.Balance, 6);
    }

    [Fact]
    public void Le_loyer_d_un_logement_public_va_a_la_caisse_publique_donnee()
    {
        var structures = new[]
        {
            new Structure("etat", "État", StructureKind.PoliticalEntity, null),
            new Structure("commune", "Commune", StructureKind.PoliticalEntity, "etat"),
            new Structure("logements", "Logements", StructureKind.Building, "commune", HousingPlaces: 100, DailyRent: 0.1),
        }.ToDictionary(s => s.Id);
        var group = Unemployed(100);
        group.Wealth = 1_000;
        var treasury = new Treasury();
        var communeFund = new Treasury();

        Housing.RunDaily(structures, [group], treasury, publicFundOf: _ => communeFund);

        Assert.Equal(10, communeFund.Balance, 6);
        Assert.Equal(0, treasury.Balance, 6);
    }
}
