using Demos.Application;
using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Tests.Application;

/// <summary>
/// Les lois du domaine « Énergie » (décidé le 27 décembre 2026) : combustible interdit, eau gratuite, logements servis d'abord.
/// Elles s'imposent aux bâtiments comme aux organismes.
/// </summary>
public class EnergyLawTests
{
    private const string Capital = PrototypeScenario.FirstCommuneId;
    private static readonly string Coal = Bricks.HeatingWith("charbon");
    private static readonly string Wood = Bricks.HeatingWith("bois");

    private static Simulation Start(params Law[] laws)
    {
        var simulation = PrototypeScenario.Create(GameData.Content());
        simulation.World.CommuneFundOf(Capital).Deposit(1_000_000);
        foreach (var pole in Orientation.All)
            simulation.World.Legitimacy.Add(pole, 100_000);
        foreach (var law in laws)
            Assert.True(simulation.EnactAtStart(law));
        return simulation;
    }

    private static Law Of(string brick, double value, LawSubject? subject = null, string level = Capital, bool locked = false) =>
        new($"loi-{brick}-{level}", $"Loi {brick}", "energie", level, [new BrickSetting(brick, subject ?? LawSubject.Everyone, value, locked)]);

    private static string Draft(Simulation simulation, Law law)
    {
        var id = simulation.DraftBlank(law.Name, law.Domain, law.StructureId)!;
        Assert.True(simulation.UpdateDraft(id, law));
        return id;
    }

    private static Organization Organize(Simulation simulation, OrganizationSettings settings)
    {
        var (organization, problem) = simulation.TryCreateOrganization(OrganizationDomain.Energy, Capital, "Énergie", ["puits", "mine", "camp-forestier"], settings);
        Assert.Null(problem);
        return organization!;
    }

    private static void AdvanceToNextMonth(Simulation simulation)
    {
        var month = simulation.Clock.Today.Month;
        while (simulation.Clock.Today.Month == month)
            simulation.AdvanceDay();
    }

    private static IEnumerable<Structure> Heated(World world) =>
        world.Structures.Values.Where(b => b.Kind == StructureKind.Building && world.TierOf(b) == 1 && Energy.UnitsOf(b) > 0);

    [Fact]
    public void Un_combustible_interdit_laisse_la_place_a_l_autre_et_revient_une_fois_la_loi_abrogee()
    {
        var simulation = Start(Of(Coal, 0));
        var world = simulation.World;

        simulation.AdvanceDay();

        Assert.All(Heated(world), b => Assert.Equal("bois", Energy.FuelOf(b)));
        Assert.Contains(Heated(world), b => b.HeatingProductId == "charbon");

        Assert.Equal(LawVoteOutcome.Voted, simulation.TryVote(simulation.DraftRepeal(world.Laws[^1].Id)!));
        AdvanceToNextMonth(simulation);
        simulation.AdvanceDay();

        Assert.All(Heated(world), b => Assert.Equal(b.HeatingProductId ?? Energy.DefaultHeating, Energy.FuelOf(b)));
    }

    [Fact]
    public void Une_interdiction_ne_touche_que_son_sujet()
    {
        var simulation = Start(Of(Coal, 0, new LawSubject(SubjectKind.Ownership, "Public")));

        simulation.AdvanceDay();

        Assert.All(Heated(simulation.World), b => Assert.Equal(b.Ownership == Ownership.Public ? "charbon" : null, b.Rules.BannedFuel));
    }

    [Fact]
    public void A_eviter_coute_la_moitie_d_une_interdiction_et_durcir_coute_la_difference()
    {
        double CostOf(Simulation s, string draft) => s.CostOf(draft).Values.Sum();
        var simulation = Start();
        var ban = CostOf(simulation, Draft(simulation, Of(Coal, 0)));
        Assert.Equal(ban / 2, CostOf(simulation, Draft(simulation, Of(Coal, 0.5))), 6);

        var softened = Start(Of(Coal, 0.5));
        var law = softened.World.Laws[^1];
        var amendment = softened.DraftAmendment(law.Id)!;
        softened.UpdateDraft(amendment, law with { Bricks = [law.Bricks[0] with { Value = 0 }] });
        Assert.Equal(ban / 2, CostOf(softened, amendment), 6);
        // Trois positions, rien entre elles.
        Assert.Equal(LawVoteOutcome.Invalid, simulation.TryVote(Draft(simulation, Of(Coal, 0.4))));
    }

    [Fact]
    public void Un_combustible_a_eviter_ne_sert_que_quand_l_autre_manque()
    {
        var building = new Structure("maison", "Maison", StructureKind.Building, "commune", Ownership.Private, HousingPlaces: 100,
            HeatingProductId: "charbon", Laws: new AppliedLaws(AvoidedFuel: "charbon"));
        var structures = new Dictionary<string, Structure>
        {
            ["commune"] = new("commune", "Commune", StructureKind.PoliticalEntity, null),
            ["maison"] = building,
        };
        var products = Start().World.Products;
        (double Wood, double Coal, double Backup, double Share) Run(double wood, double coal)
        {
            var market = new Market(products);
            market.Offer("eau", 1000, "vendeur");
            market.Offer("bois", wood, "vendeur");
            market.Offer("charbon", coal, "vendeur");
            var client = new Treasury();
            client.Deposit(1000);
            var backup = 0.0;
            var shares = Energy.RunDaily(structures, _ => 1, Demos.Domain.Shared.Season.Spring, _ => market, new Treasury(), null, _ => client,
                new Dictionary<string, Demos.Domain.Population.SocialClass>(), backupUsed: (_, share) => backup = share);
            return (wood - market.QuantityOf("bois"), coal - market.QuantityOf("charbon"), backup, shares["maison"]);
        }

        var need = 100 * Energy.HeatingPerUnit;
        var (plenty, some, none) = (Run(100, 100), Run(need / 4, 100), Run(0, 0));

        Assert.Equal((need, 0, 0), (plenty.Wood, plenty.Coal, plenty.Backup));
        Assert.Equal(need / 4, some.Wood, 6);
        Assert.Equal(need * 3 / 4, some.Coal, 6);
        Assert.Equal(0.75, some.Backup, 6);
        Assert.Equal(1, some.Share, 6);
        Assert.Equal(0, none.Share, 6);
    }

    [Fact]
    public void Une_interdiction_l_emporte_sur_une_preference_et_tout_eviter_ne_change_rien()
    {
        AppliedLaws RulesWith(double coal, double wood)
        {
            var simulation = Start(Of(Coal, coal), Of(Wood, wood));
            simulation.AdvanceDay();
            return simulation.World.Structures["logements-prives"].Rules;
        }

        Assert.Equal(("bois", null), (RulesWith(0.5, 0).BannedFuel, RulesWith(0.5, 0).AvoidedFuel));
        Assert.Equal((null, null), (RulesWith(0.5, 0.5).BannedFuel, RulesWith(0.5, 0.5).AvoidedFuel));
    }

    [Fact]
    public void Une_preference_annonce_que_le_charbon_couvre_le_manque_de_bois()
    {
        var simulation = Start();
        for (var day = 0; day < 5; day++)
            simulation.AdvanceDay();

        FuelImpact WoodWith(double value) => simulation.EnergyImpactOf(Draft(simulation, Of(Coal, value))).Fuels.Single(f => f.ProductId == "bois");

        Assert.Equal(0, WoodWith(0).CoveredByBackup, 6);
        Assert.True(WoodWith(0.5).CoveredByBackup > 0);
        Assert.Equal(WoodWith(0).Missing, WoodWith(0.5).Missing, 6);
    }

    [Fact]
    public void Un_organisme_garde_le_charbon_en_secours_et_le_note()
    {
        var simulation = Start(Of(Coal, 0.5));
        var organization = Organize(simulation, new OrganizationSettings(OrganizationObjective.Security, 60_000));

        for (var month = 0; month < 6; month++)
            AdvanceToNextMonth(simulation);

        Assert.True(simulation.World.Structures["mine"].Jobs > 0);
        Assert.Contains(organization.Decisions, d => d.Kind == OrganizationDecisionKind.Fuel && d.Text.Contains("à éviter d'après la loi"));
        Assert.All(Heated(simulation.World).Where(b => b.HousingPlaces > 0), b => Assert.True(simulation.World.EnergyShareOf(b) > 0.95));
    }

    [Fact]
    public void L_eau_gratuite_peut_ne_payer_qu_une_part()
    {
        double Paid(double share)
        {
            var simulation = Start(Of(Bricks.FreeWater, share));
            simulation.AdvanceDay();
            return simulation.World.FreeWaterPaid.GetValueOrDefault(Capital);
        }

        var whole = Paid(1);
        Assert.Equal(whole / 4, Paid(0.25), 6);
        Assert.Equal(0, Paid(0), 6);
    }

    [Fact]
    public void Interdire_les_deux_combustibles_a_un_meme_batiment_est_refuse()
    {
        var simulation = Start(Of(Coal, 0));
        var world = simulation.World;
        var draft = Draft(simulation, Of(Wood, 0, new LawSubject(SubjectKind.Ownership, "Public"), world.Structures.Values.Single(s => s.IsNational).Id));

        Assert.True(simulation.EnergyImpactOf(draft).NoFuelLeft);
        Assert.Equal(LawVoteOutcome.NoFuelLeft, simulation.TryVote(draft));
        Assert.False(simulation.EnactAtStart(Of(Wood, 0)));
    }

    [Fact]
    public void Deux_votes_du_meme_mois_ne_peuvent_pas_interdire_les_deux_combustibles()
    {
        var simulation = Start();

        Assert.Equal(LawVoteOutcome.Voted, simulation.TryVote(Draft(simulation, Of(Coal, 0))));
        Assert.Equal(LawVoteOutcome.NoFuelLeft, simulation.TryVote(Draft(simulation, Of(Wood, 0))));
        // Même sur une partie des bâtiments seulement.
        Assert.Equal(LawVoteOutcome.NoFuelLeft, simulation.TryVote(Draft(simulation, Of(Wood, 0, new LawSubject(SubjectKind.Ownership, "Private")))));
    }

    [Fact]
    public void Des_interdictions_sur_des_batiments_differents_sont_permises()
    {
        var simulation = Start(Of(Coal, 0, new LawSubject(SubjectKind.Ownership, "Public")));

        Assert.Equal(LawVoteOutcome.Voted, simulation.TryVote(Draft(simulation, Of(Wood, 0, new LawSubject(SubjectKind.Ownership, "Private")))));
    }

    [Fact]
    public void Avant_le_vote_le_jeu_estime_le_bois_qui_manquera()
    {
        var simulation = Start();
        for (var day = 0; day < 5; day++)
            simulation.AdvanceDay();

        var impact = new GameView(simulation).EnergyImpactOf(Draft(simulation, Of(Coal, 0)));

        var wood = impact.Fuels.Single(f => f.ProductId == "bois");
        var coal = impact.Fuels.Single(f => f.ProductId == "charbon");
        Assert.True(wood.NeedAfter > wood.NeedNow);
        Assert.True(coal.NeedAfter < coal.NeedNow);
        Assert.Equal(Math.Max(0, wood.NeedAfter - wood.MaxOutput), wood.Missing, 6);
        Assert.False(impact.NoFuelLeft);
        Assert.Equal(0, impact.FreeWaterMonthlyCost, 6);
    }

    [Fact]
    public void Interdire_un_combustible_deja_a_eviter_annonce_la_perte_du_secours()
    {
        var simulation = Start(Of(Coal, 0.5));
        for (var day = 0; day < 5; day++)
            simulation.AdvanceDay();
        var draft = simulation.DraftAmendment(simulation.World.Laws.Single(l => l.Bricks.Any(b => b.Brick == Coal)).Id)!;
        var law = simulation.World.LawCommission.DraftOf(draft)!.Law;
        Assert.True(simulation.UpdateDraft(draft, law with { Bricks = [law.Bricks[0] with { Value = 0 }] }));

        // Le besoin de bois ne change pas, mais le charbon ne couvre plus ce qui en manque.
        var wood = simulation.EnergyImpactOf(draft).Fuels.Single(f => f.ProductId == "bois");

        Assert.Equal(wood.NeedNow, wood.NeedAfter, 6);
        Assert.True(wood.Missing > 0.5);
        Assert.Equal(0, wood.CoveredByBackup, 6);
        Assert.True(wood.Missing > wood.UncoveredNow + 0.5);
    }

    [Fact]
    public void L_eau_gratuite_est_payee_par_la_commune_qui_la_vote()
    {
        var (without, with) = (Start(), Start(Of(Bricks.FreeWater, 1)));
        without.AdvanceDay();
        with.AdvanceDay();

        Assert.Empty(without.World.FreeWaterPaid);
        var paid = with.World.FreeWaterPaid[Capital];
        Assert.True(paid > 0);
        // Annoncé avant le vote, au quart près.
        Assert.Equal(paid * 30, with.EnergyImpactOf(Draft(with, Of(Bricks.FreeWater, 0))).FreeWaterMonthlyCost * -1, paid * 30 * 0.25);
    }

    [Fact]
    public void L_eau_gratuite_de_l_etat_sort_du_tresor()
    {
        var national = Start().World.Structures.Values.Single(s => s.IsNational).Id;
        var simulation = Start(Of(Bricks.FreeWater, 1, level: national));

        simulation.AdvanceDay();

        var paid = simulation.World.FreeWaterPaid[national];
        Assert.True(paid > 0);
        Assert.Equal(paid, simulation.World.Treasury.Ledger.Totals()[TreasuryFlow.FreeWater].Out, 6);
    }

    [Fact]
    public void Une_caisse_vide_laisse_les_clients_payer_leur_eau()
    {
        var structures = new Dictionary<string, Structure>
        {
            ["commune"] = new("commune", "Commune", StructureKind.PoliticalEntity, null),
            ["maison"] = new("maison", "Maison", StructureKind.Building, "commune", Ownership.Private, HousingPlaces: 100,
                Laws: new AppliedLaws(FreeWaterPayerId: "commune", FreeWaterShare: 1)),
        };
        var products = Start().World.Products;
        (double Commune, double Client, double Share) Run(double communeMoney)
        {
            var market = new Market(products);
            market.Offer("eau", 1000, "vendeur");
            market.Offer("bois", 1000, "vendeur");
            var (commune, client) = (new Treasury(), new Treasury());
            commune.Deposit(communeMoney);
            client.Deposit(1000);
            var shares = Energy.RunDaily(structures, _ => 1, Demos.Domain.Shared.Season.Spring, _ => market, new Treasury(), null, _ => client,
                new Dictionary<string, Demos.Domain.Population.SocialClass>(), lawFundOf: _ => commune);
            return (communeMoney - commune.Balance, 1000 - client.Balance, shares["maison"]);
        }

        var (rich, empty) = (Run(1000), Run(0));
        var half = Run(rich.Commune / 2);

        Assert.True(rich.Commune > 0);
        Assert.Equal(rich.Commune / 2, half.Commune, 6);
        Assert.Equal(0, empty.Commune, 6);
        // Le total ne change pas : ce que la commune ne paie pas, le client le paie, et il a toujours son eau.
        Assert.Equal(empty.Client, rich.Commune + rich.Client, 6);
        Assert.Equal(empty.Client, half.Commune + half.Client, 6);
        Assert.All(new[] { rich, half, empty }, r => Assert.Equal(1, r.Share, 6));
    }

    [Fact]
    public void Quand_l_eau_manque_les_logements_passent_d_abord()
    {
        double HousingShare(params Law[] laws)
        {
            var simulation = Start(laws);
            var world = simulation.World;
            simulation.UpdateBuilding(world.Structures["puits"] with { Jobs = 6, JobsSetByPlayer = true });
            for (var day = 0; day < 5; day++)
                simulation.AdvanceDay();
            var housing = Heated(world).Where(b => b.HousingPlaces > 0).ToList();
            return housing.Sum(b => world.EnergyShareOf(b) * b.HousingPlaces) / housing.Sum(b => b.HousingPlaces);
        }

        Assert.True(HousingShare(Of(Bricks.HousingFirst, 1)) > HousingShare() + 0.05);
    }

    [Fact]
    public void Un_organisme_suit_l_interdiction_et_cite_la_loi()
    {
        var simulation = Start(Of(Coal, 0));
        var organization = Organize(simulation, new OrganizationSettings(OrganizationObjective.Cost, 60_000, ChoosesFuels: true));

        AdvanceToNextMonth(simulation);
        AdvanceToNextMonth(simulation);

        Assert.All(Heated(simulation.World), b => Assert.Equal("bois", Energy.FuelOf(b)));
        Assert.Contains(organization.Decisions, d => d.Kind == OrganizationDecisionKind.Fuel && d.Text.Contains($"imposé par la loi « Loi {Coal} »"));
        Assert.Single(organization.Decisions, d => d.Text.Contains("imposé par la loi"));
        // Le charbon ne chauffe plus personne : la mine ferme des postes.
        Assert.True(simulation.World.Structures["mine"].Jobs < 250);
        Assert.DoesNotContain(organization.Decisions, d => d.Kind == OrganizationDecisionKind.Fuel && d.Text.Contains("« charbon », c'est"));
    }

    [Fact]
    public void La_loi_des_logements_remplace_la_regle_de_l_organisme()
    {
        var simulation = Start(Of(Bricks.HousingFirst, 1));
        var organization = Organize(simulation, new OrganizationSettings(MonthlyBudget: 60_000, ServeFirst: OrganizationPriority.Production));

        simulation.AdvanceDay();

        var view = new GameView(simulation);
        Assert.Equal($"Loi {Bricks.HousingFirst}", view.OrganizationOf(organization.Id)!.HousingFirstLaw);
        Assert.Equal($"Loi {Bricks.HousingFirst}", view.EnergyRulesOf("logements-prives")!.HousingFirstLaw);
        Assert.Null(view.EnergyRulesOf("puits")!.HousingFirstLaw);
    }

    [Fact]
    public void Une_loi_verrouillee_de_l_etat_l_emporte_sur_la_commune()
    {
        var national = Start().World.Structures.Values.Single(s => s.IsNational).Id;
        var simulation = Start(Of(Bricks.FreeWater, 1, level: national, locked: true), Of(Bricks.FreeWater, 0));

        simulation.AdvanceDay();

        var rules = new GameView(simulation).EnergyRulesOf("logements-prives")!;
        Assert.Equal(simulation.World.Structures[national].Name, rules.FreeWaterPayer);
        Assert.Equal($"Loi {Bricks.FreeWater}", rules.FreeWaterLaw);
    }
}
