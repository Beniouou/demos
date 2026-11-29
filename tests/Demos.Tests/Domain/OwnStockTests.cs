using Demos.Domain.Economy;
using Demos.Domain.Politics;

namespace Demos.Tests.Domain;

/// <summary>Le stock propre des bâtiments de production (décidé le 28 novembre 2026) : 15 jours de leur production.</summary>
public class OwnStockTests
{
    private static readonly ProductDefinition[] Products =
    [
        new("bois", "Bois", null, 2),
        new("pierre", "Pierre", null, 3),
        new("eau", "Eau", null, 1, Stockable: false),
    ];

    private static Dictionary<string, Structure> Town(params Structure[] buildings) =>
        new[]
        {
            new Structure("etat", "État", StructureKind.PoliticalEntity, null),
            new Structure("commune", "Commune", StructureKind.PoliticalEntity, "etat"),
        }.Concat(buildings).ToDictionary(s => s.Id);

    [Fact]
    public void Un_camp_de_bucheron_garde_quinze_jours_de_son_bois()
    {
        // 100 emplois × 0,5 bois × 15 jours = 750.
        var structures = Town(new Structure("camp", "Camp", StructureKind.Building, "commune", Production: new Production("bois", 0.5), Jobs: 100));

        Assert.Equal(750, Storage.CapacityOf("commune", structures, Products));
    }

    [Fact]
    public void Le_stock_propre_ne_prend_que_le_produit_du_batiment_et_pas_l_eau()
    {
        var structures = Town(
            new Structure("camp", "Camp", StructureKind.Building, "commune", Production: new Production("bois", 0.5), Jobs: 100),
            new Structure("puits", "Puits", StructureKind.Building, "commune", Production: new Production("eau", 10), Jobs: 10));

        var allocation = Storage.Allocate("commune", structures, Products, new Dictionary<string, double> { ["bois"] = 1_000, ["pierre"] = 100 });

        Assert.Equal(750, allocation.Stored.GetValueOrDefault("bois"), 6);
        Assert.Equal(0, allocation.Stored.GetValueOrDefault("pierre"), 6);
        Assert.Equal(750, Storage.CapacityOf("commune", structures, Products));
    }
}
