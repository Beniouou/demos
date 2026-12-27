using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Demos.Application;
using Godot;

namespace Demos.Game;

/// <summary>
/// Essai « --verifier-service-commun &lt;dossier&gt; » (27 décembre 2026, avec une fenêtre) : prépare la loi depuis la page, la vote,
/// attend son mois, règle le surplus et vide la caisse, avec une capture à chaque étape ; écrit en « ERROR » ce qui ne répond pas
/// comme prévu. L'essai se donne la légitimité qu'il lui faut.
/// </summary>
public partial class CommonServicePage
{
    public static async void CheckLater(Hud hud, GameView view, Simulation simulation, System.Action playDay, string folder)
    {
        var tree = hud.GetTree();
        await hud.ToSignal(tree.CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
        if (DisplayServer.GetName() == "headless")
        {
            GD.Print("Service commun : pas de fenêtre (--headless), rien à vérifier.");
            return;
        }
        var problems = 0;
        try
        {
            await Run();
        }
        catch (System.Exception exception)
        {
            problems++;
            GD.PrintErr($"ERROR: service commun : {exception}");
        }
        GD.Print(problems == 0 ? "Service commun : tout répond comme prévu." : $"Service commun : {problems} problème(s).");
        tree.Quit();
        return;

        void Expect(bool ok, string what)
        {
            if (ok)
                return;
            problems++;
            GD.PrintErr($"ERROR: service commun : {what}");
        }

        async Task Frames(int count = 6)
        {
            for (var frame = 0; frame < count; frame++)
                await hud.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }

        async Task Shot(string name)
        {
            await Frames();
            await hud.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            hud.GetViewport().GetTexture().GetImage().SavePng($"{folder}/{name}.png");
        }

        async Task<CommonServicePage> Open()
        {
            foreach (var window in hud.GetViewport().GetEmbeddedSubwindows().Where(w => w.Visible))
                window.Hide();
            hud.Menu.OpenTab(MainMenu.EconomyMenu, CommonServiceText.PageTitle);
            await Frames();
            return Descendants(hud).OfType<CommonServicePage>().First(p => p.IsVisibleInTree());
        }

        async Task Run()
        {
            foreach (var pole in Demos.Domain.Politics.Orientation.All)
                simulation.World.Legitimacy.Add(pole, 300);
            playDay();
            var page = await Open();
            Expect(page._surpluses.GetChildCount() == 0, "un surplus se règle sans loi");
            await Shot("01-sans-loi");

            var commune = PrototypeScenario.FirstCommuneId;
            page._level.Select(page._levels.FindIndex(l => l.Id == commune));
            var prepare = Descendants(page).OfType<Button>().First(b => b.Text.StartsWith("Préparer la loi"));
            await TopBar.ClickAt(prepare.GetViewport(), prepare.GetGlobalRect().GetCenter());
            await Frames();
            var draft = view.LawDrafts().SingleOrDefault();
            Expect(draft is { Law.Bricks.Count: 2 } && draft.Law.StructureId == commune, "le bouton n'a pas préparé la loi de la commune");
            await Shot("02-brouillon");
            if (draft is null)
                return;
            GD.Print($"Vote : {page._desk.Vote(draft.Id)}");
            Expect(view.VotedCommonServiceLaws().Count == 1, "la loi n'est pas votée");
            await Shot("03-votee");

            var month = simulation.Clock.Today.Month;
            while (simulation.Clock.Today.Month == month)
                playDay();
            for (var day = 0; day < 3; day++)
                playDay();
            page = await Open();
            Expect(page._surpluses.GetChildCount() == 1, "aucun surplus à régler avec la loi");
            GD.Print(page._text.GetParsedText());
            await Shot("04-en-vigueur");

            var slider = Descendants(page._surpluses).OfType<HSlider>().First();
            var at = slider.GetGlobalRect();
            await TopBar.ClickAt(slider.GetViewport(), new Vector2(at.End.X - 2, at.GetCenter().Y));
            await Frames();
            Expect(view.CommonServices()[0].Surplus > 0.45, $"le curseur donne {view.CommonServices()[0].Surplus:P0} au lieu du maximum");
            await Shot("05-surplus");

            // La caisse vide : l'alerte doit dire que l'argent manque.
            for (var day = 0; day < 3; day++)
            {
                var fund = simulation.World.CommuneFundOf(commune);
                fund.TrySpend(fund.Balance);
                playDay();
            }
            page = await Open();
            Expect(page._warning is { Visible: true } && page._warning.Text.Contains("L'argent manque"), $"caisse vide, alerte : « {page._warning.Text} »");
            GD.Print(page._warning.Text);
            await Shot("06-caisse-vide");

            hud.Menu.ShowBuilding("mine");
            await Shot("07-batiment");
        }
    }

    private static IEnumerable<Node> Descendants(Node node) => node.GetChildren().SelectMany(child => Descendants(child).Prepend(child));
}
