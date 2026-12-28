using System.Linq;
using Demos.Application;
using Demos.Domain.Economy;
using Demos.Infrastructure;
using Godot;
using Orientation = Demos.Domain.Politics.Orientation;

namespace Demos.Game;

/// <summary>
/// Adaptateur d'entrée Godot : gère l'horloge réelle, la pause et les vitesses,
/// et appelle la simulation jour par jour. Aucune règle du jeu ici.
/// </summary>
public partial class Main : Node
{
    // Durée réelle d'un jour de jeu : 5 s en ×1, 2 s en ×2, 0,5 s en ×3, 0,1 s en ×4.
    private static readonly double[] SecondsPerDay = [5, 2, 0.5, 0.1];
    private static readonly string[] SpeedLabels = ["×1", "×2", "×3", "×4"];

    private Simulation _simulation = null!;
    private GameView _view = null!;
    private PlayerDesk _desk = null!;
    private Hud _hud = null!;
    private bool _paused = true;
    private int _speedIndex;
    private double _pendingDays;
    private System.Collections.Generic.IReadOnlyList<Demos.Domain.Map.RoadChange>? _lastRoadChanges;
    // Les événements des journées jouées dans cette image : chacun dans le journal, les importants aussi en notification
    // (décidé le 16 décembre 2026).
    private readonly System.Collections.Generic.List<JournalEntry> _events = [];
    // Les relevés du 1er du mois et du 1er janvier, pour la notification du mois et le bilan de l'année (MainReview.cs).
    private PeriodSnapshot _monthStart = null!;
    private PeriodSnapshot _yearStart = null!;
    private bool _yearEnded;
    // Les chantiers vus à l'image d'avant : un nouveau est un chantier lancé.
    private System.Collections.Generic.HashSet<string> _knownSites = [];

    // Vrai une fois la partie créée, après l'écran « Nouvelle partie ».
    private bool _started;

    // Le contenu du jeu, gardé pour la refondation (les Promesses et les engagements du catalogue).
    private JsonContentSource _content = null!;

    /// <summary>
    /// D'abord l'écran « Nouvelle partie » (carte, mode, puis La Promesse et le serment ; 24 et 27 novembre 2026) ; la
    /// partie n'est créée qu'après ces choix.
    /// </summary>
    public override void _Ready()
    {
        // « -- --carte <nom> » en ligne de commande : la partie commence tout de suite sur cette carte (essais, captures) ;
        // avec « --exil <promesse> » (« eg-ec-co »), en départ d'exil avec cette Promesse et son premier engagement par axe.
        var args = OS.GetCmdlineUserArgs();
        var asked = System.Array.IndexOf(args, "--carte");
        if (asked >= 0 && asked + 1 < args.Length)
        {
            var exile = TestExile(args);
            StartGame(new NewGameChoice(args[asked + 1], exile, exile is null ? null : StartingLaws.None));
            return;
        }

        var layer = new CanvasLayer();
        AddChild(layer);
        var screen = new NewGameScreen();
        screen.Init();
        layer.AddChild(screen);
        // Essais : « --assistant » passe l'écran du mode, en mode avec La Promesse (captures).
        if (System.Array.IndexOf(args, "--assistant") >= 0)
            screen.CallDeferred(NewGameScreen.MethodName.SkipToPromise);
        screen.Started += choice =>
        {
            layer.QueueFree();
            StartGame(choice);
        };
    }

    /// <summary>Le départ d'exil des essais en ligne de commande (« --exil eg-ec-co »), ou null.</summary>
    private static ExileStart? TestExile(string[] args)
    {
        var asked = System.Array.IndexOf(args, "--exil");
        if (asked < 0 || asked + 1 >= args.Length)
            return null;
        var content = new JsonContentSource(fileName => FileAccess.GetFileAsString($"res://data/{fileName}"));
        var promise = content.LoadPromises().FirstOrDefault(p => p.Id == args[asked + 1]);
        if (promise is null)
            return null;
        var catalogue = content.LoadEngagements();
        var engagements = promise.Orientations.Select(pole => catalogue.First(e => e.Kept && e.Orientation == pole)).ToList();
        return new ExileStart("Essai", promise, engagements);
    }

    /// <summary>Crée la partie (carte, départ, Promesse, lois de l'An I), puis l'écran de jeu.</summary>
    private void StartGame(NewGameChoice choice)
    {
        _content = new JsonContentSource(fileName => FileAccess.GetFileAsString($"res://data/{fileName}"),
            fileName => FileAccess.GetFileAsBytes($"res://data/{fileName}"), choice.MapName);
        var content = _content;
        _simulation = PrototypeScenario.Create(content, choice.Laws, choice.Exile);
        // Les trois actes et le Grand Œuvre (décidé le 30 novembre 2026).
        _simulation.LoadActs(content.LoadGreatWorks());

        // Sous un CanvasLayer, l'interface se cale sur la fenêtre (sous un simple Node, elle n'aurait pas de taille).
        var interfaceLayer = new CanvasLayer();
        AddChild(interfaceLayer);

        _hud = new Hud();
        interfaceLayer.AddChild(_hud);
        // L'interface du joueur ne reçoit que la vue en lecture seule et le bureau du joueur, dont chaque décision
        // passe par la simulation : elle ne touche jamais le moteur.
        _view = new GameView(_simulation);
        _desk = new PlayerDesk(_simulation);
        _hud.Init(_view, _desk, SpeedLabels, content.MapName);
        _hud.TopBar.PauseToggled += () => _paused = !_paused;
        _hud.TopBar.SpeedChosen += speed => _speedIndex = speed;
        // Le lieu de la barre du haut suit la commune choisie dans les menus, et ses chiffres ouvrent leurs pages.
        _hud.TopBar.Attach(_view, _hud.Menu);
        // Un clic sur une commune de la carte ouvre le menu Communes sur elle ; sur une préfecture, sa fiche dans Structure.
        _hud.Map.StructureClicked += _hud.Menu.ShowClicked;
        _hud.Map.RoadClicked += _hud.Menu.ShowRoad;
        // La carte suit la commune du menu Communes (flèches, clic, bâtiment d'une autre commune).
        _hud.Menu.Focus.Changed += _hud.Map.CenterOnCommune;

        // Fonder une commune : Politique → Création d'entité politique (aussi par la touche C), puis la carte pour
        // l'emplacement.
        _hud.Menu.CommuneSiteRequested += ChooseCommuneSite;

        // Au 1er du mois, des lois votées entrent en vigueur : le jeu se met en pause et les montre (règle des lois).
        var enactedDialog = new LawsEnactedDialog(UiTheme.Create());
        AddChild(enactedDialog);
        _simulation.LawsEnacted += enacted =>
        {
            _paused = true;
            _pendingDays = 0;
            enactedDialog.ShowEnacted(_view, enacted);
        };

        // Les événements de la simulation : le journal et, pour les importants, une notification
        // (décidé le 16 décembre 2026, Socle « Retour au joueur »).
        _monthStart = PeriodSnapshot.Take(_view);
        _yearStart = _monthStart;
        _knownSites = _view.ConstructionSites().Select(s => s.BuildingId).ToHashSet();
        _simulation.BuildingCompleted += building =>
        {
            // La fin d'un chantier : le bâtiment pulse sur la carte, la notification l'ouvre au clic.
            var id = building.Id;
            _hud.Map.Pulse(id);
            Note(MessageCategory.Construction, EventText.BuildingCompleted(_view, building), EventWeight.Important, () => ShowBuilding(id));
        };
        // Les habitants promis par les communes associées à une fondation (28 décembre 2026).
        _simulation.SettlersArrived += (communeId, arrivals) =>
            Note(MessageCategory.Construction, EventText.SettlersArrived(_view, communeId, arrivals), EventWeight.Important,
                () => _hud.Menu.ShowClicked(communeId));
        _simulation.BuildingMoved += building =>
        {
            var id = building.Id;
            Note(MessageCategory.Construction, EventText.BuildingMoved(_view, building), open: () => ShowBuilding(id));
        };
        // Une terre régénérée (28 décembre 2026).
        _simulation.LandRegenerated += land => Note(MessageCategory.Construction, LandText.Finished(land.Name, _view.LandOf(land.BuildingId)?.State),
            open: () => ShowBuilding(land.BuildingId));
        _simulation.RoadCompleted += road => Note(MessageCategory.Roads, EventText.RoadCompleted(_view, road), open: () => _hud.Menu.ShowRoad(road.A, road.B));
        // La Promesse : une trahison en notification ; le pacte déchiré met en pause et ouvre ses trois choix.
        _simulation.PromiseBetrayed += (engagement, cause) =>
            Note(MessageCategory.PromiseAndWork, $"La Promesse est trahie : « {engagement.Text} » ({cause}). L'encre de l'article pâlit.",
                EventWeight.Important, () => _hud.Menu.OpenTab(MainMenu.PoliticsMenu, "La Promesse"));
        _simulation.OrganizationDecided += NoteOrganization;
        _simulation.PactTorn += ShowPactTorn;
        ListenToActs();
        _simulation.CompaniesNationalizedByLaw += taken => Note(MessageCategory.Laws, EventText.NationalizedByLaw(_view, taken), EventWeight.Important);
        _simulation.SeasonPassed += () => Note(MessageCategory.Reviews, EventText.SeasonStarted(_view));
        // Le bilan de l'année vient après celui du mois de décembre, une fois la journée jouée (MainReview.cs).
        _simulation.YearPassed += () => _yearEnded = true;
        _started = true;

        // L'arrivée en exil : le jeu est en pause, la fenêtre dit ce que les exilés ont et ce qui leur manque.
        if (choice.Exile is not null)
        {
            var arrival = new AcceptDialog
            {
                Theme = UiTheme.Create(),
                Title = "Arrivée en exil",
                OkButtonText = "Commencer",
                DialogAutowrap = true,
                DialogText = ArrivalText.Of(_view, PrototypeScenario.FirstCommuneId),
                MinSize = new Vector2I(620, 0),
            };
            AddChild(arrival);
            arrival.PopupCentered();
        }

        // Essais : « --menu "La Promesse" » ouvre ce menu dès le départ (captures).
        var args = OS.GetCmdlineUserArgs();
        var menu = System.Array.IndexOf(args, "--menu");
        if (menu >= 0 && menu + 1 < args.Length)
            _hud.Menu.OpenMenu(args[menu + 1]);
        // « --batiment <id> » : Unités de production ouvertes sur ce bâtiment (essais, captures).
        var shown = System.Array.IndexOf(args, "--batiment");
        if (shown >= 0 && shown + 1 < args.Length)
            _hud.Menu.ShowBuilding(args[shown + 1]);
        // « --jours <n> » : la partie avance de n jours dès le départ (essais, captures : les sentiers s'ouvrent au 1er du mois),
        // jouées comme en partie (relevés, notifications, bilan de l'année).
        var days = System.Array.IndexOf(args, "--jours");
        if (days >= 0 && days + 1 < args.Length && int.TryParse(args[days + 1], out var count))
            for (var day = 0; day < count; day++)
                PlayDay();
        // « --transport » : Économie → Transport de la première commune, avec ses sentiers (essais, captures).
        if (System.Array.IndexOf(args, "--transport") >= 0 && _view.Roads().FirstOrDefault() is { } road)
            _hud.Menu.ShowRoad(road.A, road.B);
        // « --essai-suivi » : une alerte de chaque sorte et une longue liste du suivi ; « --verifier-coin » : ce qui se recouvre
        // sur la carte, en ERROR (essais, 17 décembre 2026).
        _hud.SampleStatus = System.Array.IndexOf(args, "--essai-suivi") >= 0;
        // « --essai-notifications » : une importante et un résultat d'action (en plein écran, seule la première se voit).
        if (System.Array.IndexOf(args, "--essai-notifications") >= 0)
            _hud.ShowSampleNotifications();
        // « --onglet <titre> » : avec « --menu », cet onglet du menu ; « --epingler » : la première commune épinglée ;
        // « --glossaire <mot> » : Aide → Glossaire sur ce mot (essais, captures, 17 décembre 2026).
        var tab = System.Array.IndexOf(args, "--onglet");
        if (menu >= 0 && menu + 1 < args.Length && tab >= 0 && tab + 1 < args.Length)
            _hud.Menu.OpenTab(args[menu + 1], args[tab + 1]);
        if (System.Array.IndexOf(args, "--epingler") >= 0 && _view.CommuneNames().FirstOrDefault() is { Id: { } pinned })
            _hud.Menu.Pins.Toggle(pinned);
        var glossary = System.Array.IndexOf(args, "--glossaire");
        if (glossary >= 0 && glossary + 1 < args.Length)
            _hud.Menu.ShowGlossary(args[glossary + 1]);
        if (System.Array.IndexOf(args, "--verifier-coin") >= 0)
            _hud.CheckOverlaysLater();
        // « --legitimite <montant> » : chaque pôle à ce montant, pour voir si la barre du haut tient (27 décembre 2026).
        var legitimacy = System.Array.IndexOf(args, "--legitimite");
        if (legitimacy >= 0 && legitimacy + 1 < args.Length && int.TryParse(args[legitimacy + 1], out var amount))
            foreach (var pole in Demos.Domain.Politics.Orientation.All)
                _simulation.World.Legitimacy.Add(pole, amount - _view.LegitimacyOf(pole));
        // « --verifier-barre » : clique sur chaque case de la barre du haut (26 décembre 2026).
        if (System.Array.IndexOf(args, "--verifier-barre") >= 0)
            _hud.TopBar.CheckClicksLater();
        // « --verifier-pages » : ouvre chaque page et écrit en ERROR celles plus larges que le panneau (forme des menus,
        // 22 décembre 2026 ; avec une fenêtre, par exemple --write-movie).
        if (System.Array.IndexOf(args, "--verifier-pages") >= 0)
            _hud.Menu.CheckPageWidths();
        // « --verifier-organisme <dossier> » : actionne la page Organisme et enregistre des captures (27 décembre 2026).
        var organization = System.Array.IndexOf(args, "--verifier-organisme");
        if (organization >= 0 && organization + 1 < args.Length)
            OrganizationPage.CheckLater(_hud, _view, _simulation, PlayDay, args[organization + 1]);
        // « --verifier-lois-energie <dossier> » : prépare et vote les lois sur l'énergie, avec des captures (27 décembre 2026).
        var energyLaws = System.Array.IndexOf(args, "--verifier-lois-energie");
        if (energyLaws >= 0 && energyLaws + 1 < args.Length)
            LawCommissionPage.CheckLater(_hud, _view, _simulation, PlayDay, args[energyLaws + 1]);
        // « --verifier-service-commun <dossier> » : prépare et vote la loi, règle le surplus, avec des captures (27 décembre 2026).
        var commonService = System.Array.IndexOf(args, "--verifier-service-commun");
        if (commonService >= 0 && commonService + 1 < args.Length)
            CommonServicePage.CheckLater(_hud, _view, _simulation, PlayDay, args[commonService + 1]);
        // « --verifier-emplacement <dossier> » : use des terres, choisit l'emplacement d'une ferme et vérifie que le filtre des
        // ressources suit, avec une capture (28 décembre 2026).
        var site = System.Array.IndexOf(args, "--verifier-emplacement");
        if (site >= 0 && site + 1 < args.Length)
            ConstructionPage.CheckSiteLater(_hud, _view, _simulation, args[site + 1]);
        // « --mode <nom> » : ce mode de carte dès le départ (essais, captures).
        var mode = System.Array.IndexOf(args, "--mode");
        if (mode >= 0 && mode + 1 < args.Length)
            _hud.SelectMapMode(args[mode + 1]);
        // « --vues » : la liste des vues de la légitimité ouverte ; « --capitale » : la carte centrée sur la capitale (essais,
        // captures, 22 décembre 2026). Une seconde après le départ, une fois l'écran en place.
        if (System.Array.IndexOf(args, "--vues") >= 0)
            GetTree().CreateTimer(1).Timeout += _hud.OpenLegitimacyViews;
        if (System.Array.IndexOf(args, "--capitale") >= 0)
            GetTree().CreateTimer(0.5).Timeout += _hud.Map.CenterOnCapital;
        // « --lieu <commune|nation> » et « --volet <lieux|indicateur|ressources> » : le lieu de la barre du haut et un de ses
        // volets ouvert (essais, captures, 26 décembre 2026).
        var place = System.Array.IndexOf(args, "--lieu");
        var popup = System.Array.IndexOf(args, "--volet");
        if (place >= 0 && place + 1 < args.Length)
        {
            var shownCommune = _view.CommuneNames().FirstOrDefault(c => c.Name == args[place + 1] || (args[place + 1] == "commune")).Id;
            var shownPopup = popup >= 0 && popup + 1 < args.Length ? args[popup + 1] : null;
            GetTree().CreateTimer(1).Timeout += () => _hud.TopBar.ShowForTest(shownCommune, shownPopup);
        }
        // « --calques » : les calques de la carte ouverts (essais, captures, 21 décembre 2026).
        if (System.Array.IndexOf(args, "--calques") >= 0)
            Callable.From(_hud.ToggleMapLayers).CallDeferred();
        // « --retour » : une page ouverte depuis une autre (le Budget puis Politique → Code civil), puis un retour (essai).
        if (System.Array.IndexOf(args, "--retour") >= 0)
        {
            _hud.Menu.OpenTab(MainMenu.EconomyMenu, "Budget");
            _hud.Menu.OpenTab(MainMenu.PoliticsMenu, "Code civil");
            GD.Print($"Retour : {_hud.Menu.GoBack()}");
        }
        TryActsTestArgs(args);
    }

    /// <summary>
    /// Le pacte vient de se déchirer : pause, et les trois choix (terminer avec un bilan, continuer sans promesse,
    /// refonder avec un nouveau serment).
    /// </summary>
    private void ShowPactTorn()
    {
        _paused = true;
        _pendingDays = 0;
        var layer = new CanvasLayer { Layer = 10 };
        AddChild(layer);
        var screen = new PactTornScreen(_view);
        layer.AddChild(screen);
        screen.Ended += () =>
        {
            var summary = new AcceptDialog
            {
                Theme = UiTheme.Create(),
                Title = "Fin de la partie",
                OkButtonText = "Nouvelle partie",
                DialogAutowrap = true,
                DialogText = $"Le pacte est déchiré en l'An {_view.Today.Year - 1899} de l'exil.\n\n"
                    + $"Habitants : {_view.TotalResidents:N0}. Trésor : {_view.TreasuryBalance:N0}.",
                MinSize = new Vector2I(480, 0),
            };
            layer.AddChild(summary);
            summary.Confirmed += () => GetTree().ReloadCurrentScene();
            summary.Canceled += () => GetTree().ReloadCurrentScene();
            summary.PopupCentered();
        };
        screen.Continued += () =>
        {
            _hud.ShowMessage(_desk.ContinueWithoutPromise());
            layer.QueueFree();
        };
        screen.Refounding += () =>
        {
            screen.Visible = false;
            var wizard = new PromiseWizard(_content.LoadPromises(), _content.LoadEngagements(), _content.LoadLawCatalogue(),
                withLaws: false, peopleName: _view.Promise()?.PeopleName ?? "");
            layer.AddChild(wizard);
            wizard.Cancelled += () =>
            {
                wizard.QueueFree();
                screen.Visible = true;
            };
            wizard.Finished += chosen =>
            {
                wizard.QueueFree();
                var oath = new OathScreen(chosen, []);
                layer.AddChild(oath);
                oath.Signed += signature =>
                {
                    _hud.ShowMessage(_desk.Refound(chosen.Promise, chosen.Engagements, signature));
                    layer.QueueFree();
                };
            };
        };
    }

    public override void _Process(double delta)
    {
        if (!_started)
            return;

        if (!_paused)
        {
            _pendingDays += delta / SecondsPerDay[_speedIndex];
            // La boucle s'arrête si une journée met le jeu en pause (des lois entrées en vigueur).
            while (_pendingDays >= 1 && !_paused)
            {
                _pendingDays -= 1;
                PlayDay();
            }
        }

        // Les chantiers lancés (menu Construire, carte, fondation…), même en pause.
        NoteNewConstructionSites();
        // Les événements de l'image (le 1er janvier : routes, saison, mois, année) : au journal, les importants en notification.
        if (_events.Count > 0)
        {
            _hud.Report(_events.ToList());
            _events.Clear();
        }

        _hud.TopBar.Refresh(_view, _paused, _speedIndex);
        _hud.Menu.Refresh();
        _hud.Map.Refresh(_view);
        // L'état de la nation : bande d'alertes, liste du suivi, mode de carte (16 décembre 2026).
        _hud.RefreshStatus();
    }

    /// <summary>Une journée jouée : la simulation avance, puis les relevés et le retour au joueur.</summary>
    private void PlayDay()
    {
        _simulation.AdvanceDay();
        // Les relevés des produits (Économie → Statistiques) et de la population (Société → Évolution) : chaque jour
        // joué, tassés à un par mois au-delà d'un an (décidé le 21 novembre 2026).
        _hud.Menu.ProductionHistory.Record(_view);
        _hud.Menu.History.Record(_view);
        // Le stock de légitimité (Politique → Légitimité) : chaque jour, tassé à un par mois au-delà de 30 jours.
        _hud.Menu.LegitimacyHistory.Record(_view);
        // Les chiffres de la barre du haut, pour leurs tendances sur 30 jours (16 décembre 2026).
        _hud.TopBar.Trends.Record(_view);
        ShowRoadChanges();
        // La fin du mois et de l'année (Main.Review.cs) : le bilan de l'année met le jeu en pause.
        ReviewPeriods();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_started)
            return;
        // Le bouton « précédent » de la souris : retour à la page précédente des menus (21 décembre 2026).
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Xbutton1 })
        {
            _hud.Menu.GoBack();
            return;
        }
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.Keycode)
        {
            case Key.Space: _paused = !_paused; break;
            case Key.Key1: _speedIndex = 0; break;
            case Key.Key2: _speedIndex = 1; break;
            case Key.Key3: _speedIndex = 2; break;
            case Key.Key4: _speedIndex = 3; break;
            case Key.C: _hud.Menu.ShowCommuneCreation(); break;
            case Key.Escape when _hud.Map.IsPlacing:
                _hud.Map.CancelPlacement();
                _hud.ShowMessage("Placement annulé.");
                break;
            case Key.Escape: _hud.Menu.Close(); break;
            // Les calques de la carte (ancien menu Carte, 21 décembre 2026), puis les touches des domaines et Tab.
            case Key.M: _hud.ToggleMapLayers(); break;
            case Key.Backspace: _hud.Menu.GoBack(); break;
            default: _hud.Menu.HandleShortcut(key.Keycode, key.ShiftPressed); break;
        }
    }

    /// <summary>
    /// Après un bilan des routes (1er du mois, 1er janvier), ce qui a changé va au journal. La simulation
    /// remplace sa liste à chaque bilan : une autre liste, non vide, est un nouveau bilan à montrer.
    /// </summary>
    private void ShowRoadChanges()
    {
        var changes = _view.RoadChanges;
        if (ReferenceEquals(changes, _lastRoadChanges))
            return;
        _lastRoadChanges = changes;
        if (changes.Count > 0)
            Note(MessageCategory.Roads, RoadText.Message(_view, changes), open: () => _hud.Menu.OpenTab(MainMenu.EconomyMenu, "Transport"));
    }

    /// <summary>
    /// La fenêtre de fondation est remplie : le menu se ferme et la carte passe en mode pose. Un clic sur un emplacement
    /// permis fonde la commune ; le résultat s'affiche en notification.
    /// </summary>
    private void ChooseCommuneSite(string name, System.Collections.Generic.IReadOnlyList<FoundingPartner> partners, Orientation pole)
    {
        _hud.Menu.Close();
        _hud.Map.BeginPlacement(new Demos.Game.Map.MapCanvas.PlacementRequest(
            $"camp de base de {name}, à {Demos.Domain.Map.MapScale.Format(Balance.Current.CommuneMinDistance)} au moins des autres communes",
            [],
            // La carte se centre sur la première commune associée, sinon sur la première commune.
            partners.FirstOrDefault()?.CommuneId ?? _view.Communes().First().Id,
            0,
            _desk.CommuneSiteProblem,
            // Avant de fonder : le jeu prévient si fonder trahit La Promesse (« aucune nouvelle terre »), sans l'interdire.
            position => PromiseWarning.Check(this, _view.PromiseBreachesOfFounding(), "Fonder", "fonder une commune", () =>
            {
                var answer = _desk.FoundCommune(name, partners, pole, position);
                if (answer.Id is { } communeId)
                    _hud.Map.AddCommune(communeId, name.Trim(),
                        new Demos.Domain.Map.MapCoordinates((int)(position.X / 16.6), (int)(position.Y / 16.0)));
                _hud.ShowMessage(answer.Message);
            }),
            Balance.Current.CommuneMinDistance));
    }
}
