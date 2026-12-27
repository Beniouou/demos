using Demos.Domain.Politics;
using Demos.Domain.Population;

namespace Demos.Domain.Economy;

/// <summary>
/// L'éducation se raffine : l'éducation de base (école, puis lycée qui en rapporte plus) prépare les ouvriers
/// à devenir professions intermédiaires ; l'éducation avancée (université) prépare les professions
/// intermédiaires à devenir cadres.
/// </summary>
public enum EducationLevel
{
    Basic,
    Advanced,
}

/// <summary>
/// Les établissements d'enseignement sont des capacités, comme le logement (voir <see cref="PlaceAllocation"/>) :
/// ils offrent des places d'élèves dans leur commune, et chaque élève rapporte chaque jour des points à sa classe.
/// L'éducation de base n'accueille que les ouvriers ; l'éducation avancée, que les professions intermédiaires,
/// qui sont déjà passées par l'école. Un établissement public est gratuit ; un établissement privé fait payer des frais.
/// </summary>
public static class Education
{
    public static Rank StudentsOf(EducationLevel level) => level == EducationLevel.Basic ? Rank.Workers : Rank.Intermediate;

    /// <summary>
    /// Les points qu'une classe peut garder (décidé le 27 décembre 2026) : quelques années de promotions, sans quoi fermer une
    /// école n'aurait d'effet qu'après des dizaines d'années.
    /// </summary>
    public static double MaxPointsOf(SocialClass socialClass) =>
        Balance.Current.TransitionEducationStockYears * socialClass.Population
        * ClassTransitions.MaxYearlyPromotionShare * ClassTransitions.EducationPointsPerPromotion;

    /// <param name="openShareOf">Part des places ouvertes d'un établissement : son énergie et son personnel.</param>
    public static void RunDaily(
        IReadOnlyDictionary<string, Structure> structures,
        IReadOnlyList<SocialClass> classes,
        Treasury treasury,
        Func<Structure, Treasury>? companyFundOf = null,
        Func<Structure, double>? openShareOf = null)
    {
        var today = classes.ToDictionary(c => c, _ => 0.0);
        foreach (var level in Enum.GetValues<EducationLevel>())
        {
            var pupils = PlaceAllocation.Allocate(
                structures,
                classes,
                treasury,
                // Une école mal chauffée, sans eau ou sans personnel n'offre qu'une partie de ses places.
                s => s.SchoolLevel == level ? s.SchoolPlaces * (openShareOf?.Invoke(s) ?? 1) : 0,
                s => s.DailyTuition,
                c => c.Rank == StudentsOf(level),
                s => s.PointsPerPupil,
                companyFundOf);

            foreach (var (socialClass, served) in pupils)
            {
                if (level == EducationLevel.Basic)
                    socialClass.EducationPoints = Math.Min(MaxPointsOf(socialClass), socialClass.EducationPoints + served.Value);
                else
                    socialClass.AdvancedEducationPoints = Math.Min(MaxPointsOf(socialClass), socialClass.AdvancedEducationPoints + served.Value);
                today[socialClass] = today.GetValueOrDefault(socialClass) + served.Value;
            }
        }

        // Le relevé de la saison, pour l'école qui enseigne La Promesse.
        foreach (var (socialClass, points) in today)
            socialClass.RecordSchoolDay(points);
    }
}
