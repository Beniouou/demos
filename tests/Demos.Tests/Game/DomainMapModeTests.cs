using Demos.Game.Map;

namespace Demos.Tests.Game;

/// <summary>
/// Le mode de carte lié au domaine (décidé le 21 décembre 2026) : Politique → Légitimité, Société → Besoins, Économie →
/// Propriétaire ; la fermeture rend le mode d'avant ; un mode choisi à la main l'emporte jusqu'au retour à « Monde » ;
/// carte cachée, rien ne change.
/// </summary>
public class DomainMapModeTests
{
    [Theory]
    [InlineData("Politique", "Légitimité")]
    [InlineData("Société", "Besoins")]
    [InlineData("Économie", "Propriétaire")]
    [InlineData("Savoir", null)]
    [InlineData("Journal", null)]
    [InlineData("Aide", null)]
    [InlineData("Schéma de la nation", null)]
    public void Chaque_domaine_a_son_mode(string domain, string? mode)
    {
        Assert.Equal(mode, DomainMapMode.ModeOf(domain));
    }

    [Fact]
    public void Ouvrir_un_domaine_change_le_mode_et_le_fermer_rend_celui_d_avant()
    {
        var modes = new DomainMapMode();

        Assert.Equal("Légitimité", modes.DomainChanged("Politique", mapVisible: true));
        Assert.Equal("Propriétaire", modes.DomainChanged("Économie", mapVisible: true));
        Assert.Equal(DomainMapMode.World, modes.DomainChanged(null, mapVisible: true));
        Assert.Equal(DomainMapMode.World, modes.Current);
    }

    [Fact]
    public void Un_domaine_sans_mode_rend_le_mode_d_avant()
    {
        var modes = new DomainMapMode();

        modes.DomainChanged("Société", mapVisible: true);

        Assert.Equal(DomainMapMode.World, modes.DomainChanged("Savoir", mapVisible: true));
        Assert.Null(modes.DomainChanged(null, mapVisible: true));
    }

    [Fact]
    public void Un_mode_choisi_a_la_main_l_emporte_jusqu_au_retour_a_Monde()
    {
        var modes = new DomainMapMode();

        modes.ChooseByHand("Chômage");

        Assert.Null(modes.DomainChanged("Politique", mapVisible: true));
        Assert.Null(modes.DomainChanged(null, mapVisible: true));
        Assert.Equal("Chômage", modes.Current);

        modes.ChooseByHand(DomainMapMode.World);

        Assert.Equal("Besoins", modes.DomainChanged("Société", mapVisible: true));
    }

    [Fact]
    public void Un_choix_a_la_main_domaine_ouvert_n_est_pas_defait_a_la_fermeture()
    {
        var modes = new DomainMapMode();

        modes.DomainChanged("Politique", mapVisible: true);
        modes.ChooseByHand(DomainMapMode.World);

        Assert.Null(modes.DomainChanged(null, mapVisible: true));
        Assert.Equal(DomainMapMode.World, modes.Current);
    }

    [Fact]
    public void Carte_cachee_rien_ne_change()
    {
        var modes = new DomainMapMode();

        modes.DomainChanged("Politique", mapVisible: true);

        // Le Schéma de la nation, en plein écran, cache la carte : le mode reste ; à sa fermeture, le mode d'avant revient.
        Assert.Null(modes.DomainChanged("Schéma de la nation", mapVisible: false));
        Assert.Equal("Légitimité", modes.Current);
        Assert.Equal(DomainMapMode.World, modes.DomainChanged(null, mapVisible: true));
    }
}
