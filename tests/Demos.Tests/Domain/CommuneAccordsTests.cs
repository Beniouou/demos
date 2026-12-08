using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Tests.Domain;

/// <summary>
/// Les accords entre communes (décidé le 8 décembre 2026) : envois quotidiens du stock communal, au prix du marché, au prix
/// coûtant ou en don, dans les règles du transport.
/// </summary>
public class CommuneAccordsTests
{
    private static readonly ProductDefinition[] Products = [new("bois", "Bois", null, 10)];

    private sealed class Setup
    {
        public Market From { get; } = new(Products);
        public Market To { get; } = new(Products);
        public Treasury FromFund { get; } = new();
        public Treasury ToFund { get; } = new();
        public List<Shipment> Shipments { get; } = [];
        public Dictionary<string, double> Capacity { get; } = new() { ["a"] = 1_000, ["b"] = 1_000 };

        public Setup(double stock, double toMoney)
        {
            From.SetPrice("bois", 10);
            From.Offer("bois", stock, Market.CommuneSellerId("a"));
            ToFund.Deposit(toMoney);
        }

        public Dictionary<string, double> Run(CommuneAccord accord, bool canTrade = true) =>
            CommuneAccords.RunDaily([accord], c => c == "a" ? From : To, c => c == "a" ? FromFund : ToFund,
                (_, _) => canTrade, (_, _) => 0.1, (_, _) => 2, (from, _) => from, Capacity, Shipments.Add);
    }

    private static CommuneAccord Accord(double quantity, AccordPrice price) => new("accord-1", "a", "b", "bois", quantity, price);

    [Fact]
    public void Au_prix_du_marche_la_commune_qui_recoit_paie_et_le_chargement_arrive_dans_son_stock()
    {
        var setup = new Setup(stock: 500, toMoney: 10_000);

        var sent = setup.Run(Accord(100, AccordPrice.Market));

        Assert.Equal(100, sent["accord-1"], 6);
        Assert.Equal(400, setup.From.QuantityOf("bois", Market.CommuneSellerId("a")), 6);
        Assert.Equal(9_000, setup.ToFund.Balance, 6);
        Assert.Equal(1_000, setup.From.CollectEarnings()[Market.CommuneSellerId("a")], 6);
        var shipment = Assert.Single(setup.Shipments);
        Assert.Equal(90, shipment.Quantity, 6);
        Assert.Equal(Market.CommuneSellerId("b"), shipment.SellerId);
        Assert.Equal(2, shipment.DaysLeft);
        Assert.Equal(900, setup.Capacity["a"], 6);
    }

    [Fact]
    public void Le_prix_coutant_retire_la_marge_et_le_don_ne_coute_rien()
    {
        var cost = new Setup(stock: 500, toMoney: 10_000);
        cost.Run(Accord(100, AccordPrice.Cost));
        Assert.Equal(10_000 - 100 * 10 / (1 + Pricing.Margin), cost.ToFund.Balance, 6);

        var gift = new Setup(stock: 500, toMoney: 0);
        Assert.Equal(100, gift.Run(Accord(100, AccordPrice.Gift))["accord-1"], 6);
        Assert.Equal(0, gift.ToFund.Balance, 6);
    }

    [Fact]
    public void Il_ne_part_que_ce_qui_est_au_stock_ce_que_la_commune_peut_payer_et_ce_que_permet_la_capacite()
    {
        Assert.Equal(30, new Setup(stock: 30, toMoney: 10_000).Run(Accord(100, AccordPrice.Market))["accord-1"], 6);
        Assert.Equal(25, new Setup(stock: 500, toMoney: 250).Run(Accord(100, AccordPrice.Market))["accord-1"], 6);

        var tight = new Setup(stock: 500, toMoney: 10_000);
        tight.Capacity["a"] = 40;
        Assert.Equal(40, tight.Run(Accord(100, AccordPrice.Market))["accord-1"], 6);

        Assert.Empty(new Setup(stock: 500, toMoney: 10_000).Run(Accord(100, AccordPrice.Market), canTrade: false));
    }

    [Fact]
    public void Chaque_prix_a_son_pole_et_la_signature_suit_la_formule_du_budget()
    {
        Assert.Equal(Orientation.FromCode("LI"), CommuneAccords.PoleOf(AccordPrice.Market));
        Assert.Equal(Orientation.FromCode("CO"), CommuneAccords.PoleOf(AccordPrice.Cost));
        Assert.Equal(Orientation.FromCode("EG"), CommuneAccords.PoleOf(AccordPrice.Gift));

        var settings = new BalanceSettings();
        // 100 par jour à 10 : 365 000 sur un an, soit 20 + 365 × le coût par mille.
        Assert.Equal(settings.BudgetVoteBaseCost + 365 * settings.BudgetVoteCostPerThousand,
            CommuneAccords.LegitimacyCostOf(100, 10, settings), 6);
    }
}
