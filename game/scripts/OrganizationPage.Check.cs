using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Godot;

namespace Demos.Game;

/// <summary>
/// Essai « --verifier-organisme &lt;dossier&gt; » (27 décembre 2026, avec une fenêtre) : actionne les vrais boutons de la page
/// Organisme et des fiches liées sur un peu plus de deux mois de jeu, enregistre une capture à chaque étape dans le dossier, et
/// écrit en « ERROR » ce qui ne répond pas comme prévu. L'essai se donne la légitimité, l'argent et la préfecture qu'il lui faut.
/// </summary>
public partial class OrganizationPage
{
    public static async void CheckLater(Hud hud, GameView view, Simulation simulation, System.Action playDay, string folder)
    {
        var tree = hud.GetTree();
        await hud.ToSignal(tree.CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
        if (DisplayServer.GetName() == "headless")
        {
            GD.Print("Organisme : pas de fenêtre (--headless), rien à vérifier.");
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
            GD.PrintErr($"ERROR: organisme : {exception}");
        }
        GD.Print(problems == 0 ? "Organisme : tout répond comme prévu." : $"Organisme : {problems} problème(s).");
        tree.Quit();
        return;

        void Expect(bool ok, string what)
        {
            if (ok)
                return;
            problems++;
            GD.PrintErr($"ERROR: organisme : {what}");
        }

        async Task Frames(int count = 4)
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

        // Un vrai clic, après avoir fait défiler jusqu'au bouton.
        async Task Click(OrganizationPage page, Control target)
        {
            page.EnsureControlVisible(target);
            await Frames();
            await TopBar.ClickAt(page.GetViewport(), target.GetGlobalRect().GetCenter());
            await Frames();
        }

        // Les fenêtres du jeu (lois en vigueur, bilans) bloqueraient les clics suivants.
        void CloseDialogs()
        {
            foreach (var window in hud.GetViewport().GetEmbeddedSubwindows().Where(w => w.Visible))
                window.Hide();
        }

        T Find<T>() where T : Node => Descendants(hud).OfType<T>().First(n => n is not Control control || control.IsVisibleInTree());

        async Task<OrganizationPage> Open()
        {
            hud.Menu.OpenTab(MainMenu.PoliticsMenu, MainMenu.OrganizationPageTitle);
            await Frames();
            return Find<OrganizationPage>();
        }

        async Task Tick(OrganizationPage page, params string[] names)
        {
            foreach (var name in names)
            {
                var box = Descendants(page._candidates).OfType<CheckBox>().FirstOrDefault(b => b.Text.StartsWith(name));
                Expect(box is not null, $"« {name} » n'est pas proposé");
                if (box is not null)
                    await Click(page, box);
            }
        }

        async Task Run()
        {
            var commune = PrototypeScenario.FirstCommuneId;
            simulation.World.CommuneFundOf(commune).Deposit(400_000);
            // Le premier jour, personne n'est encore embauché : le budget proposé y est moitié trop bas. L'essai commence le 3 janvier.
            playDay();
            playDay();
            CloseDialogs();
            var page = await Open();
            Expect(page._empty.Visible, "la liste vide ne se montre pas");
            await Shot("01-aucun");

            await Click(page, page._firstCreate);
            await Tick(page, "Puits", "Mine", "Camp de bûcheron");
            Expect(page._draft.Buildings.Count == 3, $"{page._draft.Buildings.Count} bâtiments cochés au lieu de 3");
            Expect(page._draft.Budget == page._draft.Suggested && page._draft.Budget > 0, "le budget ne suit pas la proposition");
            GD.Print($"Création : légitimité CO {view.LegitimacyOf(Simulation.OrganizationPole):0.0}, budget proposé {page._draft.Suggested:N0}, « {page._problem.Text} »");
            page.EnsureControlVisible(page._create);
            await Shot("02-creation-depart");
            simulation.World.Legitimacy.Add(Simulation.OrganizationPole, 50);
            page._planKey = "";
            await Frames();
            page._creationForm.Budget.Value = 0;
            await Frames();
            Expect(page._creationWarning.Visible, "aucune alerte avec un budget de zéro");
            await Click(page, page._creationForm.ObjectiveButton(OrganizationObjective.Cost));
            Expect(page._draft.Budget == 0, "changer d'objectif a écrasé le budget du joueur");
            page.EnsureControlVisible(page._create);
            await Shot("03-budget-trop-bas");
            await Click(page, page._creationForm.ObjectiveButton(OrganizationObjective.Security));
            await Click(page, page._creationForm.UseSuggested);
            Expect(page._draft.Budget == page._draft.Suggested && !page._creationWarning.Visible, "le budget proposé n'est pas repris");
            await Click(page, page._create);
            var organization = view.OrganizationList().SingleOrDefault();
            Expect(organization is { Buildings.Count: 3 }, "l'organisme n'est pas créé avec ses trois bâtiments");
            if (organization is null)
                return;
            var id = organization.Id;
            page.ScrollVertical = 0;
            await Shot("04-fiche-creee");

            // Un second organisme de l'énergie au même endroit : refus du moteur.
            page.ShowCreation();
            await Frames();
            Expect(page._create.Disabled && page._problem.Visible, "un second organisme au même endroit n'est pas refusé");
            page.EnsureControlVisible(page._create);
            await Shot("05-refus");

            // Un bâtiment confié : réglages grisés, puis le lien vers son organisme.
            hud.Menu.ShowBuilding("mine");
            await Shot("06-batiment-confie");
            var link = Descendants(Find<BuildingsPage>()).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text.StartsWith("Géré par"));
            Expect(link is not null, "la fiche ne dit pas qui gère la mine");
            foreach (var text in new[] { "Fixer à la main", "Revenir à l'automatique" })
                Expect(Descendants(Find<BuildingsPage>()).OfType<Button>().First(b => b.Text == text) is { Disabled: true, TooltipText.Length: > 0 },
                    $"« {text} » n'est pas grisé avec sa raison");
            link?.EmitSignal(BaseButton.SignalName.Pressed);
            await Frames();
            page = Find<OrganizationPage>();
            Expect(page._selected == id, "le lien n'ouvre pas la fiche de l'organisme");

            // Deux mois, puis jusqu'à sa première décision : la mine vend son combustible aux bâtiments publics et peut garder ses postes
            // jusqu'au 1er avril (28 décembre 2026).
            for (var day = 0; day < 62 || day < 102 && view.OrganizationOf(id)!.Decisions.Count == 0; day++)
            {
                playDay();
                await Frames(1);
                CloseDialogs();
            }
            organization = view.OrganizationOf(id)!;
            GD.Print($"Après deux mois ou plus : caisse {organization.Fund:N0} sur {organization.FundCeiling:N0}, ventes {organization.SalesLastMonth:N0}, "
                + $"énergie {organization.CoverageLastMonth:P0}, postes pourvus {organization.Staffing:P0}, budget {organization.Settings.MonthlyBudget:N0}, proposé {page._suggestedInForce:N0}, alerte « {page._warning.Text} »");
            foreach (var decision in organization.Decisions)
                GD.Print($"  {decision.Date} {decision.Kind} : {decision.Text}");
            Expect(organization.Decisions.Count > 0, "aucune décision en deux mois");
            Fits(page, "fiche, énergie");
            page.ScrollVertical = 0;
            await Shot("07-deux-mois");
            page.ScrollVertical = 10_000;
            await Shot("08-decisions");

            page._sheetForm.Budget.Value = 1_000;
            await Frames();
            await Click(page, page._apply);
            Expect(view.OrganizationOf(id)!.Settings.MonthlyBudget == 1_000, "le budget n'a pas changé");
            Expect(page._warning.Visible, "aucune alerte avec un budget de 1 000");
            page.ScrollVertical = 0;
            await Shot("09-budget-change");

            await Click(page, Descendants(page._buildings).OfType<Button>().First(b => b.Text == "Reprendre"));
            Expect(view.OrganizationOf(id)!.Buildings.Count == 2, "le bâtiment n'est pas repris");
            Expect(page._addableIds.Count > 0, "le bâtiment repris n'est pas proposé de nouveau");
            page.ScrollVertical = 0;
            await Shot("10-repris");

            hud.Menu.OpenTab(MainMenu.JournalMenu, "Journal");
            await Shot("11-journal");
            hud.Menu.OpenTab(MainMenu.EconomyMenu, "Budget");
            await Shot("12-budget-pays");
            hud.Menu.ShowStructure(id);
            await Shot("13-arbre-organisme");

            page = await Open();
            await Click(page, page._dissolve);
            var dialog = tree.Root.GetChildren().OfType<ConfirmationDialog>().LastOrDefault(d => d.Visible);
            Expect(dialog is not null, "dissoudre ne demande pas de confirmation");
            await Shot("14-dissoudre");
            dialog?.GetOkButton().EmitSignal(BaseButton.SignalName.Pressed);
            await Frames();
            Expect(view.OrganizationList().Count == 0 && page._empty.Visible, "l'organisme n'est pas dissous");
            await Shot("15-dissous");
            // Le relevé garde 30 jours : un organisme créé et dissous aujourd'hui y laisse son nom.
            var brief = simulation.TryCreateOrganization(OrganizationDomain.Energy, commune, "Régie des eaux", ["puits"], new OrganizationSettings()).Organization;
            Expect(brief is not null && simulation.DissolveOrganization(brief.Id), "l'organisme d'un jour n'est pas créé puis dissous");
            hud.Menu.OpenTab(MainMenu.PoliticsMenu, "Légitimité de la nation");
            Expect(view.LegitimacyLedger().Spendings.Any(s => LegitimacyText.Spending(s) == "Création de Régie des eaux"),
                "l'organisme dissous a perdu son nom dans les dépenses de légitimité");
            await Shot("16-legitimite");
            await Education(commune);

            await Prefecture(commune);
        }

        // Rien ne dépasse à droite : la page ne défile que de haut en bas (27 décembre 2026).
        void Fits(OrganizationPage page, string where)
        {
            var need = page.GetChild<Control>(0).GetCombinedMinimumSize().X;
            Expect(need <= page.Size.X, $"{where} : la page demande {need:N0} px sur {page.Size.X:N0}");
        }

        // Un organisme de l'éducation : ses propres objectifs, un mois de jeu, la fiche de l'école, puis la dissolution.
        async Task Education(string commune)
        {
            simulation.World.Legitimacy.Add(Simulation.OrganizationPole, 50);
            var page = await Open();
            page.ShowCreation();
            await Frames();
            Expect(page._creationForm.Objectives.SequenceEqual(view.ObjectivesFor(OrganizationDomain.Energy)), "les objectifs de l'énergie ne sont pas les siens");
            Fits(page, "création, énergie");
            Expect(!page._creationForm.HeatingButton(OrganizationHeating.Cheapest).IsVisibleInTree(), "« Chauffage » se montre pour l'énergie");
            page._domain.Select(page._domain.GetItemIndex((int)OrganizationDomain.Education));
            page._domain.EmitSignal(OptionButton.SignalName.ItemSelected, page._domain.Selected);
            await Frames();
            Expect(page._creationForm.Objectives.SequenceEqual(view.ObjectivesFor(OrganizationDomain.Education)), "les objectifs de l'éducation ne sont pas les siens");
            Expect(page._name.Text.StartsWith("Éducation"), $"nom proposé « {page._name.Text} »");
            await Tick(page, view.NameOf("ecole"), view.NameOf("universite"));
            await Click(page, page._creationForm.ObjectiveButton(OrganizationObjective.FreeJobs));
            await Click(page, page._creationForm.ObjectiveButton(OrganizationObjective.Graduates));
            Expect(page._creationForm.HeatingButton(OrganizationHeating.Cheapest).ButtonPressed, "« Le moins cher » n'est pas choisi par défaut");
            await Click(page, page._creationForm.HeatingButton(OrganizationHeating.Cleanest));
            Expect(page._closing.Visible, "rien ne dit que des postes fermeront");
            Fits(page, "création, éducation");
            page.ScrollVertical = 0;
            await Shot("21-education-creation");
            page.EnsureControlVisible(page._create);
            await Shot("22-education-avant-de-valider");
            await Click(page, page._create);
            var organization = view.OrganizationList().SingleOrDefault(o => o.Domain == OrganizationDomain.Education);
            Expect(organization is { Buildings.Count: 2, Settings: { Objective: OrganizationObjective.Graduates, Heating: OrganizationHeating.Cleanest } },
                "l'organisme de l'éducation n'est pas créé avec ses réglages");
            if (organization is null)
                return;
            for (var day = 0; day < 62; day++)
            {
                playDay();
                await Frames(1);
                CloseDialogs();
            }
            organization = view.OrganizationOf(organization.Id)!;
            GD.Print($"Éducation après 62 jours : caisse {organization.Fund:N0}, élèves {organization.CoverageLastMonth:P0}, budget {organization.Settings.MonthlyBudget:N0}, alerte « {page._warning.Text} »");
            foreach (var decision in organization.Decisions)
                GD.Print($"  {decision.Date} {decision.Kind} : {decision.Text}");
            Fits(page, "fiche, éducation");
            page.ScrollVertical = 0;
            await Shot("23-education-fiche");
            page.ScrollVertical = 10_000;
            await Shot("24-education-reglages");
            // La fiche relit le réglage choisi à la création ; un autre réglage enregistré le garde, puis il se change ici aussi.
            Expect(page._sheetForm.HeatingButton(OrganizationHeating.Cleanest).ButtonPressed, "la fiche ne relit pas « Le moins polluant »");
            await Click(page, page._sheetForm.ObjectiveButton(OrganizationObjective.FreeJobs));
            await Click(page, page._apply);
            Expect(view.OrganizationOf(organization.Id)!.Settings is { Objective: OrganizationObjective.FreeJobs, Heating: OrganizationHeating.Cleanest },
                "enregistrer un autre réglage a changé le chauffage");
            await Click(page, page._sheetForm.HeatingButton(OrganizationHeating.Cheapest));
            await Click(page, page._apply);
            Expect(view.OrganizationOf(organization.Id)!.Settings.Heating == OrganizationHeating.Cheapest, "le chauffage choisi dans la fiche n'est pas enregistré");
            page.EnsureControlVisible(page._apply);
            await Shot("26-education-chauffage");
            hud.Menu.ShowBuilding("ecole");
            await Shot("25-ecole-confiee");
            simulation.DissolveOrganization(organization.Id);
        }

        async Task Prefecture(string commune)
        {
            var world = simulation.World;
            world.AddStructure(new Structure("commune-2", "Commune d'essai", StructureKind.PoliticalEntity, PrototypeScenario.StateId));
            foreach (var material in world.BuildingTypes[Simulation.PrefectureTypeId].ConstructionMaterials(1))
                world.ConstructionReserveOf(commune).Add(material.ProductId, material.Quantity);
            var pole = Demos.Domain.Politics.Orientation.FromCode("LI");
            world.Legitimacy.Add(pole, 100);
            var prefecture = simulation.TryFoundPrefecture("Préfecture du Nord", PrototypeScenario.StateId, [commune, "commune-2"], commune, PaymentMode.StockFirst, pole);
            Expect(prefecture is not null, "la préfecture d'essai n'est pas fondée");
            if (prefecture is null)
                return;
            hud.Menu.ShowStructure(prefecture.Id);
            await Shot("17-prefecture-chantier");
            for (var day = 0; day < 400 && view.Prefectures().First(p => p.Id == prefecture.Id).BuildingId is null; day++)
            {
                playDay();
                CloseDialogs();
            }
            for (var day = 0; day < 3; day++)
                playDay();
            CloseDialogs();
            await Shot("18-prefecture");

            // Un chantier que la commune ne peut pas payer : la préfecture paie la dotation.
            world.PrefectureFundOf(prefecture.Id).Deposit(50_000);
            world.ConstructionReserveOf(commune).Keep("materiaux-de-construction", 0);
            world.MarketOf(commune).Keep("materiaux-de-construction", 0);
            world.MarketOf(commune).Offer("materiaux-de-construction", 5_000, Market.StateSellerId(commune));
            var fund = world.CommuneFundOf(commune);
            fund.TrySpend(fund.Balance);
            fund.Deposit(simulation.PlanConstruction(world.BuildingTypes["grenier"], commune).Money * 0.4);
            // Les notifications cacheraient le choix du payeur sur la capture.
            Find<NotificationStack>().Hide();
            hud.Menu.ShowCommuneTab(commune, "Construire");
            await Frames();
            var before = world.PrefectureFundBalanceOf(prefecture.Id);
            await Find<ConstructionPage>().CheckPrefectureGrant("grenier", Expect, Frames, Shot);
            Expect(world.PrefectureFundBalanceOf(prefecture.Id) < before, "la caisse de la préfecture n'a pas payé la dotation");
        }
    }

    private static IEnumerable<Node> Descendants(Node node) => node.GetChildren().SelectMany(child => Descendants(child).Prepend(child));
}
