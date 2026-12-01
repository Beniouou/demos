using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Demos.Domain.Economy;
using Demos.Domain.Population;

/// <summary>
/// La carte des chaînes en éditeur (1er décembre 2026) : un petit serveur sur cette machine seulement (localhost) qui
/// sert la page, enregistre le plan (Chaines/plan-chaines.json) et fait passer au jeu un produit ou une recette validés,
/// comme l'éditeur de contenu : le tableur appliqué d'abord, l'élément vérifié par <see cref="ContentCreator"/> (le jeu
/// doit démarrer), puis le tableur refait.
/// </summary>
public static class ChainServer
{
    public const int DefaultPort = 5178;

    public static int Run(ToolPaths paths, int port = DefaultPort, bool openBrowser = true)
    {
        var url = $"http://localhost:{port}/";
        using var listener = new HttpListener();
        listener.Prefixes.Add(url);
        try
        {
            listener.Start();
        }
        catch (HttpListenerException e)
        {
            Console.WriteLine($"Impossible d'ouvrir {url} ({e.Message}) : la carte est peut-être déjà ouverte dans une autre fenêtre.");
            return 1;
        }

        Console.WriteLine($"Carte des chaînes : {url}  (fermez cette fenêtre pour arrêter)");
        if (openBrowser)
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception)
        {
            Console.WriteLine("Ouvrez l'adresse ci-dessus dans le navigateur.");
        }

        while (listener.IsListening)
        {
            var context = listener.GetContext();
            try
            {
                Handle(context, paths);
            }
            catch (Exception e)
            {
                Reply(context, 500, "text/plain", e.Message);
            }
        }

        return 0;
    }

    private static void Handle(HttpListenerContext context, ToolPaths paths)
    {
        var request = context.Request;
        var path = request.Url?.AbsolutePath ?? "/";
        switch (request.HttpMethod, path)
        {
            case ("GET", "/"):
                Reply(context, 200, "text/html", ChainMap.Page(paths, server: true));
                return;
            case ("GET", "/donnees"):
                Reply(context, 200, "application/json", ChainMap.Data(paths));
                return;
            case ("POST", "/plan"):
                SavePlan(context, paths, Body(request));
                return;
            case ("POST", "/jeu"):
                var result = AddToGame(paths, JsonNode.Parse(Body(request))!.AsObject());
                Reply(context, 200, "application/json", result.ToJsonString());
                return;
            default:
                Reply(context, 404, "text/plain", "Introuvable.");
                return;
        }
    }

    private static string Body(HttpListenerRequest request)
    {
        using var reader = new StreamReader(request.InputStream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static void Reply(HttpListenerContext context, int status, string type, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        context.Response.StatusCode = status;
        context.Response.ContentType = type + "; charset=utf-8";
        context.Response.ContentLength64 = bytes.Length;
        context.Response.OutputStream.Write(bytes);
        context.Response.Close();
    }

    /// <summary>Le plan est écrit tel que la page l'a mis en forme, après avoir vérifié que c'est bien un plan.</summary>
    private static void SavePlan(HttpListenerContext context, ToolPaths paths, string text)
    {
        try
        {
            var plan = JsonNode.Parse(text)!.AsObject();
            foreach (var key in new[] { "produits", "recettes", "listesBatiments" })
                if (plan[key] is not JsonArray)
                    throw new JsonException($"il manque la liste « {key} »");
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            Reply(context, 400, "text/plain", $"Plan refusé : {e.Message}");
            return;
        }

        File.WriteAllText(ChainMap.PlanPath(paths), text);
        Reply(context, 200, "text/plain", "Enregistré");
    }

    /// <summary>Une demande de la carte : un seul élément (produit, recette, bâtiment), ou {"commandes": […]}.</summary>
    public static JsonObject AddToGame(ToolPaths paths, JsonObject order, bool withWorkbook = true) =>
        AddLotToGame(paths, order["commandes"] is JsonArray lot ? lot.OfType<JsonObject>().ToList() : [order], withWorkbook);

    /// <summary>
    /// Fait passer au jeu une suite de demandes, dans l'ordre, en une fois : essai à blanc de tout le lot, tableur appliqué,
    /// le lot dans les fichiers (le jeu doit démarrer), tableur refait. Rend le journal et les erreurs.
    /// </summary>
    public static JsonObject AddLotToGame(ToolPaths paths, IReadOnlyList<JsonObject> orders, bool withWorkbook = true)
    {
        var log = new JsonArray();
        var errors = new JsonArray();
        JsonObject Result(bool ok) => new() { ["ok"] = ok, ["journal"] = log, ["erreurs"] = errors };

        var actions = new List<(string Label, Func<ContentCreator, List<string>> Run)>();
        foreach (var (order, index) in orders.Select((o, i) => (o, i + 1)))
        {
            try
            {
                actions.Add(($"{index}. {Text(order["sorte"])} {Text(order["id"]) ?? Text(order["produit"]) ?? ""}", ActionOf(order, paths)));
            }
            catch (Exception e) when (e is InvalidOperationException or FormatException or NullReferenceException)
            {
                errors.Add($"Demande {index} incomplète : {e.Message}");
            }
        }

        if (errors.Count > 0)
            return Result(false);

        List<string> RunAll(ContentCreator creator)
        {
            foreach (var (label, run) in actions)
                if (run(creator) is { Count: > 0 } problems)
                    return problems.Select(p => $"{label} : {p}").ToList();
            return [];
        }

        // 0. Un essai à blanc : un lot refusé ne touche à rien, pas même au tableur.
        var refused = RunAll(new ContentCreator(paths.Data));
        if (refused.Count > 0)
        {
            foreach (var problem in refused)
                errors.Add(problem);
            return Result(false);
        }

        // 1. Les réglages du tableur d'abord, pour ne pas perdre ce qui n'a pas encore été appliqué.
        if (!withWorkbook)
            log.Add("1. Tableur laissé de côté (« sans-tableur ») : ni appliqué ni refait.");
        else if (File.Exists(paths.Workbook))
        {
            log.Add("1. Le tableur est appliqué au jeu…");
            var output = new StringWriter();
            var console = Console.Out;
            Console.SetOut(output);
            int code;
            try
            {
                code = BalanceApplier.Apply(paths.Workbook, paths.Data, paths.Content());
            }
            catch (IOException e)
            {
                code = 1;
                output.WriteLine($"Le tableur ne s'ouvre pas ({e.Message}) : fermez-le dans Excel.");
            }
            finally
            {
                Console.SetOut(console);
            }

            foreach (var line in output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                log.Add(line);
            if (code != 0)
            {
                errors.Add("Rien n'a été créé : corrigez d'abord le tableur.");
                return Result(false);
            }
        }

        // 2. Le lot, vérifié, dans les fichiers du jeu.
        log.Add("2. Création…");
        var creator = new ContentCreator(paths.Data);
        var failures = RunAll(creator);
        if (failures.Count == 0)
            failures = creator.Save();
        if (failures.Count > 0)
        {
            foreach (var problem in failures)
                errors.Add(problem);
            return Result(false);
        }

        foreach (var change in creator.Changes.Concat(creator.PriceChanges()))
            log.Add(change);

        // 3. Le tableur refait, avec les nouveaux éléments.
        if (!withWorkbook)
            return Result(true);
        log.Add("3. Le tableur est régénéré…");
        try
        {
            WorkbookGenerator.Generate(paths.Content(), paths.Workbook);
            log.Add("Tableur écrit.");
        }
        catch (IOException)
        {
            log.Add("Le tableur est ouvert dans Excel : fermez-le puis lancez generer-equilibrage.bat. Le jeu, lui, a bien les nouveaux éléments.");
        }

        return Result(true);
    }

    private static double Number(JsonNode? node, string what) =>
        node?.GetValueKind() == JsonValueKind.Number ? node.GetValue<double>()
        : double.TryParse(node?.ToString().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value
        : throw new FormatException($"{what} n'est pas un nombre");

    private static string? Text(JsonNode? node) => node?.ToString() is { Length: > 0 } text ? text : null;

    private static readonly Dictionary<Rank, double> DefaultWages = new() { [Rank.Workers] = 2, [Rank.Intermediate] = 4, [Rank.Executives] = 8 };
    private static readonly Dictionary<Rank, double> DefaultRatios = new() { [Rank.Intermediate] = 0.1, [Rank.Executives] = 0.01 };

    private static Func<ContentCreator, List<string>> ActionOf(JsonObject order, ToolPaths paths)
    {
        switch (Text(order["sorte"]))
        {
            case "produit":
                var product = new ProductDraft(
                    Text(order["id"]) ?? throw new InvalidOperationException("identifiant manquant"),
                    Text(order["nom"]) ?? "",
                    Text(order["besoin"]),
                    Number(order["prix"], "Le prix"),
                    order["stockable"]?.GetValue<bool>() ?? true,
                    Text(order["dureeVie"]) is null ? null : Number(order["dureeVie"], "La durée de vie"),
                    Text(order["famille"]));
                return creator => creator.AddProduct(product);
            case "recette":
                var recipe = new RecipeDraft(
                    Text(order["batiment"]) ?? throw new InvalidOperationException("bâtiment manquant"),
                    Text(order["produit"]) ?? throw new InvalidOperationException("produit manquant"),
                    Number(order["parOuvrier"], "La production par ouvrier"),
                    Materials(order["matieres"]));
                return creator => creator.AddRecipe(recipe);
            case "batiment-creer":
                // Un nouveau type de bâtiment ; salaires et encadrement de l'atelier (proposition) ; sa construction se
                // règle ensuite par « batiment-modifier ».
                var first = order["recette"] is JsonObject r
                    ? new RecipeDraft("", Text(r["produit"]) ?? throw new InvalidOperationException("produit de la recette manquant"),
                        Number(r["parOuvrier"], "La production par ouvrier"), Materials(r["matieres"]))
                    : null;
                var building = new BuildingDraft(
                    Text(order["id"]) ?? throw new InvalidOperationException("identifiant manquant"),
                    Text(order["nom"]) ?? "", Text(order["categorie"]) ?? "", (int)Number(order["niveau"], "Le niveau"),
                    Text(order["description"]) ?? "", (int)Number(order["liste"], "La liste"), Rank.Workers,
                    (int)Number(order["emplois"], "Les emplois"), DefaultRatios, DefaultWages,
                    0, 0, 0, 0, 0, StorageKind.General, null, Text(order["pollution"]) is null ? 0 : Number(order["pollution"], "La pollution"),
                    false, first, null);
                return creator => creator.AddBuilding(building);
            case "batiment-modifier":
                var id = Text(order["id"]) ?? throw new InvalidOperationException("identifiant manquant");
                return creator => creator.CurrentBuilding(id) is { } current
                    ? creator.UpdateBuilding(BuildingEditOf(order, current))
                    : [$"Type de bâtiment inconnu « {id} »."];
            case "batiment-supprimer":
                var removed = Text(order["id"]) ?? throw new InvalidOperationException("identifiant manquant");
                var root = Path.GetFullPath(Path.Combine(paths.Data, "..", ".."));
                return creator => creator.RemoveBuilding(removed, [Path.Combine(root, "src"), Path.Combine(root, "game", "scripts")]);
            default:
                throw new InvalidOperationException("sorte inconnue (produit, recette, batiment-creer, batiment-modifier, batiment-supprimer)");
        }
    }

    private static List<(string, double)> Materials(JsonNode? list) =>
        (list as JsonArray ?? []).Select(m => (Text(m!["id"]) ?? "", Number(m!["quantite"], "Une quantité de matière"))).ToList();

    /// <summary>
    /// Le bâtiment modifié : ce que la demande donne, le reste tel qu'il est. « recettes » remplace toutes les recettes ;
    /// « remplacerRecettes » change seulement celles d'un produit fait avec les matières « anciennes ».
    /// </summary>
    private static BuildingEditDraft BuildingEditOf(JsonObject order, BuildingEditDraft current)
    {
        var id = current.Id;
        RecipeDraft RecipeOf(JsonNode r) => new(id, Text(r["produit"]) ?? throw new InvalidOperationException("produit d'une recette manquant"),
            Number(r["parOuvrier"], "La production par ouvrier"), Materials(r["matieres"]));
        var recipes = order["recettes"] is JsonArray all ? all.Select(r => RecipeOf(r!)).ToList() : current.Recipes.ToList();
        foreach (var change in order["remplacerRecettes"] as JsonArray ?? [])
        {
            var old = (change!["anciennes"] as JsonArray ?? []).Select(Text).OfType<string>().Order().ToList();
            var index = recipes.FindIndex(r => r.ProductId == Text(change["produit"]) && r.Materials.Select(m => m.ProductId).Order().SequenceEqual(old));
            if (index < 0)
                throw new InvalidOperationException($"pas de recette de {Text(change["produit"])} avec {string.Join(" + ", old)} à remplacer");
            recipes[index] = RecipeOf(change);
        }

        var c = order["construction"] as JsonObject;
        var construction = c is null ? current.Construction : new ConstructionDraft(
            c.ContainsKey("produit") ? Text(c["produit"]) : current.Construction.ProductId,
            c.ContainsKey("quantite") ? Number(c["quantite"], "La quantité de construction") : current.Construction.Quantity,
            c.ContainsKey("autres") ? Materials(c["autres"]) : current.Construction.Others,
            c.ContainsKey("jours") ? (int)Number(c["jours"], "La durée du chantier") : current.Construction.Days);
        return new BuildingEditDraft(id,
            Text(order["nom"]) ?? current.Name,
            Text(order["categorie"]) ?? current.Category,
            order.ContainsKey("niveau") ? (int)Number(order["niveau"], "Le niveau") : current.Level,
            order.ContainsKey("liste") ? (int)Number(order["liste"], "La liste") : current.Tier,
            order.ContainsKey("emplois") ? (int)Number(order["emplois"], "Les emplois") : current.Jobs,
            order.ContainsKey("description") ? Text(order["description"]) ?? "" : current.Description,
            construction, recipes);
    }
}
