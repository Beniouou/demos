using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Domain.Economy;

/// <summary>
/// Approvisionnement en matières d'un bâtiment de transformation, chaque jour, avant de produire. Il prend ses
/// matières d'abord dans sa réserve (ce que ses lignes d'approvisionnement lui ont livré, voir <see cref="SupplyLines"/>),
/// puis dans le stockage de sa commune : ce qu'il y possède lui-même (pour un bâtiment public, le stock de son
/// propriétaire, la commune ou l'État), puis il achète le reste aux autres vendeurs, avec l'argent de son propriétaire
/// (caisse de la commune ou trésor pour un bâtiment public, caisse de l'entreprise sinon). Quand une matière manque, ou l'argent pour
/// l'acheter, la production baisse en proportion.
/// </summary>
public static class Supply
{
    /// <summary>
    /// Prend les matières nécessaires à la production prévue et renvoie la part de cette production réellement
    /// possible (entre 0 et 1). Ce que le bâtiment achète du produit <paramref name="sponsored"/> est payé, pour cette part, par cette
    /// caisse (l'eau gratuite d'une loi) ; il paie le reste, et tout quand elle est vide. Un produit que retient <paramref name="paysOwn"/>
    /// s'achète au prix du marché même dans le stock de son propriétaire, qui touche la vente (le combustible des bâtiments publics,
    /// décidé le 27 décembre 2026).
    /// </summary>
    public static double Acquire(
        Structure workplace,
        Production recipe,
        double plannedOutput,
        Market market,
        string communeId,
        Treasury treasury,
        Treasury? communeFund,
        Func<Structure, Treasury>? companyFundOf,
        IReadOnlyDictionary<string, SocialClass> classesById,
        Inventory? reserved = null,
        PurchaseRules? rules = null,
        Func<string, double>? marketCap = null,
        bool stateRun = false,
        (string ProductId, Treasury Fund, double Share)? sponsored = null,
        Func<string, bool>? paysOwn = null)
    {
        bool PaysOwn(string productId) => paysOwn?.Invoke(productId) == true;
        var materials = recipe.Materials;
        rules ??= PurchaseRules.Free;
        if (materials.Count == 0 || plannedOutput <= 0)
            return 1;

        var payer = PayerOf(workplace, communeId, treasury, communeFund, companyFundOf, classesById, stateRun);
        var needs = materials.Select(m => (m.ProductId, Needed: plannedOutput * m.Quantity)).ToList();

        // Ce que le bâtiment peut prendre au stockage de sa commune, produit par produit : ce qu'il y possède lui-même
        // (pour l'État, ce que l'État y a produit), puis ce qu'il peut acheter (rien s'il n'achète que par ses lignes,
        // sinon chez les vendeurs permis). Quand des bâtiments se partagent une matière qui manque, sa part
        // (<paramref name="marketCap"/>, voir WorkDay) borne le tout. Calculé avant de rien prendre.
        var ownOf = new Dictionary<string, double>();
        var onSaleOf = new Dictionary<string, double>();
        foreach (var (productId, _) in needs)
        {
            var cap = marketCap?.Invoke(productId) ?? double.PositiveInfinity;
            var own = PaysOwn(productId) ? 0 : Math.Min(market.QuantityOf(productId, payer.SellerId), cap);
            // Ce que son propriétaire garde hors vente reste à lui : ses bâtiments peuvent l'acheter.
            var onSale = !rules.MarketAllowed ? 0
                : PaysOwn(productId) ? market.QuantityForSale(productId, null, rules.SellerAllowed) + market.HeldOf(productId, payer.SellerId)
                : market.QuantityForSale(productId, payer.SellerId, rules.SellerAllowed);
            ownOf[productId] = own;
            onSaleOf[productId] = Math.Min(onSale, Math.Max(0, cap - own));
        }

        // Ce que le bâtiment a déjà, sans rien payer : sa réserve (livrée par ses lignes d'approvisionnement, déjà
        // payée), puis ce qu'il possède dans le stockage.
        double Owned(string productId) => (reserved?.QuantityOf(productId) ?? 0) + ownOf[productId];

        double OnSale(string productId) => onSaleOf[productId];

        // Part possible avec ce qui est en stock…
        var share = 1.0;
        foreach (var (productId, needed) in needs)
        {
            if (needed > 0)
                share = Math.Min(share, (Owned(productId) + OnSale(productId)) / needed);
        }

        // … puis avec l'argent pour acheter ce que le bâtiment ne possède pas déjà.
        double PriceOfPart((string ProductId, double Needed) n, double part) =>
            Math.Max(0, n.Needed * part - Owned(n.ProductId)) * market.PriceOf(n.ProductId);
        double PaidByOther(double part) => sponsored is { } other
            ? Math.Min(other.Share * needs.Where(n => n.ProductId == other.ProductId).Sum(n => PriceOfPart(n, part)), Math.Max(0, other.Fund.Balance))
            : 0;
        double CostOf(double part) => needs.Sum(n => PriceOfPart(n, part)) - PaidByOther(part);

        var money = payer.Available();
        if (CostOf(share) > money)
        {
            double low = 0, high = share;
            for (var step = 0; step < 40; step++)
            {
                var middle = (low + high) / 2;
                if (CostOf(middle) <= money)
                    low = middle;
                else
                    high = middle;
            }

            share = low;
        }

        if (share <= 0)
            return 0;

        var cost = CostOf(share);
        sponsored?.Fund.TrySpend(PaidByOther(share));
        payer.Spend(cost);
        foreach (var (productId, needed) in needs)
        {
            var taken = needed * share;
            var fromReserve = Math.Min(taken, reserved?.QuantityOf(productId) ?? 0);
            reserved?.TryRemove(productId, fromReserve);
            taken -= fromReserve;
            var own = Math.Min(taken, ownOf[productId]);
            market.TryWithdraw(productId, own, payer.SellerId);
            var bought = Math.Min(taken - own, OnSale(productId));
            if (bought <= 0)
                continue;
            if (!PaysOwn(productId))
            {
                market.TryBuy(productId, bought, exceptSellerId: payer.SellerId, allowed: rules.SellerAllowed);
                continue;
            }

            var fromSale = Math.Min(bought, market.QuantityForSale(productId, null, rules.SellerAllowed));
            market.TryBuy(productId, fromSale, allowed: rules.SellerAllowed);
            var fromHeld = Math.Min(bought - fromSale, market.HeldOf(productId, payer.SellerId));
            market.TryDeliver(productId, fromHeld, payer.SellerId, market.CostOf(productId, fromHeld), toOtherCommune: false);
        }

        return share;
    }

    internal sealed record Payer(string SellerId, Func<double> Available, Action<double> Spend);

    internal static Payer PayerOf(
        Structure workplace,
        string communeId,
        Treasury treasury,
        Treasury? communeFund,
        Func<Structure, Treasury>? companyFundOf,
        IReadOnlyDictionary<string, SocialClass> classesById,
        bool stateRun = false)
    {
        if (workplace.Ownership == Ownership.Public)
        {
            // Un bâtiment public achète avec l'argent de son propriétaire (décidé le 8 décembre 2026) : la caisse de sa
            // commune (sans relais du trésor, décidé le 25 novembre 2026), ou le trésor pour un bâtiment tenu par l'État.
            // Un bâtiment confié à un organisme est payé par la caisse de celui-ci (décidé le 27 décembre 2026).
            var payer = workplace.OrganizationId is not null && companyFundOf is not null ? companyFundOf(workplace)
                : stateRun || communeId == "" ? treasury : communeFund ?? treasury;
            return new Payer(PublicOwnership.SellerOf(stateRun, communeId), () => payer.Balance, amount => payer.TrySpend(Math.Min(amount, payer.Balance)));
        }

        if (companyFundOf?.Invoke(workplace) is { } fund)
            return new Payer(Market.CompanySellerId(workplace.Id), () => fund.Balance, amount => fund.TrySpend(Math.Min(amount, fund.Balance)));

        var owner = workplace.OwnerClassId is { } ownerId ? classesById.GetValueOrDefault(ownerId) : null;
        return new Payer(
            workplace.OwnerClassId ?? "",
            () => Math.Max(0, owner?.Wealth ?? 0),
            amount => { if (owner is not null) owner.Wealth -= amount; });
    }
}

/// <summary>
/// Ce qu'un bâtiment s'autorise à acheter au marché de sa commune (réglages des bâtiments publics, décidés le 19
/// novembre 2026) : rien s'il n'achète que par ses lignes d'approvisionnement, sinon chez les vendeurs que
/// <see cref="SellerAllowed"/> retient (null : tous).
/// </summary>
public sealed record PurchaseRules(bool MarketAllowed = true, Func<string, bool>? SellerAllowed = null)
{
    public static readonly PurchaseRules Free = new();
}
