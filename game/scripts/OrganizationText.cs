using System.Linq;
using Demos.Application;
using Demos.Domain.Politics;

namespace Demos.Game;

/// <summary>
/// Les textes de Politique → Organisme (27 décembre 2026), de la fiche d'un bâtiment confié et du journal. Sans Godot (testé
/// dans Demos.Tests) ; les règles sont dans le moteur, ces textes disent seulement ce qu'il donne.
/// </summary>
public static class OrganizationText
{
    /// <summary>L'alerte « Budget trop bas » vient sous cette part du budget proposé (proposition).</summary>
    public const double LowBudgetShare = 0.9;

    public const string None = "Aucun organisme pour l'instant.";

    public const string Intro =
        "Un organisme gère un domaine à votre place : vous fixez son objectif et son budget, il décide du reste chaque mois.";

    public const string FundHint =
        "Son budget y entre chaque mois, avec les ventes de ses bâtiments ; elle paie ses cadres, ses salaires, son combustible et ses chantiers. "
        + "Au-dessus du plafond, le budget n'est plus versé ; le surplus est rendu le 1er janvier.";

    public const string SalesHint = "Ce que ses bâtiments ont vendu pendant le dernier mois fini, versé à sa caisse.";

    public const string StaffingHint =
        "Des cadres dirigent l'organisme. Sans cadre, il ne décide rien ; s'il en manque trop, il décide moins souvent et ne prévoit pas.";

    public const string BudgetHint =
        "Versé chaque mois à sa caisse par l'entité qui le crée. Le budget proposé paie les postes dont l'objectif a besoin, ventes déduites. "
        + "Il compte aussi le combustible de ses bâtiments : ils l'achètent au prix du marché, même celui de leur commune, et l'argent va à qui l'a produit. "
        + "L'eau de la commune reste sans paiement.";

    /// <summary>Le droit de construire, selon le domaine.</summary>
    public static string BuildHint(OrganizationDomain domain) => domain == OrganizationDomain.Education
        ? "Il construit seul une école dans une commune qui n'en a pas, payée par sa caisse."
        : "Quand l'eau manque, il lance seul un puits ou une pompe, payé par sa caisse.";

    public const string FuelsHint = "Il choisit le combustible de tous les bâtiments publics de son territoire, pas seulement des siens.";

    /// <summary>La règle du réglage « Chauffage », la même quel que soit le choix.</summary>
    public const string HeatingHint =
        "Chaque mois, il choisit le combustible de ses propres bâtiments. Il quitte un combustible qui manque et ne change que si le stock suffit. "
        + "Les lois passent avant son choix.";

    public const string SettingsNote = "Changer ces réglages est gratuit. Le budget compte au mois suivant.";

    public const string NoDecision = "Aucune décision pour l'instant : il commence le mois qui suit sa création.";

    /// <summary>Le nom d'un domaine.</summary>
    public static string Domain(OrganizationDomain domain) => domain switch
    {
        OrganizationDomain.Energy => "Énergie (eau et chauffage)",
        OrganizationDomain.Education => "Éducation (écoles et universités)",
        _ => "Domaine",
    };

    public static string Objective(OrganizationObjective objective) => objective switch
    {
        OrganizationObjective.Security => "Ne jamais manquer",
        OrganizationObjective.Cost => "Dépenser le moins",
        OrganizationObjective.Pollution => "Polluer le moins",
        OrganizationObjective.Graduates => "Former le plus possible",
        OrganizationObjective.FreeJobs => "Suivre les emplois",
        OrganizationObjective.Promise => "Enseigner La Promesse",
        _ => objective.ToString(),
    };

    public static string ObjectiveHint(OrganizationObjective objective) => objective switch
    {
        OrganizationObjective.Security => "Il garde de la marge et des réserves.",
        OrganizationObjective.Cost => "Il suit les besoins de près et prend le combustible le moins cher.",
        OrganizationObjective.Pollution => "Il prend le combustible dont la production pollue le moins.",
        OrganizationObjective.Graduates => "Il forme autant de monde qu'il peut en monter de rang chaque année, sans places inutiles.",
        OrganizationObjective.FreeJobs => "Il forme selon les emplois libres du rang au-dessus.",
        OrganizationObjective.Promise => "Il ouvre toutes les places, pour enseigner La Promesse.",
        _ => "",
    };

    public static string Heating(OrganizationHeating heating) => heating switch
    {
        OrganizationHeating.Cheapest => "Le moins cher",
        OrganizationHeating.Cleanest => "Le moins polluant",
        _ => heating.ToString(),
    };

    /// <summary>Un choix de « Chauffage », suivi de la règle commune.</summary>
    public static string HeatingChoiceHint(OrganizationHeating heating) => (heating == OrganizationHeating.Cleanest
        ? "Il préfère le combustible dont la production pollue le moins."
        : "Il préfère le combustible le moins cher au marché.") + "\n" + HeatingHint;

    public static string Priority(OrganizationPriority priority) => priority switch
    {
        OrganizationPriority.Housing => "Les logements",
        OrganizationPriority.Schools => "Les écoles",
        OrganizationPriority.Production => "La production",
        OrganizationPriority.BasicSchools => "Les écoles et lycées",
        OrganizationPriority.Universities => "Les universités",
        _ => "Personne en particulier",
    };

    /// <summary>Quand « Servir d'abord » compte, selon le domaine.</summary>
    public static string PriorityHint(OrganizationDomain domain) => domain == OrganizationDomain.Education
        ? "Qui il sert d'abord quand l'argent manque."
        : "Qui il sert d'abord quand l'eau ou le combustible manque.";

    /// <summary>Le nom proposé : « Énergie — Première commune ».</summary>
    public static string ProposedName(OrganizationDomain domain, string territory) =>
        $"{(domain == OrganizationDomain.Education ? "Éducation" : "Énergie")} — {territory}";

    public static string Money(double amount) => $"{amount:N0} ¤";

    public static string Directors(int count) => count > 1 ? $"{count} cadres" : $"{count} cadre";

    /// <summary>Le nom de ce que mesure <see cref="Coverage"/> dans ce domaine.</summary>
    public static string CoverageLabel(OrganizationDomain domain) =>
        domain == OrganizationDomain.Education ? "Élèves formés" : "Énergie fournie";

    public static string CoverageHint(OrganizationDomain domain) => domain == OrganizationDomain.Education
        ? "La part des élèves visés par son objectif que forment les établissements de ses communes, le mois fini."
        : "La part des besoins d'eau et de chauffage couverte dans son territoire, le mois fini.";

    /// <summary>La part couverte le mois fini ; rien n'est mesuré avant la fin du premier mois.</summary>
    public static string Coverage(OrganizationDomain domain, double? lastMonth) => (domain, lastMonth) switch
    {
        (OrganizationDomain.Education, { } share) => $"{share:P0} de son objectif",
        (OrganizationDomain.Education, null) => "pas encore mesurés",
        (_, { } share) => $"{share:P0} des besoins",
        _ => "pas encore mesurée",
    };

    /// <summary>
    /// À dire avant de créer un organisme de l'éducation : le budget proposé est plus bas que les salaires en place, ventes déduites,
    /// car il ferme les postes inutiles. Null sinon.
    /// </summary>
    public static string? ClosesPosts(OrganizationDomain domain, OrganizationPlanView plan) =>
        domain == OrganizationDomain.Education && plan.SuggestedBudget < plan.MonthlyWages - plan.MonthlySales
            ? $"Le budget proposé ({Money(plan.SuggestedBudget)}) est plus bas que les salaires en place ({Money(plan.MonthlyWages)}) : "
              + "l'organisme fermera les postes inutiles à son objectif. Avec un budget, l'entité qui le crée paie aussi, une fois, "
              + "les salaires en place et le combustible jusqu'à la fin du mois."
            : null;

    /// <summary>
    /// Les places ouvertes d'un établissement : son personnel et son énergie en fixent la part (27 décembre 2026).
    /// </summary>
    public static string OpenPlaces(double places, double staffing, double energy) =>
        $"Places ouvertes : {places * staffing * energy:N0} sur {places:N0} "
        + (staffing <= 0 ? "(aucun personnel : rien n'est enseigné)" : $"(postes pourvus {staffing:P0}, effet de l'énergie {energy:P0})");

    /// <summary>Un refus du moteur : « Impossible : il faut 10 de légitimité CO. »</summary>
    public static string Refusal(string problem) => $"Impossible : {problem}.";

    /// <summary>
    /// Prévient quand le budget est nettement sous celui que propose le moteur (<see cref="LowBudgetShare"/>) : sans budget,
    /// l'organisme ferme tous ses bâtiments. Null sinon : la proposition bouge un peu chaque jour, un petit écart n'alerte pas.
    /// </summary>
    public static string? LowBudget(double budget, double suggested, bool hasWater) => budget >= suggested * LowBudgetShare
        ? null
        : $"Budget trop bas : {Money(budget)} par mois, {Money(suggested)} proposés. Quand sa caisse ne suffit plus, "
          + $"il ferme des postes, jusqu'à fermer tous ses bâtiments{(hasWater ? ", puits compris" : "")}.";

    /// <summary>« Énergie — Première commune : Mine (Charbon) : 188 postes ouverts au lieu de 250, … »</summary>
    public static string Event(string organizationName, OrganizationDecision decision) => $"{organizationName} : {decision.Text}.";

    /// <summary>Les décisions qui méritent une notification : il ne peut pas agir, ou n'a pas de cadre.</summary>
    public static bool IsAlert(OrganizationDecisionKind kind) =>
        kind is OrganizationDecisionKind.Blocked or OrganizationDecisionKind.NoDirection;

    public static string Dissolve(OrganizationView organization, double legitimacyCost)
    {
        var buildings = organization.Buildings.Count;
        var back = buildings switch
        {
            0 => "Il ne gère aucun bâtiment.",
            1 => "Son bâtiment revient à son propriétaire.",
            _ => $"Ses {buildings} bâtiments reviennent à leur propriétaire.",
        };
        return $"Dissoudre « {organization.Name} » ? {back} Sa caisse ({Money(organization.Fund)}) revient à {organization.ManagerName}.\n\n"
            + $"En créer un autre coûtera de nouveau {legitimacyCost:0.#} de légitimité CO.";
    }

    /// <summary>Le motif d'une dépense de légitimité ; le relevé garde le nom, même une fois l'organisme dissous.</summary>
    public static string Creation(string name) => $"Création de {name}";

    public static string ManagedBy(string name) => $"Géré par {name}";

    /// <summary>Ce qu'un organisme fait d'un bâtiment confié, quel que soit son domaine (combustible compris, 28 décembre 2026).</summary>
    public const string ManagedNote =
        "Il fixe ses postes et choisit son combustible chaque mois, paie ses salaires et ce combustible, et touche ses ventes.";

    /// <summary>La raison au survol des réglages grisés d'un bâtiment confié.</summary>
    public static string LockedReason(string name) =>
        $"{name} gère ce bâtiment : il fixe ses postes et choisit son combustible chaque mois. "
        + "Reprenez le bâtiment (Politique → Organisme) pour décider vous-même.";
}
