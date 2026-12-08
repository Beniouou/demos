using System.Collections.Generic;
using Demos.Application;
using Demos.Domain.Economy;

namespace Demos.Game;

/// <summary>Les accords entre communes (décidé le 8 décembre 2026) : signer, rompre.</summary>
public sealed partial class PlayerDesk
{
    public string SignAccord(string fromCommuneId, string toCommuneId, string productId, double quantityPerDay, AccordPrice price)
    {
        var (pole, cost) = Simulation.AccordCostOf(fromCommuneId, productId, quantityPerDay, price);
        return Simulation.TrySignAccord(fromCommuneId, toCommuneId, productId, quantityPerDay, price, out _) switch
        {
            AccordOutcome.Signed =>
                $"Accord signé pour {cost:0.#} {pole.Code} : {World.Structures[fromCommuneId].Name} envoie {quantityPerDay:N0} {ProductName(productId)} "
                + $"par jour à {World.Structures[toCommuneId].Name}, {AccordText.PriceName(price)}.",
            AccordOutcome.SameCommune => "Choisissez une autre commune que celle qui envoie.",
            AccordOutcome.NotStockable => "Ce produit ne se stocke pas : il ne voyage pas entre communes.",
            AccordOutcome.InvalidQuantity => "Choisissez la quantité à envoyer chaque jour.",
            AccordOutcome.NotEnoughLegitimacy => $"Pas assez de légitimité {pole.Code}, même à crédit (il en faut {cost:0.#}).",
            _ => "Commune inconnue.",
        };
    }

    public string BreakAccord(string accordId) =>
        Simulation.BreakAccord(accordId) ? "Accord rompu." : "Cet accord n'existe plus.";
}

/// <summary>Les textes des accords entre communes.</summary>
public static class AccordText
{
    public static IReadOnlyList<AccordPrice> Prices { get; } = [AccordPrice.Market, AccordPrice.Cost, AccordPrice.Gift];

    public static string PriceName(AccordPrice price) => price switch
    {
        AccordPrice.Market => "au prix du marché",
        AccordPrice.Cost => "au prix coûtant",
        _ => "en don",
    };

    public const string Hint =
        "Une commune s'engage à envoyer chaque jour une quantité d'un produit de son stock communal à une autre commune, "
        + "qui le reçoit dans son propre stock. Prix du marché (pôle LI), prix coûtant, sans la marge (pôle CO), ou don (pôle EG). "
        + "La signature coûte de la légitimité dans ce pôle : 20, plus 1 par tranche de 1 000 de livraisons sur un an au prix du marché ; "
        + "rompre est gratuit. Les accords partent avant les échanges automatiques et suivent le transport : bâtiment logistique, "
        + "capacité d'envoi, trajet, perte en route. Il ne part que ce qui est au stock et ce que la commune qui reçoit peut payer.";
}
