using System.Text;
using Demos.Application;
using Demos.Application.Ports;
using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Population;

/// <summary>
/// Commande « service-commun » : joue la partie de départ, sans joueur : sans la loi ; avec la loi, le pain étant acheté
/// aux SCOP ; avec la loi, la ferme, le moulin et la boulangerie étant rachetés. La loi est votée par l'État (la caisse de
/// la commune paie, le trésor complète), puis par la commune (sa caisse paie seule).
/// </summary>
public static class CommonServiceReport
{
    /// <summary>Qui vote la loi, et donc qui paie les achats des membres.</summary>
    private enum LawLevel { None, State, Commune }

    private static readonly string[] BreadChain = ["ferme", "moulin", "boulangerie"];

    public static void Write(IContentSource content, int years)
    {
        // Les parties sont créées l'une après l'autre (les réglages sont communs), puis jouées en même temps.
        var runs = new[]
        {
            Prepare(content, "Sans la loi", LawLevel.None, breadPublic: false),
            Prepare(content, "Loi de l'État, pain acheté", LawLevel.State, breadPublic: false),
            Prepare(content, "Loi de l'État, pain public", LawLevel.State, breadPublic: true),
            Prepare(content, "Loi de la commune, pain acheté", LawLevel.Commune, breadPublic: false),
            Prepare(content, "Loi de la commune, pain public", LawLevel.Commune, breadPublic: true),
        };
        var texts = runs.AsParallel().AsOrdered().Select(r => Play(r.Simulation, r.Title, r.Note, years)).ToList();
        foreach (var text in texts)
            Console.WriteLine(text);
    }

    private static (Simulation Simulation, string Title, string Note) Prepare(IContentSource content, string title, LawLevel level, bool breadPublic)
    {
        var simulation = PrototypeScenario.Create(content);
        var world = simulation.World;
        var note = new StringBuilder();
        if (level != LawLevel.None)
        {
            var template = world.LawCatalogue.TemplateOf("service-commun-commune")!;
            var entity = level == LawLevel.State ? world.Structures.Values.Single(s => s.IsNational).Id : PrototypeScenario.FirstCommuneId;
            if (!simulation.EnactAtStart(template.ToLaw("loi-service-commun", entity)))
                note.Append("LOI REFUSÉE. ");
        }

        if (breadPublic)
        {
            // La légitimité du rachat est donnée : on mesure l'économie, pas le vote. L'argent, lui, est vraiment dépensé.
            world.Legitimacy.Add(Simulation.NationalizationPole, 1000);
            foreach (var id in BreadChain)
            {
                var price = simulation.NationalizationPriceOf(world.Structures[id], NationalizationMode.Buyout);
                note.Append($"{id} : {simulation.TryNationalize(id, NationalizationMode.Buyout)} ({price:N0} ¤). ");
            }
        }

        return (simulation, title, note.ToString());
    }

    private static string Play(Simulation simulation, string title, string note, int years)
    {
        var world = simulation.World;
        var text = new StringBuilder($"\n=== {title} === {note}\n");
        text.AppendLine("Mois | Trésor | Caisse commune | Entreprises | Richesse hab. | Habitants | Membres | Chômage | Nourri | Besoins ouv/int/cad | Logés membres+autres | "
            + "Postes publics | SCOP+privé | Part travail | Donné/j | Acheté/j | Manque/j | Pollution");
        double given = 0, bought = 0, lacking = 0;
        var days = 0;
        for (var day = 1; day <= years * 365; day++)
        {
            simulation.AdvanceDay();
            days++;
            given += world.CommonServiceDays.Values.Sum(d => d.Given);
            bought += world.CommonServiceDays.Values.Sum(d => d.Bought);
            lacking += world.CommonServiceDays.Values.Sum(d => d.Lacking);
            if (day != 30 && day % 182 != 0)
                continue;

            var people = world.Classes.Sum(c => (double)c.Population);
            double Average(Func<SocialClass, double> of, Rank? rank = null)
            {
                var groups = world.Classes.Where(c => rank is null || c.Rank == rank).ToList();
                return groups.Sum(c => c.Population * of(c)) / Math.Max(1, groups.Sum(c => (double)c.Population));
            }

            var places = world.Structures.Values.Where(b => b.Jobs > 0).ToList();
            double Jobs(bool isPublic) => places.Where(b => b.Ownership == Ownership.Public == isPublic).Sum(b => Enum.GetValues<Rank>().Sum(r => Staffing.JobsOf(b, r)));
            var members = world.Classes.Sum(c => c.CommonServiceMembers);
            text.AppendLine($"{day / 30,4} | {world.Treasury.Balance,8:N0} | {world.Communes.Sum(c => world.CommuneFundOf(c.Id).Balance),8:N0} | "
                + $"{places.Where(Companies.HasCompanyFund).Sum(b => world.CompanyFundOf(b).Balance),8:N0} | {world.Classes.Sum(c => c.Wealth),8:N0} | {people,6:N0} | {members,6:N0} | "
                + $"{world.Classes.Sum(c => c.UnemployedMembers) / people,4:P0} | {Average(c => c.NeedDetails.TryGetValue("Food", out var f) ? f.Coverage : 0),4:P0} | "
                + $"{Average(c => c.NeedsSatisfaction, Rank.Workers):P0}/{Average(c => c.NeedsSatisfaction, Rank.Intermediate):P0}/{Average(c => c.NeedsSatisfaction, Rank.Executives):P0} | "
                + $"{Average(c => c.HousingCoverage):P0} | {Jobs(true),5:N0} | {Jobs(false),5:N0} | {(members > 0 ? Jobs(true) / members : 0):P0} | "
                + $"{given / days,6:N0} | {bought / days,6:N0} | {lacking / days,6:N0} | {world.PollutionByCommune.Values.DefaultIfEmpty(0).Max():0.00}");
            (given, bought, lacking, days) = (0, 0, 0, 0);
        }

        text.AppendLine("Postes : " + string.Join(" · ", world.Structures.Values.Where(b => b.Kind == StructureKind.Building && b.JobCapacity > 0)
            .Select(b => $"{b.Id} {b.Jobs}/{b.JobCapacity}")));
        text.AppendLine("Rangs et idéologies : " + string.Join(" · ", world.Classes.Where(c => c.Population > 20).OrderByDescending(c => c.Population)
            .Select(c => $"{c.Name} {c.Population:N0}")));
        text.AppendLine("Trésor, 30 derniers jours (par jour) : " + string.Join(" · ", world.Treasury.Ledger.Totals()
            .Select(f => $"{f.Key} +{f.Value.In / 30:N0} −{f.Value.Out / 30:N0}")));
        return text.ToString();
    }
}
