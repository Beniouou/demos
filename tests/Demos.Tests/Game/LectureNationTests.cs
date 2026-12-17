using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Demos.Game;
using Orientation = Demos.Domain.Politics.Orientation;

namespace Demos.Tests.Game;

/// <summary>
/// La fin de l'étape 1 de la « Lecture de la nation » (17 décembre 2026) : glossaire et ses liens, réglage des messages,
/// communes épinglées et comparatif des communes. Rien de la partie n'y change.
/// </summary>
public class LectureNationTests
{
    [Fact]
    public void Chaque_mot_voisin_du_glossaire_existe_et_les_identifiants_sont_uniques()
    {
        var ids = GlossaryText.Entries.Select(e => e.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
        foreach (var entry in GlossaryText.Entries)
            foreach (var other in entry.SeeAlso)
                Assert.True(GlossaryText.Find(other) is not null, $"{entry.Id} renvoie à {other}, absent du glossaire");
    }

    [Fact]
    public void Un_lien_du_glossaire_se_relit_et_garde_sa_bulle_sans_crochet()
    {
        var link = GlossaryText.Link("légitimité", "legitimite");

        Assert.StartsWith("[url=glossaire:legitimite]", link);
        Assert.Equal("legitimite", GlossaryText.IdOfLink("glossaire:legitimite"));
        Assert.Null(GlossaryText.IdOfLink("https://exemple"));
        var hint = link[(link.IndexOf("[hint=\"") + 7)..link.IndexOf("\"]")];
        Assert.DoesNotContain("[", hint);
        Assert.Equal("texte", GlossaryText.Link("texte", "inconnu"));
    }

    [Fact]
    public void La_definition_d_une_bulle_ordinaire_va_a_la_ligne()
    {
        var tooltip = GlossaryText.Tooltip("legitimite");

        Assert.All(tooltip.Split('\n'), line => Assert.True(line.Length <= GlossaryText.TooltipLine));
        Assert.Equal("", GlossaryText.Tooltip("inconnu"));
    }

    [Fact]
    public void Par_defaut_les_messages_vont_en_notification_sauf_les_routes()
    {
        var settings = new MessageSettings();
        var day = new System.DateOnly(1900, 3, 1);

        Assert.Equal((true, true), settings.Route(new JournalEntry(day, "Fin du mois", Category: MessageCategory.Reviews)));
        Assert.Equal((true, false), settings.Route(new JournalEntry(day, "Route finie", Category: MessageCategory.Roads)));
        // Le chantier lancé est déjà en notification par l'action du joueur : il ne va qu'au journal.
        Assert.Equal((true, false), settings.Route(new JournalEntry(day, "Chantier", Category: MessageCategory.Construction, AlreadyShown: true)));
    }

    [Fact]
    public void Le_joueur_regle_chaque_categorie()
    {
        var settings = new MessageSettings();
        var changes = 0;
        settings.Changed += () => changes++;
        var day = new System.DateOnly(1900, 3, 1);

        settings.Set(MessageCategory.Reviews, MessageChoice.JournalOnly);
        settings.Set(MessageCategory.Actions, MessageChoice.Nothing);
        settings.Set(MessageCategory.Actions, MessageChoice.Nothing);

        Assert.Equal(2, changes);
        Assert.Equal((true, false), settings.Route(new JournalEntry(day, "Fin du mois", Category: MessageCategory.Reviews)));
        Assert.Equal((false, false), settings.Route(new JournalEntry(day, "Posé", EventWeight.Action, Category: MessageCategory.Actions)));
        Assert.Equal((true, true), settings.Route(new JournalEntry(day, "Trahison", Category: MessageCategory.PromiseAndWork)));
    }

    private static CommuneView Commune(string id, double residents, int housing, double fund, long workers, double unemployed,
        double adhesion) =>
        new(id, id, residents, housing, 0, 0, 0, false, fund, 0.01, 10, 100,
            new Dictionary<string, double>(), new Dictionary<string, double>(), new Dictionary<string, double>(),
            [new SocialClassView("ouvriers", "Ouvriers", workers, 0, 0.9, 1, adhesion, 0, 0, Unemployed: unemployed)]);

    private static LegitimacyGainView Gain(Orientation pole, string communeId, double total) =>
        new(pole, "loi", "Loi", "ouvriers", "Ouvriers", communeId, 0, total);

    [Fact]
    public void Le_comparatif_lit_chaque_commune_et_son_pole_principal()
    {
        var pins = new CommunePins();
        var rows = CommuneComparison.Rows(
            [Commune("A", 100, 90, 50, 80, 8, 0.5), Commune("B", 200, 250, -5, 150, 0, 0.8)],
            pins,
            (id, now) => id == "A" ? 10 : null,
            [Gain(Orientation.All.ElementAt(0), "A", 3), Gain(Orientation.All.ElementAt(1), "A", 1), Gain(Orientation.All.ElementAt(0), null!, 5)]);

        var a = rows.Single(r => r.Id == "A");
        Assert.Equal(10, a.ResidentsChange);
        Assert.Equal(0.1, a.Unemployment, 6);
        Assert.Equal(-10, a.FreeHousing);
        Assert.Equal(0.5, a.Adhesion, 6);
        Assert.Equal(Orientation.All.ElementAt(0), a.MainPole);
        Assert.Equal(0.75, a.MainPoleShare, 6);
        Assert.Equal(0.1, a.StorageShare, 6);
        var b = rows.Single(r => r.Id == "B");
        Assert.Null(b.ResidentsChange);
        Assert.Null(b.MainPole);
    }

    [Fact]
    public void Les_communes_epinglees_restent_en_tete_quel_que_soit_le_tri()
    {
        var pins = new CommunePins();
        var communes = new[] { Commune("A", 100, 90, 50, 80, 8, 0.5), Commune("B", 200, 250, 5, 150, 0, 0.8), Commune("C", 300, 300, 1, 10, 0, 0.1) };
        pins.Toggle("A");

        var rows = CommuneComparison.Rows(communes, pins, (_, _) => null, []);
        var byResidents = CommuneComparison.Sort(rows, ComparisonColumn.Residents, descending: true);
        var byName = CommuneComparison.Sort(rows, ComparisonColumn.Name, descending: true);

        Assert.Equal(["A", "C", "B"], byResidents.Select(r => r.Id));
        Assert.Equal(["A", "C", "B"], byName.Select(r => r.Id));

        pins.Toggle("A");
        Assert.Empty(pins.Ids);
        Assert.Equal(["A", "B", "C"], CommuneComparison.Sort(CommuneComparison.Rows(communes, pins, (_, _) => null, []),
            ComparisonColumn.Residents, descending: false).Select(r => r.Id));
    }
}
