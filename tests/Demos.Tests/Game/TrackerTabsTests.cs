using Demos.Game;

namespace Demos.Tests.Game;

/// <summary>
/// Les onglets Alertes et Suivi du coin de la carte (décidé le 17 décembre 2026) : l'onglet Alertes n'existe que s'il y a
/// des alertes, un clic sur l'onglet montré replie, une nouvelle alerte ne vole pas l'onglet choisi par le joueur.
/// </summary>
public class TrackerTabsTests
{
    [Fact]
    public void Sans_alerte_il_n_y_a_que_le_suivi()
    {
        var tabs = new TrackerTabs();

        tabs.SetAlerts(0);
        tabs.Click(TrackerTab.Alerts);

        Assert.False(tabs.AlertsShown);
        Assert.Equal(TrackerTab.Tracked, tabs.Current);
        Assert.True(tabs.Expanded);
    }

    [Fact]
    public void Les_premieres_alertes_s_ouvrent_tant_que_le_joueur_n_a_rien_choisi()
    {
        var tabs = new TrackerTabs();

        tabs.SetAlerts(3);

        Assert.True(tabs.AlertsShown);
        Assert.Equal(TrackerTab.Alerts, tabs.Current);
    }

    [Fact]
    public void Quand_la_derniere_alerte_disparait_l_onglet_part_et_le_suivi_revient()
    {
        var tabs = new TrackerTabs();
        tabs.SetAlerts(2);

        tabs.SetAlerts(0);

        Assert.False(tabs.AlertsShown);
        Assert.Equal(TrackerTab.Tracked, tabs.Current);
    }

    [Fact]
    public void Une_nouvelle_alerte_ne_quitte_pas_le_suivi_choisi_par_le_joueur()
    {
        var tabs = new TrackerTabs();
        tabs.SetAlerts(1);
        tabs.Click(TrackerTab.Tracked);
        tabs.SetAlerts(0);

        tabs.SetAlerts(4);

        Assert.True(tabs.AlertsShown);
        Assert.Equal(TrackerTab.Tracked, tabs.Current);
    }

    [Fact]
    public void Un_clic_sur_l_onglet_montre_replie_et_un_clic_sur_l_autre_deplie_sur_lui()
    {
        var tabs = new TrackerTabs();
        tabs.SetAlerts(1);

        tabs.Click(TrackerTab.Alerts);
        Assert.False(tabs.Expanded);

        tabs.Click(TrackerTab.Tracked);
        Assert.True(tabs.Expanded);
        Assert.Equal(TrackerTab.Tracked, tabs.Current);
    }

    [Fact]
    public void La_fleche_replie_et_deplie_sans_changer_d_onglet()
    {
        var tabs = new TrackerTabs();
        tabs.SetAlerts(1);

        tabs.ToggleFold();
        Assert.False(tabs.Expanded);
        tabs.ToggleFold();

        Assert.True(tabs.Expanded);
        Assert.Equal(TrackerTab.Alerts, tabs.Current);
    }
}
