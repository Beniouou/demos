using Demos.Application;
using Demos.Domain.Politics;

namespace Demos.Game;

/// <summary>Les textes des onglets Légitimité (Population et Communes) et leurs bulles d'aide.</summary>
public static class LegitimacyText
{
    /// <summary>« ● EG égalitariste », le rond à la couleur du pôle.</summary>
    public static string Pole(Orientation pole) =>
        $"[color=#{UiTheme.PoleColor(pole).ToHtml(false)}]●[/color] {pole.Code} {WorldText.PoleName(pole)}";

    /// <summary>« ● EG », pour les colonnes étroites.</summary>
    public static string PoleCode(Orientation pole) =>
        $"[color=#{UiTheme.PoleColor(pole).ToHtml(false)}]●[/color] {pole.Code}";

    /// <summary>
    /// Un gain ou un solde signé : « +1,25 », « −0,40 », « – » pour rien. Un montant non nul que le format arrondirait à
    /// zéro s'écrit « &lt; 0,1 » (ou « &lt; 0,01 » en N2) : plus de « −0,0 » ni de « +0,0 » (corrigé le 22 décembre 2026).
    /// </summary>
    public static string Signed(double value, string format = "N2")
    {
        if (System.Math.Abs(value) < 0.005)
            return "–";
        var smallest = System.Math.Pow(10, -Decimals(format));
        if (System.Math.Abs(value) < smallest / 2)
            return $"< {smallest.ToString(format)}";
        return value > 0 ? $"+{value.ToString(format)}" : $"−{(-value).ToString(format)}";
    }

    /// <summary>
    /// La légitimité d'un pôle, au même format partout (barre du haut, pages) : une décimale, « 8,6 » ; « 0 » plutôt
    /// que « −0,0 ».
    /// </summary>
    public static string Amount(double value) =>
        LegitimacyFit.Text(value, 0);

    private static int Decimals(string format) =>
        format.Length > 1 && int.TryParse(format[1..], out var decimals) ? decimals : 2;

    /// <summary>Le motif d'une dépense, avec ce qu'elle visait.</summary>
    public static string Spending(LegitimacySpendingView spending)
    {
        var subject = SheetText.Escape(spending.Subject);
        return spending.Kind switch
        {
            LegitimacySpendingKind.LawVote => $"Vote de la loi « {subject} »",
            LegitimacySpendingKind.VoteCancelled => $"Vote annulé de la loi « {subject} » (rendu)",
            LegitimacySpendingKind.Founding => $"Fondation de {subject}",
            LegitimacySpendingKind.Prefecture => $"Création de la préfecture {subject}",
            LegitimacySpendingKind.Attach => $"Rattachement de {subject}",
            LegitimacySpendingKind.Sale => $"Vente de {subject}",
            LegitimacySpendingKind.Erosion => "Usure : la légitimité s'use avec le temps",
            LegitimacySpendingKind.BudgetVote => "Vote du budget de l'État",
            LegitimacySpendingKind.BudgetVoteCancelled => "Vote du budget annulé (rendu)",
            LegitimacySpendingKind.OwnerChange => $"Passage à l'État de {subject}",
            LegitimacySpendingKind.CommuneAccord => $"Accord entre communes : {subject}",
            LegitimacySpendingKind.Organization => OrganizationText.Creation(subject),
            LegitimacySpendingKind.LandRegeneration => $"Régénération de la terre de {subject}",
            _ => $"Nationalisation de {subject}",
        };
    }

    public const string Stock =
        "La légitimité de ce pôle aujourd'hui : ce que le joueur peut dépenser pour agir. Elle peut passer sous zéro en votant une loi à crédit.";

    public const string PerDay =
        "Le gain moyen par jour sur les jours relevés (30 au plus) : ce que produisent les groupes qui acceptent les lois orientées vers ce pôle.";

    public const string PerMonth =
        "Le gain d'un mois (30 jours) au rythme moyen des jours relevés (30 au plus) : ce que produisent les groupes qui acceptent les lois orientées vers ce pôle. Le gain par jour est dans la bulle du chiffre.";

    public const string Earned = "Ce que les groupes ont produit sur les jours relevés (30 au plus).";

    public const string Spent =
        "Ce que le joueur a dépensé sur les mêmes jours : lois votées, fondations, préfectures, organismes, rattachements, ventes, nationalisations. La légitimité rendue (vote annulé) est déduite.";

    public const string Balance = "Gagné moins dépensé sur les jours relevés.";

    public const string ByLaw =
        "Le gain d'un mois (30 jours) de chaque loi en vigueur, pôle par pôle, au rythme moyen des jours relevés (le gain par jour au survol). Une loi ne rapporte que dans les groupes du même pôle qu'elle ; les autres la rejettent et ne produisent rien.";

    public const string Efficiency =
        "La part des effets de la loi qui arrive jusqu'à cette commune (extension et bureaucratie) : une loi mal appliquée rapporte moins.";

    public const string Produced =
        "Le gain d'un mois (30 jours) de ce groupe, au rythme moyen des jours relevés (le gain par jour au survol). Un groupe qui rejette les lois (adhésion faible) ne produit presque rien.";

    public const string History =
        "Le stock de chaque pôle : un point par jour sur les 30 derniers jours, puis un point par mois. Le relevé repart de zéro à chaque lancement.";

    public const string Adhesion =
        "La part, pondérée par les membres concernés, des orientations de lois que le groupe accepte.";
}
