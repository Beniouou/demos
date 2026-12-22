using Demos.Application;
using Demos.Domain.Acts;
using Demos.Game;

namespace Demos.Tests.Game;

/// <summary>
/// Les deux derniers choix de l'inventaire des données (décidés le 22 décembre 2026, Socle « Données affichées, messages et
/// pages vides ») : le bilan du mois au journal seulement par défaut, et les pages vides grisées avec leur raison.
/// </summary>
public class MessagesAndEmptyPagesTests
{
    private static readonly System.DateOnly Day = new(1900, 3, 1);

    [Fact]
    public void Le_bilan_du_mois_va_au_journal_seulement_la_saison_et_l_annee_en_notification()
    {
        var settings = new MessageSettings();

        Assert.Equal(MessageChoice.JournalOnly, settings.Of(MessageCategory.MonthReview));
        Assert.Equal((true, false), settings.Route(new JournalEntry(Day, "Fin du mois", EventWeight.Important, Category: MessageCategory.MonthReview)));
        Assert.Equal((true, true), settings.Route(new JournalEntry(Day, "Printemps", Category: MessageCategory.Reviews)));
        Assert.Equal((true, true), settings.Route(new JournalEntry(Day, "Bilan de l'an 1900", EventWeight.Important, Category: MessageCategory.Reviews)));
    }

    [Fact]
    public void Le_joueur_remet_le_bilan_du_mois_en_notification()
    {
        var settings = new MessageSettings();

        settings.Set(MessageCategory.MonthReview, MessageChoice.NotifyAndJournal);

        Assert.Equal((true, true), settings.Route(new JournalEntry(Day, "Fin du mois", EventWeight.Important, Category: MessageCategory.MonthReview)));
        Assert.Equal("Bilan du mois", MessageSettings.Name(MessageCategory.MonthReview));
    }

    [Fact]
    public void La_Promesse_est_grisee_sans_Promesse_et_s_ouvre_avec()
    {
        var content = GameData.Content();
        var simulation = PrototypeScenario.Create(content);
        var view = new GameView(simulation);

        Assert.NotNull(PageAvailability.Promise(view));

        var promise = content.LoadPromises().Single(p => p.Id == "eg-co");
        var engagements = content.LoadEngagements();
        Assert.Null(simulation.ChoosePromise(promise, [engagements.Single(e => e.Id == "eg-logement"), engagements.Single(e => e.Id == "co-vente")]));

        Assert.Null(PageAvailability.Promise(view));
    }

    [Fact]
    public void Le_chantier_du_Grand_OEuvre_est_grise_avant_l_acte_III()
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        var view = new GameView(simulation);

        Assert.True(view.CurrentAct < Act.GreatWork);
        Assert.NotNull(PageAvailability.GreatWork(view));
        Assert.NotNull(PageAvailability.GreatWork(Act.Research));

        simulation.World.Acts.Act = Act.GreatWork;

        Assert.Null(PageAvailability.GreatWork(view));
    }
}
