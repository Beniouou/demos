namespace Demos.Game;

/// <summary>
/// Les taux montrés par mois (décidé le 22 décembre 2026, Socle, « Données affichées, Économie ») : les pages disent ce
/// qu'un taux rapporte sur un mois (« ≈ 9 % de la richesse par mois », « +2,1 de légitimité par mois ») ; le taux par jour
/// reste dans la bulle. Un mois compte 30 jours, comme les relevés.
/// </summary>
public static class RateText
{
    public const int MonthDays = 30;

    /// <summary>« 9 % », « 0,6 % » : une décimale sous 10 %.</summary>
    public static string Percent(double share)
    {
        var percent = share * 100;
        return System.Math.Abs(percent) >= 10 ? $"{percent:0} %" : $"{percent:0.#} %";
    }

    /// <summary>« ≈ 9 % de la richesse par mois », sans bulle.</summary>
    public static string WealthPerMonthPlain(double dailyRate) => $"≈ {Percent(dailyRate * MonthDays)} de la richesse par mois";

    /// <summary>« ≈ 9 % de la richesse par mois », avec le taux par jour dans la bulle.</summary>
    public static string WealthPerMonth(double dailyRate) =>
        SheetText.Hint(SheetText.Escape(WealthPerMonthPlain(dailyRate)), $"{dailyRate:P2} de la richesse par jour, chaque jour (un mois = {MonthDays} jours).");

    /// <summary>Une légitimité gagnée par mois, signée (« +2,1 »), avec le gain par jour dans la bulle.</summary>
    public static string LegitimacyPerMonth(double perDay) =>
        System.Math.Abs(perDay) < 0.005 / MonthDays
            ? "–"
            : SheetText.Hint(LegitimacyText.Signed(perDay * MonthDays, "N1"), $"{LegitimacyText.Signed(perDay)} par jour, en moyenne sur les jours relevés.");

    /// <summary>Un montant par jour vu sur un mois : « ≈ 1 200 par mois », avec le montant par jour dans la bulle.</summary>
    public static string AmountPerMonth(double perDay) =>
        SheetText.Hint($"≈ {perDay * MonthDays:N0} par mois", $"{perDay:N0} par jour.");
}
