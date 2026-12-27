using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Godot;

namespace Demos.Game;

/// <summary>
/// Essai « --verifier-lois-energie &lt;dossier&gt; » (27 décembre 2026, avec une fenêtre) : prépare et vote les lois sur l'énergie avec les
/// vrais boutons, ouvre les fiches qu'elles changent, enregistre une capture à chaque étape, et écrit en « ERROR » ce qui ne répond
/// pas comme prévu. L'essai se donne la légitimité et l'argent qu'il lui faut.
/// </summary>
public partial class LawCommissionPage
{
    public static async void CheckLater(Hud hud, GameView view, Simulation simulation, System.Action playDay, string folder)
    {
        var tree = hud.GetTree();
        await hud.ToSignal(tree.CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
        if (DisplayServer.GetName() == "headless")
        {
            GD.Print("Lois sur l'énergie : pas de fenêtre (--headless), rien à vérifier.");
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
            GD.PrintErr($"ERROR: lois sur l'énergie : {exception}");
        }
        GD.Print(problems == 0 ? "Lois sur l'énergie : tout répond comme prévu." : $"Lois sur l'énergie : {problems} problème(s).");
        tree.Quit();
        return;

        void Expect(bool ok, string what)
        {
            if (ok)
                return;
            problems++;
            GD.PrintErr($"ERROR: lois sur l'énergie : {what}");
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

        void CloseDialogs()
        {
            foreach (var window in hud.GetViewport().GetEmbeddedSubwindows().Where(w => w.Visible))
                window.Hide();
        }

        T Find<T>() where T : Control => Descendants(hud).OfType<T>().First(c => c.IsVisibleInTree());

        Button ButtonOf(Node page, string text) => Descendants(page).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text.StartsWith(text));

        async Task Click(Button button)
        {
            await TopBar.ClickAt(button.GetViewport(), button.GetGlobalRect().GetCenter());
            await Frames();
        }

        async Task<LawCommissionPage> Prepare(string templateId)
        {
            hud.Menu.OpenTab(MainMenu.PoliticsMenu, "Éditeur de lois");
            await Frames();
            var page = Find<LawCommissionPage>();
            page._schema.Selected = $"modele:{templateId}";
            await Frames();
            await Click(ButtonOf(page, "Préparer une loi depuis ce modèle"));
            Expect(page._schema.Selected?.StartsWith("brouillon:") == true, $"le modèle {templateId} n'a pas donné de brouillon");
            return page;
        }

        async Task NextMonth()
        {
            var month = simulation.Clock.Today.Month;
            while (simulation.Clock.Today.Month == month)
                playDay();
            playDay();
            await Frames();
            CloseDialogs();
            await Frames();
        }

        async Task Run()
        {
            var commune = PrototypeScenario.FirstCommuneId;
            simulation.World.CommuneFundOf(commune).Deposit(400_000);
            foreach (var pole in Demos.Domain.Politics.Orientation.All)
                simulation.World.Legitimacy.Add(pole, 300);
            for (var day = 0; day < 5; day++)
                playDay();
            CloseDialogs();
            Descendants(hud).OfType<NotificationStack>().First().Hide();
            var (organization, problem) = simulation.TryCreateOrganization(OrganizationDomain.Energy, commune, "Énergie", ["puits", "mine", "camp-forestier"],
                new OrganizationSettings(OrganizationObjective.Security, 30_000));
            Expect(organization is not null, $"organisme d'essai refusé : {problem}");

            // Interdire le charbon : l'alerte, puis les trois positions.
            var page = await Prepare("interdiction-charbon");
            Expect(page._energyWarning is { Visible: true }, "interdire le charbon n'alerte pas");
            Expect(ButtonOf(page._actions, "interdit").ButtonPressed, "« interdit » n'est pas la position choisie");
            GD.Print(page._schema.Sheet.GetParsedText());
            await Shot("01-interdiction");
            await Click(ButtonOf(page._actions, "à éviter"));
            Expect(view.LawDrafts()[0].Law.Bricks![0].Value == 0.5, "« à éviter » n'est pas pris");
            GD.Print(page._schema.Sheet.GetParsedText());
            Expect(page._energyWarning is { Visible: false }, "« à éviter » alerte alors que le charbon couvre le manque ajouté");
            await Shot("02-a-eviter");
            await Click(ButtonOf(page._actions, "interdit"));

            // Les deux combustibles interdits : l'alerte, et le vote refusé avec sa raison.
            await Click(ButtonOf(page, "Voter"));
            Expect(view.VotedLawChanges().Count == 1, "l'interdiction du charbon n'est pas votée");
            page = await Prepare("protection-forets");
            await Click(ButtonOf(page, "Voter"));
            Expect(page._message.Visible && page._message.Text == EnergyLawText.NoFuelLeft, $"mauvais message de refus : « {page._message.Text} »");
            await Shot("03-vote-refuse");
            await Click(ButtonOf(page, "Abandonner"));

            page = await Prepare("eau-pour-tous");
            var slider = Descendants(page._actions).OfType<HSlider>().First();
            slider.Value = 0.5;
            await Frames();
            Expect(Descendants(page._actions).OfType<Label>().Any(l => l.Text == "50 %"), "l'eau gratuite n'est pas en pourcentage");
            GD.Print(page._schema.Sheet.GetParsedText());
            Expect(page._energyWarning is { Visible: false }, "la loi sur l'eau reprend l'alerte du charbon");
            await Shot("04-eau-gratuite");
            await Click(ButtonOf(page, "Voter"));
            page = await Prepare("foyers-d-abord");
            await Shot("05-foyers");
            await Click(ButtonOf(page, "Voter"));
            Expect(view.VotedLawChanges().Count == 3, $"{view.VotedLawChanges().Count} lois votées au lieu de 3");
            await NextMonth();
            hud.Menu.OpenTab(MainMenu.PoliticsMenu, "Code civil");
            await Shot("06-code-civil");

            // Les fiches : un logement privé (eau et logements d'abord), un bâtiment public hors organisme, l'organisme.
            var world = simulation.World;
            var housing = world.Structures.Values.First(b => b.HousingPlaces > 0 && b.Ownership != Demos.Domain.Politics.Ownership.Public && world.CommuneOf(b) == commune);
            hud.Menu.ShowBuilding(housing.Id);
            await Frames();
            var heating = Descendants(Find<BuildingsPage>()).OfType<OptionButton>().First(o => o.IsVisibleInTree() && o.ItemCount == 2 && o.GetItemText(0) == "bois");
            Expect(heating.IsItemDisabled(1) && heating.Selected == 0 && heating.GetItemTooltip(1).Length > 0, "le charbon interdit n'est pas grisé avec sa raison");
            await Shot("07-logement");
            foreach (var line in new PlayerDesk(simulation).SheetOf(housing.Id)!.Info)
                GD.Print($"  {line}");
            Expect(new PlayerDesk(simulation).SetHeating(housing.Id, 1).StartsWith("Interdit par la loi"), "un combustible interdit est accepté");

            hud.Menu.OpenTab(MainMenu.PoliticsMenu, MainMenu.OrganizationPageTitle);
            await Frames();
            var serveFirst = Descendants(Find<OrganizationPage>()).OfType<OptionButton>().First(o => o.IsVisibleInTree() && o.TooltipText.StartsWith("Imposé par la loi"));
            Expect(serveFirst.Disabled, "« Servir d'abord » n'est pas grisé");
            Find<OrganizationPage>().EnsureControlVisible(serveFirst);
            await Shot("08-organisme");

            // La même loi, seulement « à éviter » : le combustible de secours dans la fiche.
            var banning = world.Laws.First(l => l.Bricks.Any(b => b.Brick == "chauffage-charbon"));
            var draft = simulation.DraftAmendment(banning.Id)!;
            Expect(new PlayerDesk(simulation).SetDraftBrick(draft, 0, 0.5) == "" && new PlayerDesk(simulation).Vote(draft).StartsWith("Voté"), "la modification n'est pas votée");
            await NextMonth();
            for (var day = 0; day < 20; day++)
                playDay();
            CloseDialogs();
            hud.Menu.ShowBuilding(housing.Id);
            await Shot("09-secours");
            GD.Print($"Secours : {view.EnergyRulesOf(housing.Id)}");
            // De « à éviter » à « interdit » : ce que dit l'estimation du moteur.
            draft = simulation.DraftAmendment(banning.Id)!;
            new PlayerDesk(simulation).SetDraftBrick(draft, 0, 0);
            hud.Menu.OpenTab(MainMenu.PoliticsMenu, "Éditeur de lois");
            await Frames();
            page = Find<LawCommissionPage>();
            page._schema.Selected = $"brouillon:{draft}";
            await Frames();
            Expect(page._energyWarning is { Visible: true }, "passer de « à éviter » à « interdit » n'alerte pas");
            GD.Print($"À éviter → interdit : {page._energyWarning?.Text}");
            await Shot("10-secours-perdu");
        }
    }

    private static IEnumerable<Node> Descendants(Node node) => node.GetChildren().SelectMany(child => Descendants(child).Prepend(child));
}
