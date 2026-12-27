using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Domain.Economy;

/// <summary>
/// Règle commune aux services qui sont des capacités (logement, école) : des bâtiments offrent des places
/// dans leur commune, à certaines classes. Quand il en manque, chaque classe admise est servie au prorata de ses
/// habitants ; un membre peut occuper plusieurs places (les logements plus grands des rangs supérieurs). Chaque
/// place occupée coûte des frais quotidiens versés au propriétaire (le trésor pour un bâtiment public, la caisse de
/// l'entreprise sinon, ou la classe propriétaire quand il n'y a pas de caisse) ; une classe qui ne peut pas payer
/// n'est servie qu'à hauteur de ce qu'elle paie. Les classes prioritaires (un rang auquel les lois réservent des
/// logements) sont servies d'abord ; les autres se partagent les places qui restent.
/// </summary>
public static class PlaceAllocation
{
    /// <summary>
    /// Membres d'une classe qui ont une place, ce que ces places leur rapportent (par exemple des points),
    /// et membres restés sans place parce qu'il n'y en avait pas assez (et non faute d'argent).
    /// </summary>
    public readonly record struct Served(double Members, double Value, double LackingPlaces = 0);

    public static Dictionary<SocialClass, Served> Allocate(
        IReadOnlyDictionary<string, Structure> structures,
        IReadOnlyList<SocialClass> classes,
        Treasury treasury,
        Func<Structure, double> placesOf,
        Func<Structure, double> dailyFeeOf,
        Func<SocialClass, bool>? admits = null,
        Func<Structure, double>? valuePerPlaceOf = null,
        Func<Structure, Treasury>? companyFundOf = null,
        Func<SocialClass, double>? placesPerMemberOf = null,
        Func<SocialClass, bool>? priorityOf = null,
        Func<Structure, Treasury>? publicFundOf = null)
    {
        admits ??= _ => true;
        placesPerMemberOf ??= _ => 1;
        valuePerPlaceOf ??= _ => 1;
        var served = classes.ToDictionary(c => c, _ => new Served(0, 0));
        var admitted = classes.Where(admits).ToList();

        foreach (var commune in Communes.All(structures))
        {
            var providers = structures.Values
                .Where(s => placesOf(s) > 0 && Communes.CommuneOf(s, structures) == commune.Id)
                .ToList();
            double places = providers.Sum(placesOf);
            var free = places;
            var totalFees = providers.Sum(s => placesOf(s) * dailyFeeOf(s));
            var averageFee = places > 0 ? totalFees / places : 0;
            var averageValue = places > 0 ? providers.Sum(s => placesOf(s) * valuePerPlaceOf(s)) / places : 0;

            // Les classes prioritaires d'abord, puis les autres sur les places qui restent.
            foreach (var group in admitted.GroupBy(c => priorityOf?.Invoke(c) == true).OrderByDescending(g => g.Key))
            {
                // Places demandées : un membre peut occuper plus d'une place (un logement plus grand).
                var residents = group.Sum(c => c.MembersLivingIn(commune.Id) * placesPerMemberOf(c));
                if (residents <= 0)
                    continue;

                var fillRate = free > 0 ? Math.Min(1, free / residents) : 0;
                foreach (var socialClass in group)
                {
                    var living = socialClass.MembersLivingIn(commune.Id);
                    var wanted = living * fillRate;
                    var fee = wanted * placesPerMemberOf(socialClass) * averageFee;
                    var paidShare = fee > 0 ? Math.Min(1, Math.Max(0, socialClass.Wealth) / fee) : 1;
                    var members = wanted * paidShare;
                    var previous = served[socialClass];
                    served[socialClass] = new Served(
                        previous.Members + members,
                        previous.Value + members * averageValue,
                        previous.LackingPlaces + living - wanted);
                    free -= members * placesPerMemberOf(socialClass);

                    if (fee <= 0)
                        continue;

                    var paid = fee * paidShare;
                    socialClass.Wealth -= paid;
                    foreach (var provider in providers)
                        PayOwner(provider, paid * placesOf(provider) * dailyFeeOf(provider) / totalFees, classes, treasury, companyFundOf, publicFundOf);
                }
            }
        }

        return served;
    }

    internal static void PayOwner(
        Structure provider, double amount, IReadOnlyList<SocialClass> classes, Treasury treasury, Func<Structure, Treasury>? companyFundOf,
        Func<Structure, Treasury>? publicFundOf = null)
    {
        if (amount <= 0)
            return;

        // Un bâtiment public paie sa caisse publique : celle de sa commune pour un logement (décidé le 29 novembre 2026), sinon le trésor.
        if (provider.Ownership == Ownership.Public)
            (publicFundOf?.Invoke(provider) ?? treasury).Deposit(amount);
        else if (companyFundOf is not null)
            companyFundOf(provider).Deposit(amount);
        else if (classes.FirstOrDefault(c => c.Id == provider.OwnerClassId) is { } owner)
            owner.ReceiveIncome(amount);
    }
}
