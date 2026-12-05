using Demos.Domain.Population;

namespace Demos.Domain.Economy;

/// <summary>
/// L'allocation chômage (décidé le 29 novembre 2026, brique de loi « Allocation chômage ») : chaque jour, chaque chômeur
/// d'un groupe reçoit le montant que fixe la loi, payé par l'entité qui l'a votée. Si sa caisse ne suffit pas, les groupes
/// qu'elle paie reçoivent au prorata.
/// </summary>
public static class UnemploymentBenefit
{
    /// <summary>Verse les allocations du jour ; renvoie ce que chaque entité a payé.</summary>
    public static Dictionary<string, double> PayDaily(
        IReadOnlyList<SocialClass> classes,
        Func<SocialClass, (double Amount, string? PayerId)> benefitOf,
        Func<string, Treasury> fundOf)
    {
        var due = new Dictionary<string, List<(SocialClass Group, double Amount)>>();
        foreach (var socialClass in classes.Where(c => c.Population > 0))
        {
            var (amount, payerId) = benefitOf(socialClass);
            var total = amount * socialClass.UnemployedMembers;
            if (payerId is null || total <= 0)
                continue;
            if (!due.TryGetValue(payerId, out var list))
                due[payerId] = list = [];
            list.Add((socialClass, total));
        }

        var paid = new Dictionary<string, double>();
        foreach (var (payerId, list) in due)
        {
            var fund = fundOf(payerId);
            var wanted = list.Sum(d => d.Amount);
            var share = Math.Min(1, Math.Max(0, fund.Balance) / wanted);
            if (share <= 0 || !fund.TrySpend(wanted * share))
                continue;
            foreach (var (group, amount) in list)
                group.ReceiveIncome(amount * share);
            paid[payerId] = wanted * share;
        }

        return paid;
    }
}
