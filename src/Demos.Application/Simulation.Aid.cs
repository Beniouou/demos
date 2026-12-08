using Demos.Domain.Economy;

namespace Demos.Application;

/// <summary>Ce qu'a donné une demande de prêt d'une commune.</summary>
public enum CommuneLoanOutcome
{
    Lent,

    /// <summary>Aucune loi « Prêts aux communes » ne les ouvre (plafond à 0).</summary>
    NoLaw,

    UnknownCommune,

    /// <summary>La somme demandée est nulle ou négative.</summary>
    InvalidAmount,

    /// <summary>Au-delà du plafond fixé par la loi.</summary>
    AboveCeiling,

    /// <summary>La commune rembourse déjà un prêt : un seul à la fois.</summary>
    AlreadyIndebted,

    /// <summary>Le poste Investissements (ou le trésor) n'a pas assez.</summary>
    NotEnoughMoney,
}

/// <summary>
/// L'aide de l'État aux communes pauvres (décidé le 8 décembre 2026) : la rallonge de dotation et le prêt. La dotation de
/// projet, liée à un chantier, est dans <see cref="Build"/>. Accorder une aide ne coûte pas de légitimité : elle se paie
/// au vote du budget (postes Chantiers et Rallonges) ou de la loi « Prêts aux communes » (pôle LI).
/// </summary>
public sealed partial class Simulation
{
    /// <summary>
    /// Action du joueur : accorde (ou remplace) une rallonge de dotation à une commune, un montant par habitant et par an
    /// pendant quelques mois, versée chaque mois avec la dotation ; un montant ou une durée nuls l'arrêtent. Faux pour une
    /// commune inconnue.
    /// </summary>
    public bool SetCommuneSupplement(string communeId, double perResidentPerYear, int months)
    {
        if (!World.Communes.Any(c => c.Id == communeId))
            return false;
        World.CommuneAid.SetSupplement(communeId, Math.Max(0, perResidentPerYear), Math.Max(0, months));
        return true;
    }

    /// <summary>Les conditions des prêts aux communes votées par l'État, ou null sans loi qui les ouvre.</summary>
    public LoanTerms? CommuneLoanTerms =>
        World.Structures.Values.FirstOrDefault(s => s.IsNational) is { } state ? World.LawBook.CommuneLoanTermsOf(state.Id) : null;

    /// <summary>
    /// Action du joueur : l'État prête une somme à une commune, aux conditions de la loi en vigueur (plafond, taux, durée).
    /// L'argent est pris sur le poste Investissements et versé à la caisse de la commune ; la mensualité sera retenue sur sa
    /// dotation. Ne change rien si le prêt est impossible.
    /// </summary>
    public CommuneLoanOutcome TryLendToCommune(string communeId, double amount)
    {
        if (!World.Communes.Any(c => c.Id == communeId))
            return CommuneLoanOutcome.UnknownCommune;
        if (CommuneLoanTerms is not { } terms)
            return CommuneLoanOutcome.NoLaw;
        if (amount <= 0)
            return CommuneLoanOutcome.InvalidAmount;
        if (amount > terms.Ceiling + 1e-6)
            return CommuneLoanOutcome.AboveCeiling;
        if (World.CommuneAid.LoanOf(communeId) is not null)
            return CommuneLoanOutcome.AlreadyIndebted;
        var envelope = World.EnvelopeOf(BudgetItem.Investment);
        if (!envelope.TrySpend(amount))
            return CommuneLoanOutcome.NotEnoughMoney;

        World.CommuneFundOf(communeId).Deposit(amount);
        World.CommuneAid.Lend(communeId, amount, terms);
        return CommuneLoanOutcome.Lent;
    }
}
