using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Application;

/// <summary>Un accord entre communes, en lecture.</summary>
/// <param name="SentLastDay">Ce qui est parti le dernier jour.</param>
/// <param name="CanTrade">Faux s'il manque un bâtiment logistique dans les deux communes : rien ne part.</param>
public sealed record CommuneAccordView(
    string Id, string FromCommuneId, string FromName, string ToCommuneId, string ToName, string ProductId, string ProductName,
    double QuantityPerDay, AccordPrice Price, double UnitPrice, double SentLastDay, bool CanTrade);

public sealed partial class GameView
{
    /// <summary>Les accords qu'une commune a passés, qu'elle envoie ou qu'elle reçoive (décidé le 8 décembre 2026).</summary>
    public IReadOnlyList<CommuneAccordView> AccordsOf(string communeId) => World.CommuneAccords
        .Where(a => a.FromCommuneId == communeId || a.ToCommuneId == communeId)
        .Select(a => new CommuneAccordView(
            a.Id, a.FromCommuneId, World.Structures.GetValueOrDefault(a.FromCommuneId)?.Name ?? a.FromCommuneId,
            a.ToCommuneId, World.Structures.GetValueOrDefault(a.ToCommuneId)?.Name ?? a.ToCommuneId,
            a.ProductId, World.Products.FirstOrDefault(p => p.Id == a.ProductId)?.Name ?? a.ProductId,
            a.QuantityPerDay, a.Price,
            CommuneAccords.UnitPrice(a.Price, World.Markets.TryGetValue(a.FromCommuneId, out var market) ? market.PriceOf(a.ProductId) : 0),
            World.AccordDeliveries.GetValueOrDefault(a.Id),
            Trade.CanTrade(a.FromCommuneId, a.ToCommuneId, World.HasLogisticsBuilding)))
        .ToList();

    /// <summary>Ce que coûterait la signature d'un accord, dans le pôle de son prix.</summary>
    public (Orientation Pole, double Amount) AccordCostOf(string fromCommuneId, string productId, double quantityPerDay, AccordPrice price) =>
        simulation.AccordCostOf(fromCommuneId, productId, quantityPerDay, price);

    /// <summary>Les produits qui se stockent, et donc peuvent faire l'objet d'un accord : (identifiant, nom), par nom.</summary>
    public IReadOnlyList<(string Id, string Name)> AccordProducts() => World.Products
        .Where(p => p.Stockable)
        .OrderBy(p => p.Name)
        .Select(p => (p.Id, p.Name))
        .ToList();
}
