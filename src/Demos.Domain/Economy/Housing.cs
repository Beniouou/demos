using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Domain.Economy;

/// <summary>
/// Le logement est une capacité : les bâtiments de logements offrent des places dans leur commune, louées
/// chaque jour (voir <see cref="PlaceAllocation"/>). La part des membres logés couvre le besoin « se loger ». Les rangs
/// supérieurs occupent des logements plus grands : plus de places par personne, donc plus de loyer. Un rang auquel les lois réservent des logements est logé
/// d'abord.
/// </summary>
public static class Housing
{
    /// <summary>Places de logement occupées par personne (réglages d'équilibrage : 1, 2 et 4 selon le rang).</summary>
    public static double PlacesPerPerson(Rank rank) => Balance.Current.HousingPlacesByRank.GetValueOrDefault(rank, 1);

    public static void RunDaily(
        IReadOnlyDictionary<string, Structure> structures,
        IReadOnlyList<SocialClass> classes,
        Treasury treasury,
        Func<Structure, Treasury>? companyFundOf = null,
        Func<Structure, double>? energyShareOf = null,
        Func<SocialClass, bool>? hasPriority = null,
        Func<Structure, Treasury>? publicFundOf = null)
    {
        double PlacesOf(Structure s) => s.HousingPlaces * (energyShareOf?.Invoke(s) ?? 1);

        // Un logement mal chauffé ou sans eau n'offre qu'une partie de ses places.
        var housed = PlaceAllocation.Allocate(
            structures, classes.Where(c => !c.InCommonService).ToList(), treasury, PlacesOf, s => s.RentDue,
            companyFundOf: companyFundOf, placesPerMemberOf: c => PlacesPerPerson(c.Rank), priorityOf: hasPriority,
            publicFundOf: publicFundOf);
        // Le Service commun loge ses membres gratuitement dans le public, et d'abord (décidé le 27 décembre 2026).
        foreach (var commune in classes.Where(c => c.InCommonService).GroupBy(c => c.CommuneId!))
        {
            foreach (var (group, served) in CommonServiceHousing.Allocate(commune.Key, structures, commune.ToList(), classes, treasury, PlacesOf,
                         companyFundOf, hasPriority, publicFundOf))
                housed[group] = served;
        }

        foreach (var (socialClass, served) in housed)
        {
            socialClass.HousingCoverage = socialClass.Population > 0 ? Math.Min(1, served.Members / socialClass.Population) : 1;
            socialClass.HousingPlaceShortage = socialClass.Population > 0 ? Math.Min(1, served.LackingPlaces / socialClass.Population) : 0;
        }

        // La qualité des logements (décidé le 28 novembre 2026) : un logé dans un logement de fortune ne couvre qu'une part
        // de son besoin. Dans chaque commune, les places occupées remplissent d'abord les meilleurs logements.
        var occupied = new Dictionary<string, double>();
        foreach (var (socialClass, served) in housed)
        {
            if (socialClass.CommuneId is { } communeId)
                occupied[communeId] = occupied.GetValueOrDefault(communeId) + served.Members * PlacesPerPerson(socialClass.Rank);
        }

        var qualityOf = new Dictionary<string, double>();
        foreach (var (communeId, places) in occupied)
        {
            var left = places;
            double value = 0;
            foreach (var provider in structures.Values
                         .Where(s => s.HousingPlaces > 0 && Communes.CommuneOf(s, structures) == communeId)
                         .OrderByDescending(s => s.HousingQuality))
            {
                var taken = Math.Min(left, provider.HousingPlaces * (energyShareOf?.Invoke(provider) ?? 1));
                value += taken * Math.Clamp(provider.HousingQuality, 0, 1);
                left -= taken;
            }
            qualityOf[communeId] = places > 0 ? Math.Min(1, value / (places - Math.Max(0, left))) : 1;
        }

        foreach (var (socialClass, _) in housed)
        {
            var quality = socialClass.CommuneId is { } id ? qualityOf.GetValueOrDefault(id, 1) : 1;
            socialClass.HousingSatisfaction = socialClass.HousingCoverage * quality;
        }
    }
}
