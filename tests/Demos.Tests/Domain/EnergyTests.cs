using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Population;
using Demos.Domain.Shared;

namespace Demos.Tests.Domain;

public class EnergyTests
{
    private static readonly ProductDefinition[] Products =
    [
        new("bois", "Bois", null, 2),
        new("charbon", "Charbon", null, 1),
        new("eau", "Eau", null, 0.1, Stockable: false),
    ];

    private static Dictionary<string, Structure> TownWith(Structure building) => new(TestTown.Structures) { [building.Id] = building };

    private static Structure Housing(string? heating = null) =>
        new("logements", "Logements", StructureKind.Building, "commune", HousingPlaces: 1_000, DailyRent: 1, HeatingProductId: heating);

    private static Dictionary<string, double> Run(Structure building, Market market, Season season, Treasury treasury) =>
        Energy.RunDaily(TownWith(building), s => s.Id == building.Id ? 1 : 0, season, _ => market, treasury, null, null, new Dictionary<string, SocialClass>());

    [Fact]
    public void Un_logement_se_chauffe_et_prend_son_eau_et_le_chauffage_double_en_hiver()
    {
        var market = new Market(Products);
        market.Offer("bois", 100, "camp");
        market.Offer("eau", 1_000, "puits");
        var treasury = new Treasury();
        treasury.Deposit(1_000);

        var shares = Run(Housing(), market, Season.Winter, treasury);

        // 1 000 places : 20 bois en hiver (0,01 × 2) et 100 eaux, payés par le trésor (logement public).
        Assert.Equal(1, shares["logements"], precision: 6);
        Assert.Equal(80, market.QuantityOf("bois"), precision: 6);
        Assert.Equal(900, market.QuantityOf("eau"), precision: 6);
        Assert.Equal(1_000 - 40 - 10, treasury.Balance, precision: 6);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void Un_batiment_public_paie_le_combustible_de_sa_commune_mais_pas_son_eau(double held)
    {
        var market = new Market(Products);
        var commune = Market.CommuneSellerId("commune");
        market.Offer("bois", 100, commune);
        market.Offer("eau", 1_000, commune);
        // Ce que la commune garde hors vente reste à elle : ses bâtiments peuvent l'acheter.
        market.SetHeld("bois", commune, held);
        var treasury = new Treasury();
        treasury.Deposit(1_000);

        var shares = Run(Housing(), market, Season.Winter, treasury);

        Assert.Equal(1, shares["logements"], precision: 6);
        Assert.Equal(80, market.QuantityOf("bois"), precision: 6);
        Assert.Equal(900, market.QuantityOf("eau"), precision: 6);
        // 20 bois à 2 ¤ ; la vente revient à la commune.
        Assert.Equal(1_000 - 40, treasury.Balance, precision: 6);
        Assert.Equal(40, market.EarnedWith(commune, "bois"), precision: 6);
        Assert.Equal(0, market.EarnedWith(commune, "eau"), precision: 6);
    }

    [Fact]
    public void Sans_argent_un_batiment_public_ne_prend_plus_le_combustible_de_sa_commune()
    {
        var market = new Market(Products);
        market.Offer("bois", 100, Market.CommuneSellerId("commune"));
        market.Offer("eau", 1_000, Market.CommuneSellerId("commune"));

        var shares = Run(Housing(), market, Season.Winter, new Treasury());

        Assert.Equal(0, shares["logements"], precision: 6);
        Assert.Equal(100, market.QuantityOf("bois"), precision: 6);
    }

    [Fact]
    public void Une_entreprise_se_chauffe_toujours_avec_son_propre_combustible_sans_payer()
    {
        var market = new Market(Products);
        var camp = new Structure("camp-prive", "Camp privé", StructureKind.Building, "commune", Jobs: 100, Ownership: Ownership.Private);
        market.Offer("bois", 100, Market.CompanySellerId(camp.Id));
        market.Offer("eau", 1_000, "puits");
        var fund = new Treasury();
        fund.Deposit(100);

        Energy.RunDaily(TownWith(camp), s => s.Id == camp.Id ? 1 : 0, Season.Winter, _ => market, new Treasury(), null, _ => fund,
            new Dictionary<string, SocialClass>());

        // 2 bois pris chez elle ; seule l'eau est payée : 10 à 0,1 ¤.
        Assert.Equal(98, market.QuantityOf("bois"), precision: 6);
        Assert.Equal(99, fund.Balance, precision: 6);
    }

    [Fact]
    public void En_ete_on_chauffe_moitie_moins_et_le_charbon_peut_remplacer_le_bois()
    {
        var market = new Market(Products);
        market.Offer("charbon", 100, "mine");
        market.Offer("eau", 1_000, "puits");
        var treasury = new Treasury();
        treasury.Deposit(1_000);

        // 1 000 places : 5 charbons en été (0,01 × 0,5), puis 10 au printemps.
        Run(Housing("charbon"), market, Season.Summer, treasury);
        Assert.Equal(95, market.QuantityOf("charbon"), precision: 6);

        Run(Housing("charbon"), market, Season.Spring, treasury);
        Assert.Equal(85, market.QuantityOf("charbon"), precision: 6);
    }

    [Fact]
    public void Un_logement_sans_assez_d_energie_n_offre_qu_une_partie_de_ses_places()
    {
        var market = new Market(Products);
        market.Offer("bois", 100, "camp");
        market.Offer("eau", 50, "puits");
        var treasury = new Treasury();
        treasury.Deposit(1_000);
        var building = Housing();

        var shares = Run(building, market, Season.Winter, treasury);

        // La moitié de l'eau nécessaire : la moitié des places.
        Assert.Equal(0.5, shares["logements"], precision: 6);
        var workers = new SocialClass("ouvriers", "Ouvriers", Rank.Workers, new Ideology(Pole.A, Pole.A, Pole.A), 1_000) { Wealth = 10_000 };
        workers.SetResidence("commune", 1);
        Demos.Domain.Economy.Housing.RunDaily(TownWith(building), [workers], treasury, energyShareOf: s => shares.GetValueOrDefault(s.Id, 1));
        Assert.Equal(0.5, workers.HousingCoverage, precision: 6);
    }

    [Fact]
    public void L_eau_ne_se_stocke_pas()
    {
        var market = new Market(Products);
        market.Offer("eau", 1_000, "puits");
        var structures = new Dictionary<string, Structure>(TestTown.Structures)
        {
            ["camp"] = new("camp", "Camp", StructureKind.Building, "commune", StorageCapacity: 10_000),
        };

        Storage.ApplyDaily(["commune"], structures, Products, _ => market);

        Assert.Equal(0, market.QuantityOf("eau"), precision: 6);
    }

    [Fact]
    public void Le_chauffage_vient_d_abord_de_la_reserve_puis_la_reserve_se_remplit()
    {
        var market = new Market(Products);
        market.Offer("bois", 2_000, "camp");
        market.Offer("eau", 1_000, "puits");
        var treasury = new Treasury();
        treasury.Deposit(100_000);
        var building = Housing();
        var stock = new Inventory();
        stock.Add("bois", 500);

        // Hiver : 20 bois pris dans la réserve, rien acheté pour chauffer ; puis la réserve se remplit jusqu'à 1 200
        // (1 000 places × 0,01 × 120 jours) : 720 bois achetés.
        Energy.RunDaily(TownWith(building), s => s.Id == building.Id ? 1 : 0, Season.Winter, _ => market, treasury, null, null,
            new Dictionary<string, SocialClass>(), _ => stock);
        Assert.Equal(1_200, stock.QuantityOf("bois"), precision: 6);
        Assert.Equal(2_000 - 720, market.QuantityOf("bois"), precision: 6);

        // Été : 5 bois pris dans la réserve, puis rachetés pour la remplir.
        Energy.RunDaily(TownWith(building), s => s.Id == building.Id ? 1 : 0, Season.Summer, _ => market, treasury, null, null,
            new Dictionary<string, SocialClass>(), _ => stock);
        Assert.Equal(1_200, stock.QuantityOf("bois"), precision: 6);
        Assert.Equal(2_000 - 725, market.QuantityOf("bois"), precision: 6);
    }

    [Fact]
    public void L_eau_se_garde_dans_un_chateau_d_eau()
    {
        var market = new Market(Products);
        market.Offer("eau", 1_000, "puits");
        var structures = new Dictionary<string, Structure>(TestTown.Structures)
        {
            ["camp"] = new("camp", "Camp", StructureKind.Building, "commune", StorageCapacity: 10_000),
            ["chateau"] = new("chateau", "Château d'eau", StructureKind.Building, "commune", StorageCapacity: 300,
                StorageKind: StorageKind.Specific, StorageProductId: "eau"),
        };

        Storage.ApplyDaily(["commune"], structures, Products, _ => market);

        // Le château d'eau en garde 300 ; le reste est perdu, même avec de la place au camp.
        Assert.Equal(300, market.QuantityOf("eau"), precision: 6);
    }

    [Fact]
    public void Une_forge_chauffe_autant_toute_l_annee()
    {
        var forge = new Structure("forge", "Forge", StructureKind.Building, "commune", Jobs: 100, HeatingProductId: "charbon");

        foreach (var season in Enum.GetValues<Season>())
        {
            var heating = Energy.NeedsOf(forge, tier: 1, season, constantHeating: true).Single(n => n.ProductId == "charbon");
            Assert.Equal(Energy.HeatingPerUnit, heating.Quantity, precision: 6);
        }

        // Un bâtiment ordinaire, lui, suit les saisons.
        Assert.Equal(2 * Energy.HeatingPerUnit, Energy.NeedsOf(forge, tier: 1, Season.Winter).Single(n => n.ProductId == "charbon").Quantity, precision: 6);
    }

    [Fact]
    public void Un_batiment_de_la_liste_2_n_a_pas_encore_besoin_de_chauffage_ni_d_eau()
    {
        Assert.Empty(Energy.NeedsOf(Housing(), tier: 2, Season.Winter));
    }
}
