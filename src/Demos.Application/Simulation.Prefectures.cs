using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Application;

/// <summary>
/// La caisse des préfectures (décidé le 27 décembre 2026) : la dotation que l'État leur verse chaque mois, et l'aide
/// qu'elles peuvent donner aux chantiers de leurs communes (la dotation de projet, voir <see cref="Build"/>).
/// </summary>
public sealed partial class Simulation
{
    /// <summary>
    /// Vrai si cette préfecture peut payer une dotation de projet dans cette commune : elle la contient (à toute
    /// profondeur) et son siège est bâti.
    /// </summary>
    public bool CanPrefectureAid(string prefectureId, string communeId) =>
        World.PaysFromPrefectureFund(prefectureId)
        && World.Structures.TryGetValue(communeId, out var commune)
        && StructureTree.IsWithin(commune, prefectureId, World.Structures);

    /// <summary>
    /// La dotation du mois de chaque préfecture au siège bâti : un douzième du montant annuel par habitant × les habitants de
    /// ses communes, une fois par mois (le 1er, ou le lendemain de la fin de son chantier). Une préfecture de préfectures
    /// reçoit aussi pour les communes de celles qu'elle contient. Si le trésor ne suffit pas, chacune reçoit la même part ;
    /// les dotations aux communes passent avant.
    /// </summary>
    private void PayPrefectureGrantsIfDue()
    {
        var month = Clock.Today.Year * 12 + Clock.Today.Month;
        var paidFor = World.PrefectureGrantsPaidFor;
        var perResident = World.Budget.Current[BudgetItem.Prefectures] / 12;
        var due = World.Structures.Values
            .Where(s => World.PaysFromPrefectureFund(s.Id) && paidFor.GetValueOrDefault(s.Id) != month)
            .ToDictionary(s => s.Id, s => perResident * World.PrefectureResidents(s.Id));
        if (due.Count == 0)
            return;

        foreach (var id in due.Keys)
            paidFor[id] = month;
        var wanted = due.Values.Sum();
        var envelope = World.EnvelopeOf(BudgetItem.Prefectures);
        var pot = Math.Max(0, Math.Min(wanted, envelope.Balance));
        if (pot <= 0 || !envelope.TrySpend(pot))
            return;
        foreach (var (id, amount) in due)
            World.PrefectureFundOf(id).Deposit(amount * pot / wanted);
    }
}
