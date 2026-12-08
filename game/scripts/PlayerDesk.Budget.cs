using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Game;

/// <summary>Les décisions du joueur sur le budget de l'État (Économie → Budget).</summary>
public sealed partial class PlayerDesk
{
    public void SetBudgetDraft(BudgetItem item, double amount) => Simulation.SetBudgetDraft(item, amount);

    public void ResetBudgetDraft() => Simulation.ResetBudgetDraft();

    public string VoteBudget()
    {
        var cost = Simulation.BudgetCostOf(World.Budget.Draft);
        return Simulation.TryVoteBudget() switch
        {
            BudgetVoteOutcome.Voted => $"Budget voté pour {Paid(cost)} : il entre en vigueur le 1er du mois prochain.",
            BudgetVoteOutcome.AlreadyVoted => "Un budget est déjà voté : il attend le 1er du mois. Annulez ce vote pour en voter un autre.",
            BudgetVoteOutcome.Unchanged => "Le brouillon est le budget en vigueur : il n'y a rien à voter.",
            _ => "Pas assez de légitimité, même à crédit, pour voter ce budget.",
        };
    }

    /// <summary>
    /// Accorde, remplace ou arrête la rallonge de dotation d'une commune (décidé le 8 décembre 2026) : un montant par habitant
    /// et par an, pendant quelques mois.
    /// </summary>
    public string SetCommuneSupplement(string communeId, double perResidentPerYear, int months)
    {
        var name = World.Structures.GetValueOrDefault(communeId)?.Name ?? communeId;
        if (!Simulation.SetCommuneSupplement(communeId, perResidentPerYear, months))
            return "Commune inconnue.";
        return perResidentPerYear <= 0 || months <= 0
            ? $"Rallonge de {name} arrêtée."
            : $"Rallonge accordée à {name} : {perResidentPerYear:N0} par habitant et par an pendant {months} mois, versée le 1er de chaque mois "
              + "sur le poste Rallonges (puis sur les dotations s'il ne suffit pas).";
    }

    /// <summary>L'État prête une somme à une commune, aux conditions de la loi « Prêts aux communes ».</summary>
    public string LendToCommune(string communeId, double amount)
    {
        var name = World.Structures.GetValueOrDefault(communeId)?.Name ?? communeId;
        var terms = Simulation.CommuneLoanTerms;
        return Simulation.TryLendToCommune(communeId, amount) switch
        {
            CommuneLoanOutcome.Lent when World.CommuneAid.LoanOf(communeId) is { } loan =>
                $"Prêt de {amount:N0} versé à {name} : {loan.MonthlyPayment:N0} par mois pendant {loan.Months} mois ({loan.AnnualRate:P1} par an), retenus sur sa dotation.",
            CommuneLoanOutcome.NoLaw => "Il faut d'abord une loi « Prêts aux communes » (domaine Monnaie, pôle LI) qui fixe un plafond.",
            CommuneLoanOutcome.InvalidAmount => "Choisissez la somme à prêter.",
            CommuneLoanOutcome.AboveCeiling => $"La loi limite un prêt à {terms?.Ceiling:N0} par commune.",
            CommuneLoanOutcome.AlreadyIndebted => $"{name} rembourse déjà un prêt : un seul à la fois.",
            CommuneLoanOutcome.NotEnoughMoney => "Pas assez au poste Investissements (ou au trésor) pour ce prêt.",
            _ => "Commune inconnue.",
        };
    }

    public string CancelBudgetVote()
    {
        var paid = World.Budget.Voted?.Paid ?? new Dictionary<Orientation, double>();
        return Simulation.CancelBudgetVote()
            ? $"Vote du budget annulé : {Paid(paid)} rendu."
            : "Aucun budget n'attend le 1er du mois.";
    }
}
