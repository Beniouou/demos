using Demos.Application;

namespace Demos.Game;

/// <summary>Le bureau du joueur, régénérer la terre d'un bâtiment (décidé le 28 décembre 2026) : le résultat est dit en une phrase.</summary>
public sealed partial class PlayerDesk
{
    public string RegenerateLand(string buildingId)
    {
        var view = new GameView(simulation);
        return simulation.RegenerateLand(buildingId) is { } problem
            ? LandText.Refused(problem)
            : LandText.Started(view.NameOf(buildingId), view.LandRegenerationRule);
    }
}
