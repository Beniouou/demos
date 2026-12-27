using Demos.Application;
using Demos.Domain.Politics;
using Demos.Game;
using Demos.Tests.Application;

namespace Demos.Tests.Game;

/// <summary>Les textes des lois sur l'énergie (27 décembre 2026) : trois positions, eau gratuite en %, alerte avant le vote, fiches.</summary>
public class EnergyLawTextTests
{
    private static readonly IReadOnlyList<BrickDefinition> Bricks = new GameView(PrototypeScenario.Create(GameData.Content())).LawBricks();

    private static BrickDefinition Brick(string id) => Bricks.Single(b => b.Id == id);

    private static FuelImpact Wood(double now, double after, double output, double backup = 0, double? uncoveredNow = null) =>
        new("c", "Port-Neuf", "bois", "Bois", now, after, output, Math.Max(0, after - output), backup, uncoveredNow ?? Math.Max(0, now - output));

    private static EnergyLawImpact Impact(params FuelImpact[] fuels) => new(fuels, 0, false);

    [Fact]
    public void Une_brique_a_trois_positions_nomme_chacune()
    {
        var positions = EnergyLawText.Positions(Brick("chauffage-charbon"));

        Assert.Equal([("interdit", 0), ("à éviter", 0.5), ("autorisé", 1)], positions);
        // Une autorisation ordinaire n'a que deux valeurs.
        Assert.Equal("autorisé", EnergyLawText.Value(Brick("logements-servis-d-abord"), 1));
    }

    [Fact]
    public void L_eau_gratuite_s_ecrit_en_pourcentage_et_les_autres_parametres_en_chiffres()
    {
        Assert.Equal("50 %", EnergyLawText.Value(Brick("eau-gratuite"), 0.5));
        Assert.Equal("1", EnergyLawText.Value(Brick("loyer-maximum"), 1));
    }

    [Fact]
    public void Un_manque_que_la_loi_aggrave_alerte()
    {
        var warning = Assert.Single(EnergyLawText.Warnings(Impact(Wood(now: 50, after: 400, output: 100))));

        Assert.StartsWith("Il manquerait 300 bois par jour à Port-Neuf", warning);
    }

    [Fact]
    public void Un_manque_que_la_loi_n_aggrave_pas_n_alerte_pas() =>
        Assert.Empty(EnergyLawText.Warnings(Impact(Wood(now: 400, after: 300, output: 100))));

    [Fact]
    public void Perdre_le_secours_alerte_meme_si_le_besoin_ne_change_pas() =>
        Assert.StartsWith("Il manquerait 154 bois par jour", Assert.Single(EnergyLawText.Warnings(Impact(Wood(now: 214, after: 214, output: 60, uncoveredNow: 60)))));

    [Fact]
    public void Une_loi_sur_l_eau_ne_reprend_pas_l_alerte_d_une_loi_deja_votee()
    {
        var impact = new EnergyLawImpact([Wood(50, 400, 100)], 300, true);
        var water = new BrickView("eau-gratuite", "Eau gratuite", LawSubject.Everyone, 1, 0, 1, false, []);

        Assert.Empty(EnergyLawText.Warnings(EnergyLawText.Own(impact, LawChangeKind.Enact, [water], Bricks)));
        Assert.Equal(300, EnergyLawText.Own(impact, LawChangeKind.Enact, [water], Bricks).FreeWaterMonthlyCost);
        Assert.Equal(impact, EnergyLawText.Own(impact, LawChangeKind.Amend, [water], Bricks));
    }

    [Fact]
    public void Un_manque_deja_la_que_le_secours_empeche_de_grandir_n_alerte_pas() =>
        Assert.Empty(EnergyLawText.Warnings(Impact(Wood(now: 120, after: 214, output: 60, backup: 94))));

    [Fact]
    public void Le_secours_retire_l_alerte_mais_se_dit()
    {
        var covered = Impact(Wood(now: 50, after: 400, output: 100, backup: 300));

        Assert.Empty(EnergyLawText.Warnings(covered));
        Assert.Contains(EnergyLawText.Notes(covered, bansFuel: false), n => n.Contains("secours pour 300 par jour"));
        Assert.StartsWith("Il manquerait 100 bois", Assert.Single(EnergyLawText.Warnings(Impact(Wood(50, 400, 100, backup: 200)))));
    }

    [Fact]
    public void Une_interdiction_sans_manque_dit_que_rien_n_est_garanti()
    {
        var enough = Impact(Wood(now: 50, after: 90, output: 100));

        Assert.Contains(EnergyLawText.Notes(enough, bansFuel: true), n => n.Contains("ne garantit rien"));
        Assert.DoesNotContain(EnergyLawText.Notes(enough, bansFuel: false), n => n.Contains("ne garantit rien"));
    }

    [Fact]
    public void Sans_combustible_permis_le_vote_impossible_est_annonce() =>
        Assert.Equal(EnergyLawText.NoFuelLeft, EnergyLawText.Warnings(new EnergyLawImpact([], 0, true))[0]);

    [Fact]
    public void Les_fiches_nomment_la_loi_qui_s_applique()
    {
        var rules = new EnergyRulesView("bois", "charbon", "Air pur", null, null, 0, "Port-Neuf", 0.5, "Eau pour tous", "Foyers d'abord");

        Assert.Equal("Charbon : interdit par la loi « Air pur ».", EnergyLawText.Heating(rules));
        Assert.Equal(["Eau gratuite : Port-Neuf paie 50 % de l'eau qu'il achète (loi « Eau pour tous »)",
            "Énergie rare : servi avant les autres bâtiments (loi « Foyers d'abord »)"], EnergyLawText.BuildingLines(rules));
        Assert.Contains("Hier, il a fourni 30 % du chauffage", EnergyLawText.Heating(rules with { BannedFuel = null, AvoidedFuel = "charbon", AvoidedFuelLaw = "Le bois plutôt", BackupShare = 0.3 }));
        Assert.Empty(EnergyLawText.Heating(new EnergyRulesView("bois", null, null, null, null, 0, null, 0, null, null)));
    }
}
