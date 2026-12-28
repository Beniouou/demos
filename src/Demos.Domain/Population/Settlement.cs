using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Domain.Population;

/// <summary>Les habitants promis par une commune associée à une fondation.</summary>
public sealed record SettlerPledge(string CommuneId, int Count);

/// <summary>Ce qui est arrivé d'une commune associée : les habitants promis et ceux qui sont venus.</summary>
public sealed record SettlerArrival(string CommuneId, long Promised, long Arrived);

/// <summary>
/// Le peuplement d'une commune neuve par ses communes associées (décidé le 28 décembre 2026) : des sans-emploi volontaires,
/// du pôle de la charte (le pôle opposé n'est pas envoyé), dans la limite des emplois du camp de base pour leur rang et de ses
/// logements. Le reste du peuplement suit la migration de saison (<see cref="Migration"/>).
/// </summary>
public static class Settlement
{
    /// <summary>Les places d'un camp de base pour un rang : ses emplois de ce rang.</summary>
    private static Dictionary<Rank, long> PlacesOf(Structure camp) =>
        Enum.GetValues<Rank>().ToDictionary(rank => rank, rank => (long)Math.Floor(Staffing.JobsOf(camp, rank) + 1e-6));

    /// <summary>Le plus grand nombre d'habitants qu'on peut envoyer à ce camp : ses logements, ou ses emplois s'il y en a moins.</summary>
    public static int MaxSettlersOf(Structure camp) => (int)Math.Min(camp.HousingPlaces, PlacesOf(camp).Values.Sum());

    /// <summary>Les sans-emploi de cette commune et de ce rang, du pôle de la charte, groupe par groupe.</summary>
    private static List<(SocialClass Class, long Count)> VolunteersOf(IReadOnlyDictionary<string, Structure> structures,
        IEnumerable<SocialClass> classes, string communeId, Rank rank, Orientation charter)
    {
        var workplaces = structures.Values.Where(s => s.Jobs > 0 && Communes.CommuneOf(s, structures) == communeId).Select(s => s.Id).ToList();
        return classes
            .Where(c => c.Rank == rank && c.Population > 0 && c.Ideology[charter.Axis] == charter.Pole)
            .Select(c => (Class: c, Count: (long)Math.Floor(Math.Max(0, c.MembersLivingIn(communeId) - workplaces.Sum(c.MembersWorkingIn)) + 1e-6)))
            .Where(v => v.Count > 0)
            .OrderByDescending(v => v.Count)
            .ToList();
    }

    /// <summary>Combien de sans-emploi cette commune pourrait envoyer aujourd'hui à ce camp, avec cette charte.</summary>
    public static int VolunteersFor(Structure camp, IReadOnlyDictionary<string, Structure> structures,
        IReadOnlyList<SocialClass> classes, string communeId, Orientation charter) =>
        (int)Math.Min(MaxSettlersOf(camp), PlacesOf(camp).Sum(p =>
            Math.Min(p.Value, VolunteersOf(structures, classes, communeId, p.Key, charter).Sum(v => v.Count))));

    /// <summary>
    /// Fait venir les habitants promis, chaque commune à son tour : d'abord selon les emplois du camp de chaque rang, puis, s'il
    /// manque des volontaires d'un rang, avec ceux des autres. Renvoie ce qui est arrivé et les groupes locaux nés ici.
    /// </summary>
    public static (IReadOnlyList<SettlerArrival> Arrivals, List<SocialClass> Created) Settle(Structure camp, string communeId,
        Orientation charter, IReadOnlyList<SettlerPledge> pledges, IReadOnlyDictionary<string, Structure> structures, IReadOnlyList<SocialClass> classes)
    {
        var finder = new ClassFinder(classes);
        var places = PlacesOf(camp);
        var jobs = Math.Max(1, places.Values.Sum());
        var shares = places.ToDictionary(p => p.Key, p => (double)p.Value / jobs);
        var room = (long)MaxSettlersOf(camp);
        var arrivals = new List<SettlerArrival>();

        foreach (var pledge in pledges)
        {
            var left = Math.Min(pledge.Count, room);
            var arrived = 0L;

            void Send(Rank rank, long wanted)
            {
                foreach (var (group, count) in VolunteersOf(structures, classes, pledge.CommuneId, rank, charter))
                {
                    var moved = Math.Min(Math.Min(wanted, left), Math.Min(count, places[rank]));
                    if (moved <= 0)
                        continue;
                    group.TransferMembersTo(finder.Get(rank, group.Ideology, communeId), moved, pledge.CommuneId, communeId);
                    wanted -= moved;
                    left -= moved;
                    places[rank] -= moved;
                    room -= moved;
                    arrived += moved;
                }
            }

            foreach (var (rank, share) in shares)
                Send(rank, (long)Math.Round(pledge.Count * share));
            foreach (var rank in shares.Keys)
                Send(rank, left);
            arrivals.Add(new SettlerArrival(pledge.CommuneId, pledge.Count, arrived));
        }
        return (arrivals, finder.Created);
    }
}
