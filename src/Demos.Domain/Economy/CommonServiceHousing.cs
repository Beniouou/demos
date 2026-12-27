using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Domain.Economy;

/// <summary>
/// Le logement dans une commune du Service commun (décidé le 27 décembre 2026) : les logements publics sont gratuits pour les
/// membres, et une place libre va d'abord à un membre. Personne n'est expulsé : les logés de la veille gardent leur place.
/// Les membres occupent d'abord les places publiques ; ceux qui sont dans le privé paient leur loyer. Les autres habitants
/// paient le loyer moyen des places qui restent.
/// </summary>
public static class CommonServiceHousing
{
    public static Dictionary<SocialClass, PlaceAllocation.Served> Allocate(
        string communeId,
        IReadOnlyDictionary<string, Structure> structures,
        IReadOnlyList<SocialClass> groups,
        IReadOnlyList<SocialClass> classes,
        Treasury treasury,
        Func<Structure, double> placesOf,
        Func<Structure, Treasury>? companyFundOf = null,
        Func<SocialClass, bool>? hasPriority = null,
        Func<Structure, Treasury>? publicFundOf = null)
    {
        var providers = structures.Values.Where(s => placesOf(s) > 0 && Communes.CommuneOf(s, structures) == communeId).ToList();
        var publicPlaces = providers.Where(s => s.Ownership == Ownership.Public).Sum(placesOf);
        var places = providers.Sum(placesOf);

        // Deux locataires par groupe, ses membres et les autres, avec ceux qui étaient logés la veille.
        var tenants = new List<Tenant>();
        foreach (var group in groups.Where(g => g.Population > 0))
        {
            var members = Math.Min(group.Population, group.CommonServiceMembers);
            var others = group.Population - members;
            var housedOthers = Math.Min(others, group.HousedOutsideCommonService ?? group.HousingCoverage * others);
            var housedMembers = Math.Clamp(group.HousingCoverage * group.Population - housedOthers, 0, members);
            var size = Housing.PlacesPerPerson(group.Rank);
            tenants.Add(new Tenant(group, true, members, size) { Housed = housedMembers });
            tenants.Add(new Tenant(group, false, others, size) { Housed = housedOthers });
        }

        var kept = tenants.Sum(t => t.Housed * t.Size);
        if (kept > places)
        {
            foreach (var tenant in tenants)
                tenant.Housed *= places / kept;
        }

        var free = Math.Max(0, places - kept);
        foreach (var wave in tenants.GroupBy(t => (t.IsMember, Reserved: hasPriority?.Invoke(t.Group) == true))
                     .OrderByDescending(w => w.Key.IsMember).ThenByDescending(w => w.Key.Reserved))
        {
            var asked = wave.Sum(t => (t.People - t.Housed) * t.Size);
            if (asked <= 0)
                continue;
            var rate = Math.Min(1, free / asked);
            foreach (var tenant in wave)
                tenant.Housed += (tenant.People - tenant.Housed) * rate;
            free = Math.Max(0, free - asked * rate);
        }

        // Le loyer : rien pour les membres dans le public, celui du privé au-delà, la moyenne du reste pour les autres.
        var memberPlaces = tenants.Where(t => t.IsMember).Sum(t => t.Housed * t.Size);
        var membersInPublic = Math.Min(memberPlaces, publicPlaces);
        var privateShare = memberPlaces > 0 ? 1 - membersInPublic / memberPlaces : 0;
        var publicLeft = publicPlaces - membersInPublic;
        var privateLeft = Math.Max(0, places - publicPlaces - (memberPlaces - membersInPublic));
        var left = publicLeft + privateLeft;
        double publicRent = RentOf(true), privateRent = RentOf(false);

        var result = groups.ToDictionary(g => g, _ => new PlaceAllocation.Served(0, 0));
        foreach (var pair in tenants.GroupBy(t => t.Group))
        {
            var group = pair.Key;
            var member = pair.Single(t => t.IsMember);
            var other = pair.Single(t => !t.IsMember);
            var toPrivate = member.Housed * member.Size * privateShare * privateRent
                + (left > 0 ? other.Housed * other.Size * privateLeft / left * privateRent : 0);
            var toPublic = left > 0 ? other.Housed * other.Size * publicLeft / left * publicRent : 0;
            var rent = toPrivate + toPublic;
            var lacking = pair.Sum(t => t.People - t.Housed);
            var paidShare = rent > 0 ? Math.Min(1, Math.Max(0, group.Wealth) / rent) : 1;
            if (paidShare < 1)
            {
                other.Housed *= paidShare;
                member.Housed *= 1 - privateShare * (1 - paidShare);
            }

            group.Wealth -= rent * paidShare;
            Pay(true, toPublic * paidShare);
            Pay(false, toPrivate * paidShare);
            group.HousedOutsideCommonService = other.Housed;
            result[group] = new PlaceAllocation.Served(member.Housed + other.Housed, 0, lacking);
        }

        return result;

        double TotalRent(bool isPublic) => providers.Where(s => s.Ownership == Ownership.Public == isPublic).Sum(s => placesOf(s) * s.RentDue);

        double RentOf(bool isPublic)
        {
            var count = isPublic ? publicPlaces : places - publicPlaces;
            return count > 0 ? TotalRent(isPublic) / count : 0;
        }

        void Pay(bool isPublic, double amount)
        {
            var total = TotalRent(isPublic);
            if (amount <= 0 || total <= 0)
                return;
            foreach (var provider in providers.Where(s => s.Ownership == Ownership.Public == isPublic))
                PlaceAllocation.PayOwner(provider, amount * placesOf(provider) * provider.RentDue / total, classes, treasury, companyFundOf, publicFundOf);
        }
    }

    private sealed class Tenant(SocialClass group, bool isMember, double people, double size)
    {
        public SocialClass Group { get; } = group;
        public bool IsMember { get; } = isMember;
        public double People { get; } = people;
        public double Size { get; } = size;
        public double Housed { get; set; }
    }
}
