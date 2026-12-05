using ClosedXML.Excel;
using Demos.Domain.Economy;
using Demos.Infrastructure;

namespace Demos.Tests.Tools;

/// <summary>Le tableur d'équilibrage, généré et appliqué sur une copie des données du jeu.</summary>
[Collection(GlobalBalanceCollection.Name)]
public sealed class WorkbookTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "demos-tableur-" + Guid.NewGuid().ToString("N"));
    private string Workbook => Path.Combine(_folder, "equilibrage.xlsx");

    public WorkbookTests()
    {
        Directory.CreateDirectory(_folder);
        foreach (var file in Directory.GetFiles(GameData.Folder, "*.json"))
            File.Copy(file, Path.Combine(_folder, Path.GetFileName(file)));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private JsonContentSource Saved() => new(file => File.ReadAllText(Path.Combine(_folder, file)));

    /// <summary>Une recette de trois matières pour l'atelier : des meubles en bois, en fer et en cuir.</summary>
    private void AddThreeMaterialRecipe()
    {
        var creator = new ContentCreator(_folder);
        Assert.Empty(creator.AddProduct(new ProductDraft("meuble-luxe", "Meuble de luxe", null, 1, true, null)));
        Assert.Empty(creator.AddRecipe(new RecipeDraft("atelier", "meuble-luxe", 0.5, [("planche", 2), ("lingot-fer", 0.5), ("cuir", 1)])));
        Assert.Empty(creator.Save());
    }

    [Fact]
    public void Une_recette_de_trois_matieres_garde_l_ecart_a_zero_et_se_regle_dans_le_tableur()
    {
        AddThreeMaterialRecipe();
        WorkbookGenerator.Generate(Saved(), Workbook);

        using (var workbook = new XLWorkbook(Workbook))
        {
            var products = workbook.Worksheet("Produits");
            var gap = Layout.ProductPrice + 2;
            Assert.Equal("Écart", products.Cell(1, gap).GetString());
            for (var row = 2; !products.Cell(row, 1).Value.IsBlank; row++)
                Assert.True(Math.Abs(products.Cell(row, gap).GetDouble()) < 1e-6,
                    $"Écart de {products.Cell(row, 1).GetString()} : {products.Cell(row, gap).GetDouble()}");

            // La troisième matière se règle dans la feuille Recettes.
            var recipes = workbook.Worksheet("Recettes");
            var row3 = recipes.RowsUsed().First(r => r.Cell(7).GetString() == "meuble-luxe");
            Assert.Equal("cuir", row3.Cell(Layout.RecipeMaterial(2)).GetString());
            row3.Cell(Layout.RecipeQuantity(2)).Value = 2;
            row3.Cell(Layout.RecipeMaterial(3)).Value = "bois";
            row3.Cell(Layout.RecipeQuantity(3)).Value = 0.25;
            workbook.Save();
        }

        Assert.Equal(0, BalanceApplier.Apply(Workbook, _folder, Saved()));
        var recipe = Saved().LoadBuildingTypes().Single(t => t.Id == "atelier").AvailableRecipes.Single(r => r.ProductId == "meuble-luxe");
        Assert.Equal([("planche", 2.0), ("lingot-fer", 0.5), ("cuir", 2.0), ("bois", 0.25)],
            recipe.Materials.Select(m => (m.ProductId, m.Quantity)));
    }

    [Fact]
    public void Un_tableur_genere_puis_applique_sans_changement_ne_change_rien()
    {
        WorkbookGenerator.Generate(Saved(), Workbook);
        var before = Directory.GetFiles(_folder, "*.json").ToDictionary(f => f, File.ReadAllText);

        Assert.Equal(0, BalanceApplier.Apply(Workbook, _folder, Saved()));
        foreach (var (file, text) in before)
            Assert.Equal(text, File.ReadAllText(file));
    }

    [Fact]
    public void Le_nom_d_une_Promesse_se_change_dans_la_feuille_Promesses()
    {
        WorkbookGenerator.Generate(Saved(), Workbook);
        using (var workbook = new XLWorkbook(Workbook))
        {
            var sheet = workbook.Worksheet("Promesses");
            Assert.Equal(27, sheet.LastRowUsed()!.RowNumber());
            var row = sheet.RowsUsed().First(r => r.Cell(6).GetString() == "eg-ec-co");
            Assert.Equal("La Commune Libre", row.Cell(1).GetString());
            row.Cell(1).Value = "La Promesse Libre";
            workbook.Save();
        }

        Assert.Equal(0, BalanceApplier.Apply(Workbook, _folder, Saved()));
        Assert.Equal("La Promesse Libre", Saved().LoadPromises().Single(p => p.Id == "eg-ec-co").Name);
    }

    [Fact]
    public void Les_passages_se_reglent_dans_la_feuille_Passages()
    {
        WorkbookGenerator.Generate(Saved(), Workbook);
        using (var workbook = new XLWorkbook(Workbook))
        {
            var sheet = workbook.Worksheet("Passages");
            var row = sheet.RowsUsed().First(r => r.Cell(4).GetString() == "PassageConfiance");
            Assert.Equal(0.5, row.Cell(2).GetDouble(), precision: 9);
            row.Cell(2).Value = 0.6;
            workbook.Save();
        }

        Assert.Equal(0, BalanceApplier.Apply(Workbook, _folder, Saved()));
        Assert.Equal(0.6, Saved().LoadBalance().TransitionTrustThreshold, precision: 9);
    }

    [Fact]
    public void Les_engagements_se_reglent_dans_la_feuille_Engagements()
    {
        WorkbookGenerator.Generate(Saved(), Workbook);
        using (var workbook = new XLWorkbook(Workbook))
        {
            var sheet = workbook.Worksheet("Engagements");
            var row = sheet.RowsUsed().First(r => r.Cell(8).GetString() == "li-expropriation");
            Assert.Equal("Nul ne sera dépossédé", row.Cell(3).GetString());
            row.Cell(3).Value = "Nul ne sera spolié";
            row.Cell(5).Value = 2;
            row.Cell(6).Value = "non";
            workbook.Save();
        }

        Assert.Equal(0, BalanceApplier.Apply(Workbook, _folder, Saved()));
        var engagement = Saved().LoadEngagements().Single(e => e.Id == "li-expropriation");
        Assert.Equal("Nul ne sera spolié", engagement.Text);
        Assert.Equal(2, engagement.Difficulty);
        Assert.False(engagement.Kept);
    }

    [Fact]
    public void Deux_Promesses_ne_peuvent_pas_porter_le_meme_nom()
    {
        WorkbookGenerator.Generate(Saved(), Workbook);
        using (var workbook = new XLWorkbook(Workbook))
        {
            var sheet = workbook.Worksheet("Promesses");
            sheet.RowsUsed().First(r => r.Cell(6).GetString() == "se").Cell(1).Value = "Le Pacte des Égaux";
            workbook.Save();
        }

        var before = File.ReadAllText(Path.Combine(_folder, "promesses.json"));
        Assert.Equal(1, BalanceApplier.Apply(Workbook, _folder, Saved()));
        Assert.Equal(before, File.ReadAllText(Path.Combine(_folder, "promesses.json")));
    }

    [Fact]
    public void Le_cout_et_la_duree_de_construction_se_reglent_dans_la_feuille_Batiments()
    {
        WorkbookGenerator.Generate(Saved(), Workbook);
        using (var workbook = new XLWorkbook(Workbook))
        {
            var sheet = workbook.Worksheet("Bâtiments");
            var housing = sheet.RowsUsed().First(r => r.Cell("A").GetString() == "logements");
            Assert.Equal("materiaux-de-construction", housing.Cell("AF").GetString());
            housing.Cell("AG").Value = 400;
            housing.Cell("AH").Value = 45;

            // Trois cases vides : le type ne se construit plus.
            var well = sheet.RowsUsed().First(r => r.Cell("A").GetString() == "puits");
            foreach (var column in new[] { "AF", "AG", "AH" })
                well.Cell(column).Value = Blank.Value;
            workbook.Save();
        }

        Assert.Equal(0, BalanceApplier.Apply(Workbook, _folder, Saved()));
        var types = Saved().LoadBuildingTypes().ToDictionary(t => t.Id);
        Assert.Equal(new ConstructionCost("materiaux-de-construction", 400, 45), types["logements"].Construction);
        Assert.Null(types["puits"].Construction);
        Assert.False(types["puits"].CanBeBuilt);
    }

    [Fact]
    public void Le_materiau_et_la_duree_d_un_chantier_de_route_se_reglent_dans_la_feuille_Constantes()
    {
        WorkbookGenerator.Generate(Saved(), Workbook);
        using (var workbook = new XLWorkbook(Workbook))
        {
            var sheet = workbook.Worksheet("Constantes");
            IXLRow Row(string key) => sheet.RowsUsed().First(r => r.Cell("D").GetString() == key);
            Assert.Equal("pierre", Row(Layout.RoadMaterialKey).Cell("B").GetString());
            Row(Layout.RoadMaterialKey).Cell("B").Value = "bois";
            Row("RouteJours").Cell("B").Value = 45;
            workbook.Save();
        }

        Assert.Equal(0, BalanceApplier.Apply(Workbook, _folder, Saved()));
        var balance = Saved().LoadBalance();
        Assert.Equal("bois", balance.RoadMaterial);
        Assert.Equal(45, balance.RoadDays);
    }

    [Fact]
    public void Une_recette_de_plus_de_cinq_matieres_est_refusee()
    {
        var creator = new ContentCreator(_folder);
        var materials = new[] { "planche", "lingot-fer", "cuir", "bois", "pierre", "tissus" }.Select(m => (m, 1.0)).ToList();
        Assert.NotEmpty(creator.AddRecipe(new RecipeDraft("atelier", "meubles", 1, materials)));
    }
}
