using System.Linq;
using System.Threading.Tasks;
using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Map;
using Demos.Game.Map;
using Godot;

namespace Demos.Game;

/// <summary>
/// L'essai « --verifier-emplacement » (28 décembre 2026) : le filtre des ressources se coche au choix d'un emplacement et
/// revient à son état d'avant ; une capture montre les terres altérées. Écrit « ERROR » pour chaque écart.
/// </summary>
public partial class ConstructionPage
{
    public static async void CheckSiteLater(Hud hud, GameView view, Demos.Application.Simulation simulation, string folder)
    {
        async Task Frames(int count = 10)
        {
            for (var i = 0; i < count; i++)
                await hud.ToSignal(hud.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        void Expect(bool ok, string problem)
        {
            if (!ok)
                GD.PrintErr($"ERROR: emplacement : {problem}");
        }
        static ConstructionPage? Find(Node node) =>
            node as ConstructionPage ?? node.GetChildren().Select(Find).FirstOrDefault(p => p is not null);

        static System.Collections.Generic.IEnumerable<Node> Descendants(Node node) =>
            node.GetChildren().SelectMany(c => Descendants(c).Prepend(c));

        await Frames(30);
        var map = hud.Map;
        // Des terres usées à plusieurs degrés, une en régénération (pour l'essai seulement).
        var states = new[] { 0.55, 0.75, 0.9 };
        var lands = view.Lands();
        for (var i = 0; i < lands.Count; i++)
        {
            var cells = simulation.World.LandCellsOf(simulation.World.Structures[lands[i].BuildingId]);
            // Une seule journée d'usure, 365 fois trop forte : les autres terres n'ont pas le temps de se reposer.
            simulation.World.Land.RunDaily([new ExploitedLand(lands[i].BuildingId, cells,
                (1 - states[i % states.Length]) / Balance.Current.LandYearlyWear * 365)]);
        }
        if (lands.FirstOrDefault(l => l.Kind == "foret") is { } forest)
            simulation.World.Land.Regenerate(forest.BuildingId, forest.BuildingName,
                simulation.World.LandCellsOf(simulation.World.Structures[forest.BuildingId]));

        async Task Choose(string typeId)
        {
            hud.Menu.OpenTab(MainMenu.EconomyMenu, "Construire");
            await Frames();
            if (Find(hud) is not { } page)
            {
                Expect(false, "la page Construire ne s'ouvre pas");
                return;
            }
            page._schema.Selected = $"type:{typeId}";
            await Frames();
            page._build.EmitSignal(BaseButton.SignalName.Pressed);
            await Frames();
            Expect(map.IsPlacing, $"{typeId} : la carte n'est pas en mode pose");
            Expect(map.HasFilter(MapFilters.Deposits), $"{typeId} : le filtre des ressources n'est pas coché");
        }

        foreach (var typeId in new[] { "ferme", "camp-forestier", "carriere", "mine" })
        {
            await Choose(typeId);
            map.CancelPlacement();
            Expect(!map.HasFilter(MapFilters.Deposits), $"{typeId} : le filtre reste coché après l'annulation");
        }
        // Coché par le joueur avant : il le reste. Décoché par le joueur pendant : il le reste aussi.
        map.SetFilter(MapFilters.Deposits, true);
        await Choose("ferme");
        map.CancelPlacement();
        Expect(map.HasFilter(MapFilters.Deposits), "le filtre du joueur est décoché");
        map.SetFilter(MapFilters.Deposits, false);
        await Choose("ferme");
        map.SetFilter(MapFilters.Deposits, false);
        map.CancelPlacement();
        Expect(!map.HasFilter(MapFilters.Deposits), "le filtre décoché par le joueur est revenu");

        // Le volet des calques ouvert suit le filtre coché tout seul.
        hud.ToggleMapLayers();
        await Choose("ferme");
        Expect(Descendants(hud).OfType<CheckBox>().Any(b => b.Text.Contains("Ressources minières") && b.ButtonPressed), "la case du volet ne suit pas le filtre");
        hud.ToggleMapLayers();
        // De plus près, la souris sur la terre de la ferme.
        for (var i = 0; i < 6; i++)
            map._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true, Position = map.Size / 2 });
        map._GuiInput(new InputEventMouseMotion { Position = map.Size / 2 + new Vector2(0, -70) });
        await Frames(30);
        var problems = hud.BannerProblems();
        Expect(problems.Count == 0, string.Join(" ; ", problems));
        // Le même contrôle volet des calques ouvert : le bandeau descend sous lui.
        hud.ToggleMapLayers();
        await Frames();
        Expect(hud.BannerProblems().Count == 0, "volet des calques ouvert : " + string.Join(" ; ", hud.BannerProblems()));
        hud.ToggleMapLayers();
        await Frames();
        await hud.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        hud.GetViewport().GetTexture().GetImage()?.SavePng(folder.PathJoin("emplacement.png"));
        GD.Print("Emplacement : vérification finie.");
        hud.GetTree().Quit();
    }
}
