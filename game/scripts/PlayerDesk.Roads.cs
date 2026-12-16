namespace Demos.Game;

/// <summary>
/// Le bureau du joueur, faire d'un sentier une route (décidé le 5 décembre 2026) : la simulation vérifie la liaison, prend
/// les matériaux et lance le chantier ; la réponse dit ce qui s'est passé, pour une notification et la page Transport.
/// </summary>
public sealed partial class PlayerDesk
{
    public DeskAnswer UpgradeRoad(string a, string b)
    {
        var outcome = Simulation.UpgradeRoad(a, b);
        var view = new Demos.Application.GameView(Simulation);
        var link = $"{Name(a)} – {Name(b)}";
        if (outcome is { Started: true, Plan: { } plan })
            return new DeskAnswer($"Chantier de route lancé : {link}, {Demos.Application.Simulation.RoadDaysFor(plan)} jours. "
                + $"Matériaux : {view.DescribePlan(plan)}.");
        return new DeskAnswer(outcome.Plan is { } refused
            ? $"Route impossible : {outcome.Problem}. Matériaux : {view.DescribePlan(refused)}."
            : $"Route impossible : {outcome.Problem}.");
    }
}
