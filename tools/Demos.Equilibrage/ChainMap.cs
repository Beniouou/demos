using System.Text.Json.Nodes;

/// <summary>
/// La carte des chaînes (30 novembre 2026) : une page HTML qui dessine les produits par niveau et les recettes en flèches,
/// et les bâtiments avec leur construction, depuis game/data (products.json, buildings.json, besoins.json) et le plan des
/// chaînes (Chaines/plan-chaines.json, transcrit du canevas). Ce qui est prévu mais pas encore dans le jeu est en
/// pointillé ; le panneau liste les écarts. Servie par <see cref="ChainServer"/>, la page devient un éditeur.
/// </summary>
public static class ChainMap
{
    private const string Marker = "/*DONNEES*/";

    public static string Folder(ToolPaths paths) =>
        Path.GetFullPath(Path.Combine(paths.Data, "..", "..", "tools", "Demos.Equilibrage", "Chaines"));

    public static string PlanPath(ToolPaths paths) => Path.Combine(Folder(paths), "plan-chaines.json");

    /// <summary>Les données de la page : les fichiers du jeu et le plan, collés tels quels (ce sont des JSON valides).</summary>
    public static string Data(ToolPaths paths)
    {
        string Read(string file) => File.ReadAllText(Path.Combine(paths.Data, file));
        // Les types de bâtiments posés au départ (bac à sable, exil) : on ne peut pas les retirer du jeu.
        string Types(string file) => new JsonArray((JsonNode.Parse(Read(file))?["buildings"]?.AsArray() ?? [])
            .Select(b => b?["type"]?.ToString()).OfType<string>().Distinct().Select(t => (JsonNode?)t).ToArray()).ToJsonString();
        return $"{{\"produits\": {Read("products.json")},\n\"batiments\": {Read("buildings.json")},\n"
            + $"\"departs\": {{\"bac\": {Types("partie-depart.json")}, \"exil\": {Types("partie-exil.json")}}},\n"
            + $"\"besoins\": {Read("besoins.json")},\n\"plan\": {File.ReadAllText(PlanPath(paths))}}}";
    }

    /// <summary>La page, avec ses données ; « server » : la page peut enregistrer (mode édition).</summary>
    public static string Page(ToolPaths paths, bool server)
    {
        var template = File.ReadAllText(Path.Combine(Folder(paths), "carte-chaines.html"));
        if (!template.Contains(Marker))
            throw new InvalidOperationException($"Le modèle de la carte n'a pas la marque {Marker}.");

        // « </ » est échappé pour ne pas fermer le script.
        var script = $"const SERVEUR = {(server ? "true" : "false")};\nconst DONNEES = {Data(paths)};";
        return template.Replace(Marker, script.Replace("</", "<\\/"));
    }

    /// <summary>La carte en lecture seule, à côté du tableur.</summary>
    public static string Write(ToolPaths paths)
    {
        var output = Path.Combine(Path.GetDirectoryName(paths.Workbook)!, "carte des chaines.html");
        File.WriteAllText(output, Page(paths, server: false));
        return output;
    }
}
