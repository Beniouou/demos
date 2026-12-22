using System.Linq;
using System.Text;
using Demos.Application;

namespace Demos.Game;

/// <summary>
/// Les textes des tendances de la barre du haut (décidé le 16 décembre 2026, Socle, « Lecture de la nation ») : flèche
/// courte, chiffre au survol, détail des entrées et sorties du trésor. Ils disent ce qui se passe, jamais quoi faire.
/// </summary>
public static class TrendText
{
    /// <summary>Le sens d'une tendance : en hausse, en baisse, ou stable (écart trop petit pour compter).</summary>
    public enum Direction { Up, Down, Flat }

    /// <summary>
    /// Un écart compte s'il dépasse 1 % de la valeur, et au moins une demi-unité (proposition d'affichage, sans effet sur
    /// la partie).
    /// </summary>
    public static Direction DirectionOf(double change, double now) =>
        System.Math.Abs(change) < System.Math.Max(0.5, System.Math.Abs(now) * 0.01) ? Direction.Flat
        : change > 0 ? Direction.Up : Direction.Down;

    /// <summary>Le sens d'un écart de taux (chômage, 22 décembre 2026) : il compte à partir d'un demi-point (proposition d'affichage).</summary>
    public static Direction RateDirectionOf(double change) =>
        System.Math.Abs(change) < 0.005 ? Direction.Flat : change > 0 ? Direction.Up : Direction.Down;

    /// <summary>La flèche courte : ▲, ▼, ou un trait pour stable.</summary>
    public static string Arrow(Direction direction) => direction switch
    {
        Direction.Up => "▲",
        Direction.Down => "▼",
        _ => "–",
    };

    /// <summary>« +1 234 en 30 jours », « pas encore de tendance » au premier jour.</summary>
    public static string Over(double? change, int days) =>
        change is { } value && days > 0 ? $"{ReviewText.Change(value)} en {days} jour{(days > 1 ? "s" : "")}" : "pas encore de tendance";

    /// <summary>« Trésor de l'État : 12 345 (+1 234 en 30 jours) », puis ses entrées et sorties par motif.</summary>
    public static string Treasury(double balance, double? change, int days, TreasuryFlowsView flows)
    {
        var text = new StringBuilder($"Trésor de l'État : {balance:N0} ({Over(change, days)})");
        if (flows.Flows.Count == 0)
            return text.ToString();
        var span = flows.Days > 1 ? $"sur les {flows.Days} derniers jours" : "aujourd'hui";
        text.Append($"\n\nEntrées {span} : {flows.In:N0}");
        foreach (var flow in flows.Flows.Where(f => f.In >= 0.5).OrderByDescending(f => f.In))
            text.Append($"\n   {FlowName(flow.Flow)} : +{flow.In:N0}");
        text.Append($"\nSorties {span} : {flows.Out:N0}");
        foreach (var flow in flows.Flows.Where(f => f.Out >= 0.5).OrderByDescending(f => f.Out))
            text.Append($"\n   {FlowName(flow.Flow)} : −{flow.Out:N0}");
        return text.ToString();
    }

    /// <summary>« Caisse de Première commune : 2 000 (−120 en 30 jours) ».</summary>
    public static string CommuneFund(string communeName, double fund, double? change, int days) =>
        $"Caisse de {communeName} : {fund:N0} ({Over(change, days)})";

    /// <summary>« Habitants de la nation : 1 234 (+12 en 30 jours) ».</summary>
    public static string Residents(double residents, double? change, int days) =>
        $"Habitants de la nation : {residents:N0} ({Over(change, days)})";

    /// <summary>« Chômage dans la nation : 12 % (+1,5 point en 30 jours) », et le seuil de la règle.</summary>
    public static string Unemployment(double rate, double? change, int days, double threshold)
    {
        var trend = change is { } value && days > 0
            ? $"{(value >= 0 ? "+" : "−")}{System.Math.Abs(value) * 100:0.#} point{(System.Math.Abs(value) * 100 >= 2 ? "s" : "")} en {days} jour{(days > 1 ? "s" : "")}"
            : "pas encore de tendance";
        return $"Chômage dans la nation : {RateText.Percent(rate)} des habitants ({trend})\n"
            + $"Au-delà de {RateText.Percent(threshold)} de chômeurs dans un groupe, une partie d'entre eux descend d'un rang chaque saison.";
    }

    /// <summary>« Légitimité EG (Égalitaire) : 42 (+3 en 30 jours) ».</summary>
    public static string Legitimacy(string code, string poleName, double stock, double? change, int days) =>
        $"Légitimité {code} ({poleName}) : {stock:N0} ({Over(change, days)})";

    public static string FlowName(TreasuryFlow flow) => flow switch
    {
        TreasuryFlow.Taxes => "Impôt d'État",
        TreasuryFlow.Vat => "TVA",
        TreasuryFlow.StateSales => "Ventes de l'État au marché",
        TreasuryFlow.BuildingSales => "Vente de bâtiments",
        TreasuryFlow.StateBuildings => "Bâtiments de l'État (salaires, matières, loyers…)",
        TreasuryFlow.Unemployment => "Allocation chômage",
        TreasuryFlow.Grants => BudgetText.Name(Demos.Domain.Economy.BudgetItem.Grants),
        TreasuryFlow.Construction => BudgetText.Name(Demos.Domain.Economy.BudgetItem.Construction),
        TreasuryFlow.Roads => BudgetText.Name(Demos.Domain.Economy.BudgetItem.Roads),
        TreasuryFlow.Investment => BudgetText.Name(Demos.Domain.Economy.BudgetItem.Investment),
        TreasuryFlow.Supplements => BudgetText.Name(Demos.Domain.Economy.BudgetItem.Supplements),
        _ => "Autres",
    };
}
