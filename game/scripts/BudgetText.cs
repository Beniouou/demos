using Demos.Domain.Economy;

namespace Demos.Game;

/// <summary>Les textes de l'onglet Économie → Budget et leurs bulles d'aide.</summary>
public static class BudgetText
{
    public static string Name(BudgetItem item) => item switch
    {
        BudgetItem.Grants => "Dotations aux communes",
        BudgetItem.Construction => "Chantiers",
        BudgetItem.Roads => "Routes",
        BudgetItem.Supplements => "Rallonges de dotation",
        BudgetItem.Prefectures => "Préfectures",
        _ => "Investissements",
    };

    /// <summary>Le poste, avec le rond de son pôle.</summary>
    public static string Label(BudgetItem item) =>
        $"{LegitimacyText.PoleCode(BudgetItems.PoleOf(item))} {Name(item)}";

    public static string Hint(BudgetItem item) => item switch
    {
        BudgetItem.Grants =>
            "Un montant par habitant et par an : chaque commune reçoit le 1er de chaque mois un douzième de ce montant × ses habitants du moment. Une commune qui grandit reçoit donc plus. "
            + "Une commune paie les salaires et le fonctionnement de ses bâtiments publics avec sa caisse seule : le trésor ne prend plus le relais.",
        BudgetItem.Construction => "Les matériaux achetés pour construire : chantiers, camp de base d'une commune, siège d'une préfecture. Enveloppe vide : aucun chantier ne démarre.",
        BudgetItem.Roads => "Construction et entretien des liaisons payées par l'État. Enveloppe vide : pas de route neuve, et une liaison non entretenue descend d'un niveau.",
        BudgetItem.Supplements =>
            "Les rallonges accordées à des communes pauvres (en bas de la page) : un supplément par habitant pendant quelques mois. "
            + "Si le poste ne suffit pas, le reste est pris sur les dotations, ce qui réduit d'autant ce que reçoivent toutes les communes.",
        BudgetItem.Prefectures =>
            "Un montant par habitant et par an, versé chaque mois à la caisse des préfectures dont le siège est bâti, pour les habitants de leurs communes. "
            + "Une préfecture paie avec sa caisse les routes entre ses communes et peut aider leurs chantiers. Enveloppe vide : elle ne reçoit rien.",
        _ => "La dotation de fondation d'une commune, le rachat d'une nationalisation et les prêts aux communes (remboursés par une retenue sur leur dotation). Enveloppe vide : l'action est refusée.",
    };

    public const string Aid =
        "Aider une commune pauvre (décidé le 8 décembre 2026). La rallonge ajoute un montant par habitant et par an à sa dotation pendant quelques mois, sur le poste Rallonges. "
        + "Le prêt suit la loi « Prêts aux communes » (plafond, taux, durée) : il est pris sur le poste Investissements et remboursé par une retenue sur sa dotation, "
        + "un seul à la fois. Accorder une aide ne coûte pas de légitimité : on la paie au vote du budget ou de la loi. "
        + "Pour un chantier communal, la dotation de projet se demande dans Économie → Construire.";

    public const string Voted = "L'enveloppe de l'année, entière dès le 1er janvier. Ce qui n'est pas dépensé au 31 décembre est perdu pour le poste (le trésor le garde).";

    public const string Spent = "Ce que le poste a dépensé depuis le 1er janvier (ou depuis le début de la partie).";

    public const string Available = "Ce qui reste au poste cette année. On ne dépense jamais plus que le trésor.";

    public const string Projected =
        "La dépense de l'année si elle continue au même rythme (pour les dotations : avec les habitants d'aujourd'hui). ⚠ quand l'enveloppe ne suffira pas.";

    public const string Draft =
        "Le prochain budget (pour les dotations, un montant par habitant et par an). Voté, il entre en vigueur le 1er du mois suivant et remplace les enveloppes de l'année ; ce qui a déjà été dépensé reste compté. Au 1er janvier, le budget est reconduit tel quel.";

    public const string Cost =
        "Chaque poste qui augmente coûte, dans son pôle, un coût de base plus une part de l'augmentation (pour les dotations : la hausse par habitant × les habitants du pays). Baisser ou reconduire ne coûte rien. On peut voter à crédit, comme une loi.";

    public const string Month =
        "Ce qui est entré au trésor de l'État et ce qui en est sorti, par motif, sur les 30 derniers jours : le relevé des mouvements du trésor, "
        + "le même que la bulle du trésor dans la barre du haut. Les dépenses comptent les postes du budget, mais aussi les bâtiments de l'État et l'allocation chômage.";

    public const string MonthBalance =
        "Recettes moins dépenses sur ces jours : c'est de combien le trésor a changé. La date où il serait vide suppose que ce rythme continue.";

    public const string Funds = "La caisse de chaque commune, ses habitants et la dotation qu'elle reçoit chaque mois avec le budget en vigueur.";
}
