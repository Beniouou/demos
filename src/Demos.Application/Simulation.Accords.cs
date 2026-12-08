using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Application;

/// <summary>Ce qu'a donné la signature d'un accord entre communes.</summary>
public enum AccordOutcome
{
    Signed,
    UnknownCommune,

    /// <summary>Une commune ne passe pas d'accord avec elle-même.</summary>
    SameCommune,

    /// <summary>Produit inconnu, ou qui ne se stocke pas (il ne voyage pas entre communes).</summary>
    NotStockable,

    InvalidQuantity,
    NotEnoughLegitimacy,
}

/// <summary>
/// Les accords entre communes (décidé le 8 décembre 2026) : la signature coûte de la légitimité dans le pôle de son prix
/// (marché LI, coûtant CO, don EG), à crédit si besoin comme un vote ; rompre est gratuit. Les envois du jour sont dans
/// <see cref="CommuneAccords.RunDaily"/>.
/// </summary>
public sealed partial class Simulation
{
    private int _nextAccordNumber = 1;

    /// <summary>Le coût de la signature d'un accord, dans le pôle de son prix, au prix du marché de la commune qui envoie.</summary>
    public (Orientation Pole, double Amount) AccordCostOf(string fromCommuneId, string productId, double quantityPerDay, AccordPrice price) =>
        (CommuneAccords.PoleOf(price),
            CommuneAccords.LegitimacyCostOf(quantityPerDay, World.Markets.TryGetValue(fromCommuneId, out var market) ? market.PriceOf(productId) : 0, Balance.Current));

    /// <summary>
    /// Action du joueur : signe un accord, la commune <paramref name="fromCommuneId"/> envoie chaque jour une quantité d'un
    /// produit de son stock communal à <paramref name="toCommuneId"/>. Ne change rien si l'accord est impossible.
    /// </summary>
    public AccordOutcome TrySignAccord(string fromCommuneId, string toCommuneId, string productId, double quantityPerDay, AccordPrice price,
        out string? accordId)
    {
        accordId = null;
        if (!World.Communes.Any(c => c.Id == fromCommuneId) || !World.Communes.Any(c => c.Id == toCommuneId))
            return AccordOutcome.UnknownCommune;
        if (fromCommuneId == toCommuneId)
            return AccordOutcome.SameCommune;
        if (World.Products.FirstOrDefault(p => p.Id == productId) is not { Stockable: true })
            return AccordOutcome.NotStockable;
        if (quantityPerDay <= 0)
            return AccordOutcome.InvalidQuantity;

        var (pole, cost) = AccordCostOf(fromCommuneId, productId, quantityPerDay, price);
        var maxDebt = Balance.Current.LegitimacyMaxDebt;
        if (!World.Legitimacy.CanSpendOnCredit(pole, cost, maxDebt))
            return AccordOutcome.NotEnoughLegitimacy;

        while (World.CommuneAccords.Any(a => a.Id == $"accord-{_nextAccordNumber}"))
            _nextAccordNumber++;
        accordId = $"accord-{_nextAccordNumber++}";
        var subject = $"{World.Structures[fromCommuneId].Name} → {World.Structures[toCommuneId].Name}";
        World.Legitimacy.TrySpendOnCredit(pole, cost, maxDebt, LegitimacySpendingKind.CommuneAccord, subject);
        World.CommuneAccords.Add(new CommuneAccord(accordId, fromCommuneId, toCommuneId, productId, quantityPerDay, price));
        return AccordOutcome.Signed;
    }

    /// <summary>Action du joueur : rompt un accord (gratuit). Faux s'il n'existe pas.</summary>
    public bool BreakAccord(string accordId) => World.CommuneAccords.RemoveAll(a => a.Id == accordId) > 0;
}
