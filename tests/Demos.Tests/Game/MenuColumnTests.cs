namespace Demos.Tests.Game;

/// <summary>La colonne de gauche des menus ne porte que des domaines et des pages (28 décembre 2026).</summary>
public class MenuColumnTests
{
    [Fact]
    public void La_commune_des_pages_ne_se_choisit_que_dans_la_pastille_de_l_en_tete()
    {
        // La colonne avait sa propre liste des communes : elle s'y lisait comme une page « Première commune », en double de la
        // pastille. Le menu dépend de Godot et ne se construit pas ici : on lit les sources (l'essai « --verifier-pages »
        // contrôle la colonne affichée).
        var scripts = Path.Combine(GameData.Folder, "..", "scripts");
        var users = Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains("new FocusMenu("))
            .Select(Path.GetFileName);

        Assert.Equal(["PlacePill.cs"], users);
    }
}
