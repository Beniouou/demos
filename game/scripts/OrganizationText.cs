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
        "Son budget y entre chaque mois, avec les ventes de ses bâtiments ; elle paie ses cadres, ses salaires et ses chantiers. "
        + "Au-dessus du plafond, le budget n'est plus versé ; le surplus est rendu le 1er janvier.";

    public const string SalesHint = "Ce que ses bâtiments ont vendu pendant le dernier mois fini, versé à sa caisse.";

    public const string StaffingHint =
        "Des cadres dirigent l'organisme. Sans cadre, il ne décide rien ; s'il en manque trop, il décide moins souvent et ne prévoit pas.";

    public const string BudgetHint =
        "Versé chaque mois à sa caisse par l'entité qui le crée. Le budget proposé paie les postes dont l'objectif a besoin, ventes déduites.";

    public const string BuildHint = "Quand l'eau manque, il lance seul un puits ou une pompe, payé par sa caisse.";

    public const string FuelsHint = "Il choisit le combustible de tous les bâtiments publics de son territoire, pas seulement des siens.";

    public const string SettingsNote = "Changer ces réglages est gratuit. Le budget compte au mois suivant.";

    public const string NoDecision = "Aucune décision pour l'instant : il commence le mois qui suit sa création.";

    /// <summary>Le nom d'un domaine.</summary>
    public static string Domain(OrganizationDomain domain) => domain switch
    {
        OrganizationDomain.Energy => "Énergie (eau et chauffage)",
        _ => "Domaine",
    };

    public static string Objective(OrganizationObjective objective) => objective switch
    {
        OrganizationObjective.Security => "Ne jamais manquer",
        OrganizationObjective.Cost => "Dépenser le moins",
        _ => "Polluer le moins",
    };

    public static string ObjectiveHint(OrganizationObjective objective) => objective switch
    {
        OrganizationObjective.Security => "Il garde de la marge et des réserves.",
        OrganizationObjective.Cost => "Il suit les besoins de près et prend le combustible le moins cher.",
        _ => "Il prend le combustible dont la production pollue le moins.",
    };

    public static string Priority(OrganizationPriority priority) => priority switch
    {
        OrganizationPriority.Housing => "Les logements",
        OrganizationPriority.Schools => "Les écoles",
        OrganizationPriority.Production => "La production",
        _ => "Personne en particulier",
    };

    /// <summary>Le nom proposé : « Énergie — Première commune ».</summary>
    public static string ProposedName(string territory) => $"Énergie — {territory}";

    public static string Money(double amount) => $"{amount:N0} ¤";

    public static string Directors(int count) => count > 1 ? $"{count} cadres" : $"{count} cadre";

    /// <summary>L'énergie fournie le mois fini, « pas encore mesurée » avant la fin du premier mois.</summary>
    public static string Coverage(double? lastMonth) => lastMonth is { } share ? $"{share:P0} des besoins" : "pas encore mesurée";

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

    /// <summary>
    /// Le motif d'une dépense de légitimité. Un organisme dissous n'a plus de nom, seulement son identifiant : on ne le montre pas.
    /// </summary>
    public static string Creation(string subject) =>
        subject.StartsWith("organisme-") && subject["organisme-".Length..].All(char.IsAsciiDigit)
            ? "Création d'un organisme (dissous depuis)"
            : $"Création de {subject}";

    public static string ManagedBy(string name) => $"Géré par {name}";

    /// <summary>La raison au survol des réglages grisés d'un bâtiment confié.</summary>
    public static string LockedReason(string name) =>
        $"{name} gère ce bâtiment : il fixe ses postes et son combustible. Reprenez le bâtiment (Politique → Organisme) pour décider vous-même.";
}
