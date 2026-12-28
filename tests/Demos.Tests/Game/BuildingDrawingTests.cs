namespace Demos.Tests.Game;

/// <summary>Les dessins des bâtiments (game/assets/batiments), montrés derrière la fiche dans Unités de production.</summary>
public class BuildingDrawingTests
{
    [Fact]
    public void Chaque_dessin_porte_le_nom_d_un_type_de_batiment()
    {
        var folder = Path.Combine(GameData.Folder, "..", "assets", "batiments");
        var names = Directory.GetFiles(folder, "*.webp").Select(Path.GetFileNameWithoutExtension).ToList();
        var types = Demos.Application.PrototypeScenario.Create(GameData.Content()).World.BuildingTypes;

        Assert.NotEmpty(names);
        // Un nom mal écrit laisserait la fiche sans dessin, sans rien signaler.
        Assert.All(names, name => Assert.Contains(name!, types.Keys));
    }
}
