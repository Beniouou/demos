using System.Linq;
using Godot;

namespace Demos.Game;

/// <summary>
/// Les trois actes dans la partie (décidé le 30 novembre 2026) : les messages de la recherche et du chantier dans le
/// journal et en notification, et les écrans plein écran (annonce de l'acte II, choix du Grand Œuvre, épilogue), qui mettent le jeu en pause.
/// </summary>
public partial class Main
{
    private void ListenToActs()
    {
        _simulation.ExileEnded += () => ShowActScreen(ResearchAnnouncementScreen());
        _simulation.ResearchStarted += () => Note(MessageCategory.PromiseAndWork, "L'Athanor est achevé : l'œuvre au blanc commence. Une question vous attend (Savoir → L'Athanor).",
            EventWeight.Important, () => _hud.Menu.OpenTab(MainMenu.KnowledgeMenu, "L'Athanor"));
        _simulation.QuestionAsked += rank => Note(MessageCategory.PromiseAndWork, $"L'Athanor pose sa question {rank + 1} (Savoir → L'Athanor).",
            EventWeight.Important, () => _hud.Menu.OpenTab(MainMenu.KnowledgeMenu, "L'Athanor"));
        _simulation.TrialCompleted += trial => Note(MessageCategory.PromiseAndWork, $"Épreuve faite : {trial.Text.ToLowerInvariant()}.", open: () => _hud.Menu.OpenTab(MainMenu.KnowledgeMenu, "L'Athanor"));
        _simulation.ResearchCompleted += ShowGreatWorkChoice;
        _simulation.GreatWorkStageCompleted += stage => Note(MessageCategory.PromiseAndWork, $"Le Grand Œuvre : l'étape {stage + 1} est achevée.",
            EventWeight.Important, () => _hud.Menu.OpenTab(MainMenu.KnowledgeMenu, "Le chantier du Grand Œuvre"));
        _simulation.GreatWorkCompleted += ShowEpilogue;
        AthanorPage.ChoiceRequested += ShowGreatWorkChoice;
        GreatWorkPage.EpilogueRequested += ShowEpilogue;
        // Les pages sont des événements statiques : la partie suivante (scène rechargée) ne doit pas les garder.
        TreeExiting += () =>
        {
            AthanorPage.ChoiceRequested -= ShowGreatWorkChoice;
            GreatWorkPage.EpilogueRequested -= ShowEpilogue;
        };
    }

    /// <summary>
    /// Essais (captures) : « --acte annonce|athanor|choix|chantier|epilogue » met la partie à ce moment des actes et montre
    /// l'écran ou la page correspondante.
    /// </summary>
    private void TryActsTestArgs(string[] args)
    {
        var asked = System.Array.IndexOf(args, "--acte");
        if (asked < 0 || asked + 1 >= args.Length)
            return;

        var world = _simulation.World;
        var acts = world.Acts;
        acts.ExileOver = true;
        var step = args[asked + 1];
        if (step == "annonce")
        {
            ShowActScreen(ResearchAnnouncementScreen());
            return;
        }

        var commune = world.Communes.First().Id;
        world.AddConstructionSite(new Demos.Domain.Economy.ConstructionSite(new Demos.Domain.Politics.Structure("athanor-essai", "Athanor",
            Demos.Domain.Politics.StructureKind.Building, commune, TypeId: Demos.Application.Simulation.AthanorTypeId), 1));
        _simulation.AdvanceDay();
        if (step == "athanor")
        {
            _simulation.AnswerQuestion("terre");
            _simulation.ChooseTrial("terre-silo");
            acts.Thought = Demos.Application.Simulation.ResearchTotal * 0.2;
            _hud.Menu.OpenTab(MainMenu.KnowledgeMenu, "L'Athanor");
            return;
        }

        acts.Proposals.Add(new Demos.Domain.Acts.WorkProposal("terre-rendue", [Demos.Domain.Acts.Voice.History],
            "Vos communes ont connu une pollution de 0,41 par habitant : votre histoire appelle à rendre à la terre ce qui lui a été pris."));
        acts.Proposals.Add(new Demos.Domain.Acts.WorkProposal("graine", [Demos.Domain.Acts.Voice.Thought], "Vos réponses l'ont appelé 2 fois."));
        acts.Proposals.Add(new Demos.Domain.Acts.WorkProposal("caveau", [Demos.Domain.Acts.Voice.People], "Personne ne le rejette."));
        if (step == "choix")
        {
            ShowGreatWorkChoice();
            return;
        }

        _simulation.ChooseGreatWork("terre-rendue");
        if (step == "chantier")
        {
            world.MarketOf(commune).Offer("ciment", 120, Demos.Domain.Economy.Market.StateSellerId(commune));
            _simulation.AdvanceDay();
            _hud.Menu.OpenTab(MainMenu.KnowledgeMenu, "Le chantier du Grand Œuvre");
            return;
        }

        acts.Contributors.Add(commune);
        acts.Stage = 3;
        acts.Completed = _view.Today;
        ShowEpilogue();
    }

    private ActScreen ResearchAnnouncementScreen()
    {
        var screen = new ResearchAnnouncement(_view);
        // L'Athanor se pose comme tout bâtiment : Économie → Construire.
        screen.BuildRequested += () => _hud.Menu.OpenTab(MainMenu.EconomyMenu, "Construire");
        return screen;
    }

    private void ShowGreatWorkChoice() =>
        ShowActScreen(new GreatWorkChoiceScreen(_view, _desk, message => Note(MessageCategory.PromiseAndWork, message)));

    private void ShowEpilogue()
    {
        var screen = new EpilogueScreen(_view);
        screen.Ended += () => GetTree().ReloadCurrentScene();
        ShowActScreen(screen);
    }

    private void ShowActScreen(ActScreen screen)
    {
        _paused = true;
        _pendingDays = 0;
        var layer = new CanvasLayer { Layer = 10 };
        AddChild(layer);
        layer.AddChild(screen);
        screen.Closed += layer.QueueFree;
    }
}
