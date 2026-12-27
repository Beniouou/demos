using System.Linq;
using Demos.Application;

namespace Demos.Game;

/// <summary>
/// Le retour au joueur (décidé le 16 décembre 2026, Socle « Retour au joueur ») : les événements vont au journal (et en
/// notification pour les importants), un chantier lancé y est noté, la fin du mois donne une notification sans pause et
/// la fin de l'année met le jeu en pause sur la fenêtre « Bilan de l'an N ». Aucune règle du jeu ici.
/// </summary>
public partial class Main
{
    private YearReviewDialog? _yearReview;
    private bool _periodsStarted;

    /// <summary>
    /// Un événement de la partie, daté d'aujourd'hui, et sa catégorie : le réglage des messages (Journal → Réglage des messages, 17 décembre
    /// 2026) dit s'il va au journal et en notification.
    /// </summary>
    private void Note(MessageCategory category, string text, EventWeight weight = EventWeight.Normal, System.Action? open = null,
        bool alreadyShown = false, bool journalOnly = false) =>
        _events.Add(new JournalEntry(_view.Today, text, weight, open, category, alreadyShown, journalOnly));

    // Le dernier blocage d'un organisme donné en notification : une seule par organisme et par jour, les autres au journal.
    private (string OrganizationId, System.DateOnly Date)? _lastOrganizationAlert;

    /// <summary>Une décision d'un organisme (27 décembre 2026) : au journal ; en notification s'il est bloqué ou n'a pas de cadre.</summary>
    private void NoteOrganization(OrganizationDecision decision)
    {
        var id = decision.OrganizationId;
        var alert = OrganizationText.IsAlert(decision.Kind);
        var notify = alert && _lastOrganizationAlert != (id, decision.Date);
        if (notify)
            _lastOrganizationAlert = (id, decision.Date);
        Note(MessageCategory.Organizations, OrganizationText.Event(_view.NameOf(id), decision),
            alert ? EventWeight.Important : EventWeight.Normal, () => _hud.Menu.ShowOrganization(id), journalOnly: !notify);
    }

    /// <summary>Ouvre un bâtiment (Économie → Unités de production), centre la carte sur lui et le fait pulser.</summary>
    private void ShowBuilding(string buildingId)
    {
        _hud.Menu.ShowBuilding(buildingId);
        _hud.Map.CenterOnStructure(buildingId);
        _hud.Map.Pulse(buildingId);
    }

    /// <summary>
    /// Les chantiers apparus depuis l'image d'avant (menu Construire, carte, fondation, préfecture…) : un message au
    /// journal (le résultat de l'action, avec les matériaux, est déjà en notification).
    /// </summary>
    private void NoteNewConstructionSites()
    {
        var sites = _view.ConstructionSites();
        if (sites.Count == 0 && _knownSites.Count == 0)
            return;
        foreach (var site in sites.Where(s => !_knownSites.Contains(s.BuildingId)))
        {
            var communeId = site.CommuneId;
            var id = site.BuildingId;
            Note(MessageCategory.Construction, ReviewText.ConstructionStarted(site.Name, communeId is null ? null : _view.NameOf(communeId), site.DaysLeft),
                open: () =>
                {
                    if (communeId is not null)
                        _hud.Menu.ShowCommune(communeId);
                    _hud.Map.CenterOnStructure(id);
                    _hud.Map.Pulse(id);
                }, alreadyShown: true);
        }
        _knownSites = sites.Select(s => s.BuildingId).ToHashSet();
    }

    /// <summary>
    /// Après chaque journée jouée : un mois fini donne sa notification (trésor, caisse de la commune choisie, habitants) ;
    /// une année finie, son bilan, avec pause et fenêtre.
    /// </summary>
    private void ReviewPeriods()
    {
        var today = _view.Today;
        // Avant la première journée, la partie n'a encore ni emplois pourvus ni adhésion calculée : les relevés de départ
        // se reprennent une fois la première journée jouée (si elle reste dans le même mois).
        if (!_periodsStarted)
        {
            _periodsStarted = true;
            if (today.Month == _monthStart.Date.Month && today.Year == _monthStart.Date.Year)
            {
                _monthStart = PeriodSnapshot.Take(_view);
                _yearStart = _monthStart;
            }
        }

        if (today.Month != _monthStart.Date.Month || today.Year != _monthStart.Date.Year)
        {
            var now = PeriodSnapshot.Take(_view);
            var communeId = FocusedCommuneId();
            Note(MessageCategory.MonthReview, ReviewText.MonthEnded(_monthStart, now, communeId, communeId is null ? null : _view.NameOf(communeId)),
                EventWeight.Important, () => _hud.Menu.OpenTab(MainMenu.EconomyMenu, "Budget"));
            _monthStart = now;
        }

        if (!_yearEnded)
            return;
        _yearEnded = false;
        var start = _yearStart;
        var end = _monthStart.Date == today ? _monthStart : PeriodSnapshot.Take(_view);
        _yearStart = end;
        Note(MessageCategory.Reviews, EventText.YearEnded(_view, start.Date.Year, start.Treasury, start.Residents), EventWeight.Important,
            () => YearReview().ShowReview(start, end));
        // Le bilan de l'année met le jeu en pause (décidé le 16 décembre 2026), comme les lois qui entrent en vigueur.
        _paused = true;
        _pendingDays = 0;
        YearReview().ShowReview(start, end);
    }

    /// <summary>La commune du menu Communes, sinon la première (comme la caisse de la barre du haut).</summary>
    private string? FocusedCommuneId()
    {
        var communes = _view.CommuneNames();
        return communes.Any(c => c.Id == _hud.Menu.Focus.Id) ? _hud.Menu.Focus.Id : communes.FirstOrDefault().Id;
    }

    private YearReviewDialog YearReview()
    {
        if (_yearReview is not null)
            return _yearReview;
        _yearReview = new YearReviewDialog();
        _yearReview.Init(
            () => _hud.Menu.OpenTab(MainMenu.EconomyMenu, "Budget"),
            () => _hud.Menu.OpenTab(MainMenu.SocietyMenu, "Évolution"),
            () => _hud.Menu.OpenTab(MainMenu.PoliticsMenu, MainMenu.NationLegitimacyPage),
            () => _hud.Menu.OpenTab(MainMenu.PoliticsMenu, "La Promesse"));
        AddChild(_yearReview);
        return _yearReview;
    }
}
