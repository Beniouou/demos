using Demos.Domain.Politics;

namespace Demos.Domain.Economy;

/// <summary>Le prix d'un accord entre communes (décidé le 8 décembre 2026) ; chacun a son pôle.</summary>
public enum AccordPrice
{
    /// <summary>Au prix du marché de la commune qui envoie : pôle LI.</summary>
    Market,

    /// <summary>Au prix coûtant (le prix du marché sans la marge) : pôle CO.</summary>
    Cost,

    /// <summary>En don, gratuit : pôle EG.</summary>
    Gift,
}

/// <summary>
/// Un accord entre communes (décidé le 8 décembre 2026) : la commune <paramref name="FromCommuneId"/> envoie chaque jour
/// <paramref name="QuantityPerDay"/> d'un produit de son stock communal à <paramref name="ToCommuneId"/>, qui le reçoit
/// dans son propre stock communal.
/// </summary>
public sealed record CommuneAccord(string Id, string FromCommuneId, string ToCommuneId, string ProductId, double QuantityPerDay, AccordPrice Price);

/// <summary>
/// Les accords entre communes (décidé le 8 décembre 2026) : ils passent avant les échanges automatiques du soir, juste
/// après les lignes d'approvisionnement entre communes, et suivent les règles du transport (bâtiment logistique, capacité
/// d'envoi, durée du trajet, perte en route). La commune qui reçoit paie ce qui part, au prix de l'accord, à la caisse de
/// celle qui envoie ; un don ne se paie pas.
/// </summary>
public static class CommuneAccords
{
    /// <summary>Le pôle d'un prix : marché LI, coûtant CO, don EG.</summary>
    public static Orientation PoleOf(AccordPrice price) => price switch
    {
        AccordPrice.Market => Orientation.FromCode("LI"),
        AccordPrice.Cost => Orientation.FromCode("CO"),
        _ => Orientation.FromCode("EG"),
    };

    /// <summary>Le prix d'une unité selon l'accord : le prix du marché, le prix coûtant (sans la marge) ou rien.</summary>
    public static double UnitPrice(AccordPrice price, double marketPrice) => price switch
    {
        AccordPrice.Market => marketPrice,
        AccordPrice.Cost => marketPrice / (1 + Pricing.Margin),
        _ => 0,
    };

    /// <summary>
    /// Ce que coûte la signature d'un accord, dans le pôle de son prix (décidé le 8 décembre 2026, chiffres du vote du
    /// budget) : le coût de base plus une part de la valeur d'un an de livraisons au prix du marché.
    /// </summary>
    public static double LegitimacyCostOf(double quantityPerDay, double marketPrice, BalanceSettings settings) =>
        settings.BudgetVoteBaseCost + Math.Max(0, quantityPerDay) * 365 * Math.Max(0, marketPrice) / 1000 * settings.BudgetVoteCostPerThousand;

    /// <summary>
    /// Les envois du jour, accord par accord, dans l'ordre de signature : ce qu'il reste au stock de la commune qui envoie,
    /// dans la capacité d'envoi qui reste et ce que la commune qui reçoit peut payer. Renvoie ce qui est parti par accord.
    /// </summary>
    public static Dictionary<string, double> RunDaily(
        IReadOnlyList<CommuneAccord> accords,
        Func<string, Market> marketOf,
        Func<string, Treasury> communeFundOf,
        Func<string, string, bool> canTrade,
        Func<string, string, double> transportLossOf,
        Func<string, string, int> travelDaysOf,
        Func<string, string, string> capacityHolderOf,
        Dictionary<string, double> capacityLeft,
        Action<Shipment> dispatch,
        Action<string, string, double>? shipped = null)
    {
        var sentByAccord = new Dictionary<string, double>();
        foreach (var accord in accords)
        {
            var (from, to, productId) = (accord.FromCommuneId, accord.ToCommuneId, accord.ProductId);
            if (from == to || !canTrade(from, to))
                continue;

            var market = marketOf(from);
            var seller = Market.CommuneSellerId(from);
            var holder = capacityHolderOf(from, to);
            var sent = Math.Min(accord.QuantityPerDay, market.QuantityOf(productId, seller));
            sent = Math.Min(sent, Math.Max(0, capacityLeft.GetValueOrDefault(holder)));
            var price = UnitPrice(accord.Price, market.PriceOf(productId));
            var payer = communeFundOf(to);
            if (price > 0)
                sent = Math.Min(sent, Math.Max(0, payer.Balance) / price);
            if (sent <= 1e-9 || !market.TryDeliver(productId, sent, seller, sent * price, toOtherCommune: true))
                continue;
            if (price > 0)
                payer.TrySpend(Math.Min(sent * price, payer.Balance));

            capacityLeft[holder] = capacityLeft.GetValueOrDefault(holder) - sent;
            shipped?.Invoke(from, to, sent);
            var loss = transportLossOf(from, to);
            var arrived = sent * (1 - loss);
            market.CountLostInTransit(productId, sent - arrived);
            var days = Math.Max(1, travelDaysOf(from, to));
            // Le chargement arrive dans le stock communal de la commune qui reçoit : il est à elle.
            dispatch(new Shipment(from, to, productId, Market.CommuneSellerId(to), arrived, days, null, days));
            sentByAccord[accord.Id] = sent;
        }

        return sentByAccord;
    }
}
