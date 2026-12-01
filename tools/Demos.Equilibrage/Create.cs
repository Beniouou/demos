using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Demos.Application;
using Demos.Application.Ports;
using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Population;
using Demos.Infrastructure;

/// <summary>Un nouveau besoin : son nom, et la quantité consommée chaque jour par personne de chaque rang.</summary>
public sealed record NeedDraft(string Id, string Name, string? Description, IReadOnlyDictionary<Rank, double> PerRank);

/// <summary>Un nouveau produit (ressource, bien ou service).</summary>
public sealed record ProductDraft(string Id, string Name, string? NeedId, double BasePrice, bool Stockable, double? ShelfLifeDays, string? Family = null);

/// <summary>Une nouvelle recette d'un type de bâtiment : le produit, la production par travailleur et les matières.</summary>
public sealed record RecipeDraft(string TypeId, string ProductId, double QuantityPerWorker, IReadOnlyList<(string ProductId, double Quantity)> Materials);

/// <summary>La construction d'un type de bâtiment : matière principale (aucune possible), autres matières, durée.</summary>
public sealed record ConstructionDraft(string? ProductId, double Quantity, IReadOnlyList<(string ProductId, double Quantity)> Others, int Days);

/// <summary>Un type de bâtiment du jeu modifié : ce que la carte des chaînes peut changer ; les recettes remplacent les anciennes.</summary>
public sealed record BuildingEditDraft(string Id, string Name, string Category, int Level, int Tier, int Jobs, string Description,
    ConstructionDraft Construction, IReadOnlyList<RecipeDraft> Recipes);

/// <summary>Un bâtiment de la partie de départ, dans la première commune.</summary>
public sealed record StartingDraft(Ownership Ownership, string? OwnerClassId, int? Jobs, string? ProductId);

/// <summary>Un nouveau type de bâtiment du catalogue, avec sa première recette, et s'il est dans la partie de départ.</summary>
public sealed record BuildingDraft(
    string Id,
    string Name,
    string Category,
    int Level,
    string Description,
    int Tier,
    Rank MainRank,
    int Jobs,
    IReadOnlyDictionary<Rank, double> StaffRatios,
    IReadOnlyDictionary<Rank, double> Wages,
    int HousingPlaces,
    double DailyRent,
    int SchoolPlaces,
    double DailyTuition,
    int StorageCapacity,
    StorageKind StorageKind,
    string? StorageProductId,
    double PollutionPerWorker,
    bool ConstantHeating,
    RecipeDraft? FirstRecipe,
    StartingDraft? Start);

/// <summary>
/// Crée des besoins, produits, recettes et types de bâtiments dans les fichiers de game/data, en vérifiant tout d'abord.
/// Chaque « Add… » renvoie les erreurs (vide si tout va bien) et ne change rien en cas d'erreur ; « Save » vérifie que
/// le jeu démarre avec les nouveaux fichiers avant de les écrire.
/// </summary>
public sealed class ContentCreator
{
    private const string NeedsFile = "besoins.json";
    private const string ProductsFile = "products.json";
    private const string BuildingsFile = "buildings.json";
    private const string BalanceFile = "equilibrage.json";
    private const string ScenarioFile = "partie-depart.json";
    private static readonly string[] Files = [NeedsFile, ProductsFile, BuildingsFile, BalanceFile, ScenarioFile];

    private readonly string _dataDirectory;
    private readonly Dictionary<string, string> _texts;
    private readonly Dictionary<string, JsonNode> _json;

    public ContentCreator(string dataDirectory)
    {
        _dataDirectory = dataDirectory;
        _texts = Files.ToDictionary(f => f, f => File.ReadAllText(Path.Combine(dataDirectory, f)));
        _json = _texts.ToDictionary(t => t.Key, t => JsonNode.Parse(t.Value)!);
        Reload();
        _pricesAtStart = PricesOf(Source());
    }

    // Les prix avant toute création, pour dire ce qui a changé.
    private readonly Dictionary<string, (double Price, bool Calculated)> _pricesAtStart;

    public IReadOnlyList<NeedDefinition> Needs { get; private set; } = [];

    public IReadOnlyList<ProductDefinition> Products { get; private set; } = [];

    public IReadOnlyList<BuildingType> BuildingTypes { get; private set; } = [];

    public ScenarioDefinition Scenario { get; private set; } = null!;

    /// <summary>Les catégories de bâtiments déjà utilisées (Extraction, Production…).</summary>
    public IReadOnlyList<string> Categories => BuildingTypes.Select(t => t.Category).Distinct().ToList();

    /// <summary>Les besoins qu'un produit peut couvrir : tous sauf se loger et l'énergie.</summary>
    public IReadOnlyList<NeedDefinition> PurchasableNeeds =>
        Needs.Where(n => n.Category != NeedCategory.Housing && n.Category != NeedCategory.Energy).ToList();

    /// <summary>Ce qui a été créé depuis l'ouverture, pour le journal.</summary>
    public List<string> Changes { get; } = [];

    private JsonContentSource Source() => new(file => _json.TryGetValue(file, out var node) ? JsonFormat.Write(node, _texts[file]) : ReadOther(file));

    /// <summary>Un fichier de données que l'outil ne modifie pas (le catalogue des lois…), lu tel quel.</summary>
    private string ReadOther(string file) => File.ReadAllText(Path.Combine(_dataDirectory, file));

    private void Reload()
    {
        var source = Source();
        Needs = source.LoadNeeds();
        Products = source.LoadProducts();
        BuildingTypes = source.LoadBuildingTypes();
        Scenario = source.LoadScenario();
    }

    /// <summary>Un identifiant tiré d'un nom : minuscules, sans accents, des tirets à la place des espaces.</summary>
    public static string IdFrom(string name)
    {
        var text = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            if (char.IsLetterOrDigit(c))
                text.Append(char.ToLowerInvariant(c));
            else if (text.Length > 0 && text[^1] != '-')
                text.Append('-');
        }

        return text.ToString().Trim('-');
    }

    private static bool IsValidId(string id) => id.Length > 0 && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');

    private static JsonNode Number(double value) =>
        Math.Abs(value - Math.Round(value)) < 1e-9 ? JsonValue.Create((long)Math.Round(value)) : JsonValue.Create(Math.Round(value, 10));

    private static void CheckId(List<string> errors, string id, IEnumerable<string> existing, string what)
    {
        if (!IsValidId(id))
            errors.Add($"Identifiant « {id} » : seulement des lettres sans accents, des chiffres et des tirets.");
        else if (existing.Contains(id, StringComparer.OrdinalIgnoreCase))
            errors.Add($"Il existe déjà {what} « {id} ».");
    }

    private static void CheckPositive(List<string> errors, double value, string label, bool strict = false)
    {
        if (double.IsNaN(value) || value < 0 || strict && value == 0)
            errors.Add($"{label} : {(strict ? "doit être plus grand que 0" : "ne peut pas être négatif")}.");
    }

    // Besoins -----------------------------------------------------------------------------------------------------

    public List<string> AddNeed(NeedDraft draft)
    {
        var errors = new List<string>();
        CheckId(errors, draft.Id, Needs.Select(n => n.Id), "un besoin");
        if (string.IsNullOrWhiteSpace(draft.Name))
            errors.Add("Le nom est vide.");
        else if (Needs.Any(n => n.Name.Equals(draft.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
            errors.Add($"Il existe déjà un besoin nommé « {draft.Name.Trim()} ».");
        foreach (var (rank, quantity) in draft.PerRank)
            CheckPositive(errors, quantity, $"Quantité des {Labels.RankName(rank).ToLowerInvariant()}");
        if (errors.Count > 0)
            return errors;

        var need = new JsonObject { ["id"] = draft.Id, ["name"] = draft.Name.Trim() };
        if (!string.IsNullOrWhiteSpace(draft.Description))
            need["description"] = draft.Description.Trim();
        _json[NeedsFile].AsArray().Add(need);

        // Les quantités par rang vont dans les réglages d'équilibrage (seulement celles qui ne sont pas nulles).
        var byRank = _json[BalanceFile]["needsByRank"] as JsonObject ?? new JsonObject();
        _json[BalanceFile]["needsByRank"] = byRank;
        foreach (var (rank, quantity) in draft.PerRank.Where(p => p.Value > 0))
        {
            if (byRank[rank.ToString()] is not JsonObject rankNeeds)
                byRank[rank.ToString()] = rankNeeds = new JsonObject();
            rankNeeds[draft.Id] = Number(quantity);
        }

        Changes.Add($"Besoin créé : {draft.Name.Trim()} ({draft.Id})");
        Reload();
        return errors;
    }

    // Produits ----------------------------------------------------------------------------------------------------

    public List<string> AddProduct(ProductDraft draft)
    {
        var errors = new List<string>();
        CheckId(errors, draft.Id, Products.Select(p => p.Id), "un produit");
        if (string.IsNullOrWhiteSpace(draft.Name))
            errors.Add("Le nom est vide.");
        if (draft.NeedId is { } needId && PurchasableNeeds.All(n => n.Id != needId))
            errors.Add($"Besoin inconnu « {needId} ».");
        CheckPositive(errors, draft.BasePrice, "Prix de catalogue", strict: true);
        if (draft.ShelfLifeDays is { } life && (life < 1 || Math.Abs(life - Math.Round(life)) > 1e-9))
            errors.Add("Durée de vie : un nombre entier de jours, au moins 1 (ou rien pour un produit qui ne se périme pas).");
        if (draft.Family is { } family && !Enum.TryParse<ProductFamily>(family, out _))
            errors.Add($"Famille inconnue « {family} ».");
        if (errors.Count > 0)
            return errors;

        var product = new JsonObject { ["id"] = draft.Id, ["name"] = draft.Name.Trim() };
        if (draft.NeedId is { } need)
            product["need"] = need;
        product["basePrice"] = Number(draft.BasePrice);
        if (draft.ShelfLifeDays is { } days)
            product["shelfLifeDays"] = Number(days);
        if (!draft.Stockable)
            product["stockable"] = false;
        if (draft.Family is { } productFamily)
            product["family"] = productFamily;
        _json[ProductsFile].AsArray().Add(product);

        Changes.Add($"Produit créé : {draft.Name.Trim()} ({draft.Id})");
        Reload();
        return errors;
    }

    // Recettes ----------------------------------------------------------------------------------------------------

    /// <summary>Vérifie une recette pour un type (existant ou en création, qui n'a encore aucune recette).</summary>
    private List<string> CheckRecipe(RecipeDraft draft, BuildingType? type, int jobs)
    {
        var errors = new List<string>();
        if (jobs <= 0)
            errors.Add("Ce bâtiment n'a pas d'emplois productifs : sa recette ne produirait rien.");
        if (Products.All(p => p.Id != draft.ProductId))
            errors.Add($"Produit inconnu « {draft.ProductId} ».");
        CheckPositive(errors, draft.QuantityPerWorker, "Production par travailleur", strict: true);
        foreach (var (materialId, quantity) in draft.Materials)
        {
            if (Products.All(p => p.Id != materialId))
                errors.Add($"Matière inconnue « {materialId} ».");
            else if (materialId == draft.ProductId)
                errors.Add($"Une recette ne peut pas consommer son propre produit ({materialId}).");
            CheckPositive(errors, quantity, $"Quantité de {materialId}", strict: true);
        }

        if (draft.Materials.Select(m => m.ProductId).Distinct().Count() != draft.Materials.Count)
            errors.Add("La même matière est donnée deux fois.");
        if (draft.Materials.Count > Layout.MaxMaterials)
            errors.Add($"Une recette a {Layout.MaxMaterials} matières au plus (le tableur n'a pas de colonnes pour les suivantes).");

        // Deux recettes d'un même bâtiment ne font pas le même produit avec les mêmes matières.
        var signature = Signature(draft.ProductId, draft.Materials.Select(m => m.ProductId));
        if (type?.AvailableRecipes.FirstOrDefault(r => Signature(r.ProductId, r.Materials.Select(m => m.ProductId)) == signature) is { } twin
            && twin.ProductId is not null)
            errors.Add($"« {type.Id} » a déjà cette recette ({twin.Label}).");
        return errors;
    }

    private static string Signature(string productId, IEnumerable<string> materials) => $"{productId} ← {string.Join(" + ", materials.Order())}";

    private static JsonObject RecipeJson(RecipeDraft draft)
    {
        var recipe = new JsonObject { ["productId"] = draft.ProductId, ["quantityPerWorker"] = Number(draft.QuantityPerWorker) };
        if (draft.Materials.Count > 0)
        {
            var inputs = new JsonArray();
            foreach (var (materialId, quantity) in draft.Materials)
                inputs.Add(new JsonObject { ["productId"] = materialId, ["quantity"] = Number(quantity) });
            recipe["inputs"] = inputs;
        }

        return recipe;
    }

    private JsonObject BuildingJson(string id) =>
        _json[BuildingsFile].AsArray().OfType<JsonObject>().First(b => b["id"]?.GetValue<string>() == id);

    public List<string> AddRecipe(RecipeDraft draft)
    {
        var type = BuildingTypes.FirstOrDefault(t => t.Id == draft.TypeId);
        if (type is null)
            return [$"Type de bâtiment inconnu « {draft.TypeId} »."];

        var errors = CheckRecipe(draft, type, type.Jobs);
        if (errors.Count > 0)
            return errors;

        // Un bâtiment à une seule production (« production ») passe à une liste de recettes ; la première reste celle par défaut.
        var json = BuildingJson(type.Id);
        if (json["recipes"] is not JsonArray recipes)
        {
            recipes = new JsonArray();
            if (json["production"] is JsonObject production)
            {
                json.Remove("production");
                recipes.Add(production);
            }

            InsertAfter(json, "recipes", recipes, ["wages", "staffRatios", "mainRank", "jobs"]);
        }

        recipes.Add(RecipeJson(draft));
        Changes.Add($"Recette créée : {type.Name} fabrique {draft.ProductId}"
            + (draft.Materials.Count > 0 ? $" avec {string.Join(" + ", draft.Materials.Select(m => m.ProductId))}" : ""));
        Reload();
        return errors;
    }

    /// <summary>Ajoute une propriété juste après la première des propriétés données qui existe (sinon à la fin).</summary>
    private static void InsertAfter(JsonObject json, string key, JsonNode value, string[] after)
    {
        var properties = json.ToList();
        var index = after.Select(a => properties.FindIndex(p => p.Key == a)).FirstOrDefault(i => i >= 0, properties.Count - 1);
        json.Clear();
        for (var i = 0; i < properties.Count; i++)
        {
            json[properties[i].Key] = properties[i].Value;
            if (i == index)
                json[key] = value;
        }

        if (!json.ContainsKey(key))
            json[key] = value;
    }

    // Bâtiments ---------------------------------------------------------------------------------------------------

    public List<string> AddBuilding(BuildingDraft draft)
    {
        var errors = new List<string>();
        CheckId(errors, draft.Id, BuildingTypes.Select(t => t.Id), "un type de bâtiment");
        if (string.IsNullOrWhiteSpace(draft.Name))
            errors.Add("Le nom est vide.");
        if (string.IsNullOrWhiteSpace(draft.Category))
            errors.Add("La catégorie est vide.");
        if (draft.Level < 0)
            errors.Add("Le niveau ne peut pas être négatif.");
        if (draft.Tier is < 1 or > 3)
            errors.Add("La liste doit être 1, 2 ou 3.");
        CheckPositive(errors, draft.Jobs, "Emplois productifs");
        foreach (var (rank, ratio) in draft.StaffRatios.Where(r => r.Key != draft.MainRank))
            CheckPositive(errors, ratio, $"{Labels.RankName(rank)} par emploi productif");
        foreach (var (rank, wage) in draft.Wages)
            CheckPositive(errors, wage, $"Salaire des {Labels.RankName(rank).ToLowerInvariant()}");
        CheckPositive(errors, draft.HousingPlaces, "Places de logement");
        CheckPositive(errors, draft.DailyRent, "Loyer par place");
        CheckPositive(errors, draft.SchoolPlaces, "Places d'élèves");
        CheckPositive(errors, draft.DailyTuition, "Frais par élève");
        CheckPositive(errors, draft.StorageCapacity, "Stockage");
        CheckPositive(errors, draft.PollutionPerWorker, "Pollution par travailleur");
        if (draft.StorageCapacity > 0 && draft.StorageKind == StorageKind.Specific && string.IsNullOrEmpty(draft.StorageProductId))
            errors.Add("Un stockage spécifique doit dire quel produit il garde.");
        if (draft.StorageProductId is { Length: > 0 } stored && Products.All(p => p.Id != stored))
            errors.Add($"Produit stocké inconnu « {stored} ».");
        if (draft.FirstRecipe is { } recipe)
            errors.AddRange(CheckRecipe(recipe with { TypeId = draft.Id }, null, draft.Jobs));
        if (draft.Start is { } start)
        {
            if (start.Ownership != Ownership.Public && Scenario.Classes.All(c => c.Id != start.OwnerClassId))
                errors.Add("Un bâtiment privé ou coopératif de la partie de départ doit avoir une classe propriétaire.");
            if (start.Jobs is < 0)
                errors.Add("Emplois dans la partie de départ : ne peut pas être négatif.");
        }

        if (errors.Count > 0)
            return errors;

        var json = new JsonObject
        {
            ["id"] = draft.Id,
            ["name"] = draft.Name.Trim(),
            ["category"] = draft.Category.Trim(),
            ["level"] = draft.Level,
            ["description"] = draft.Description.Trim(),
        };
        if (draft.Jobs > 0)
        {
            json["jobs"] = draft.Jobs;
            var ratios = new JsonObject();
            foreach (var rank in Labels.Ranks.Where(r => r != draft.MainRank && draft.StaffRatios.GetValueOrDefault(r) > 0))
                ratios[rank.ToString()] = Number(draft.StaffRatios[rank]);
            json["staffRatios"] = ratios;
            var wages = new JsonObject();
            foreach (var rank in Labels.Ranks)
                wages[rank.ToString()] = Number(draft.Wages.GetValueOrDefault(rank));
            json["wages"] = wages;
            if (draft.MainRank != Rank.Workers)
                json["mainRank"] = draft.MainRank.ToString();
        }

        if (draft.FirstRecipe is { } first)
            json["recipes"] = new JsonArray(RecipeJson(first));
        if (draft.HousingPlaces > 0)
        {
            json["housingPlaces"] = draft.HousingPlaces;
            json["dailyRent"] = Number(draft.DailyRent);
        }

        if (draft.SchoolPlaces > 0)
        {
            json["schoolPlaces"] = draft.SchoolPlaces;
            json["dailyTuition"] = Number(draft.DailyTuition);
        }

        json["posts"] = 1;
        if (draft.StorageCapacity > 0)
        {
            json["storageCapacity"] = draft.StorageCapacity;
            if (draft.StorageKind != StorageKind.General)
                json["storageKind"] = draft.StorageKind.ToString();
            if (draft.StorageKind == StorageKind.Specific)
                json["storageProductId"] = draft.StorageProductId;
        }

        if (draft.PollutionPerWorker > 0)
            json["pollutionPerWorker"] = Number(draft.PollutionPerWorker);
        if (draft.ConstantHeating)
            json["constantHeating"] = true;
        json["tier"] = draft.Tier;

        // Rangé après le dernier type de la même catégorie, sinon à la fin.
        var buildings = _json[BuildingsFile].AsArray();
        var last = buildings.Select((b, i) => (b, i)).LastOrDefault(p => p.b?["category"]?.GetValue<string>() == draft.Category.Trim());
        if (last.b is not null)
            buildings.Insert(last.i + 1, json);
        else
            buildings.Add(json);
        Changes.Add($"Type de bâtiment créé : {draft.Name.Trim()} ({draft.Id})");

        if (draft.Start is { } starting)
            AddToStartingGame(draft, starting);
        Reload();
        return errors;
    }

    private void AddToStartingGame(BuildingDraft draft, StartingDraft start)
    {
        var buildings = _json[ScenarioFile]["buildings"]!.AsArray();
        var ids = buildings.Select(b => b?["id"]?.GetValue<string>()).ToHashSet();
        var id = draft.Id;
        for (var n = 2; ids.Contains(id); n++)
            id = $"{draft.Id}-{n}";

        var json = new JsonObject
        {
            ["id"] = id,
            ["type"] = draft.Id,
            ["commune"] = PrototypeScenario.FirstCommuneId,
            ["name"] = draft.Name.Trim(),
        };
        if (start.ProductId is { } product)
            json["product"] = product;
        if (start.Ownership != Ownership.Public)
        {
            json["ownership"] = start.Ownership.ToString();
            json["owner"] = start.OwnerClassId;
        }

        if (start.Jobs is { } jobs && jobs != draft.Jobs)
            json["jobs"] = jobs;
        buildings.Add(json);
        Changes.Add($"Ajouté à la partie de départ, dans la première commune : {draft.Name.Trim()}");
    }

    // Modifier et supprimer un bâtiment (1er décembre 2026, pour la carte des chaînes) ------------------------------

    // Les salaires et l'encadrement d'un bâtiment qui n'avait pas d'emplois et en reçoit : ceux de l'atelier (proposition).
    private static readonly (Rank Rank, double Wage, double Ratio)[] DefaultStaff =
        [(Rank.Workers, 2, 0), (Rank.Intermediate, 4, 0.1), (Rank.Executives, 8, 0.01)];

    /// <summary>Un type de bâtiment tel qu'il est dans les fichiers, sous la forme que <see cref="UpdateBuilding"/> reçoit.</summary>
    public BuildingEditDraft? CurrentBuilding(string id)
    {
        if (BuildingTypes.All(t => t.Id != id))
            return null;
        var json = BuildingJson(id);
        var c = json["construction"] as JsonObject ?? new JsonObject();
        var recipes = (json["recipes"] as JsonArray ?? (json["production"] is { } single ? new JsonArray(single.DeepClone()) : []))
            .Select(r => new RecipeDraft(id, r!["productId"]!.GetValue<string>(), r["quantityPerWorker"]!.ToJsonString().ToDouble(),
                (r["inputs"] as JsonArray ?? []).Select(i => (i!["productId"]!.GetValue<string>(), i["quantity"]!.ToJsonString().ToDouble())).ToList()))
            .ToList();
        return new BuildingEditDraft(id, json["name"]!.GetValue<string>(), json["category"]!.GetValue<string>(),
            json["level"]?.ToJsonString().ToInt() ?? 0, json["tier"]?.ToJsonString().ToInt() ?? 1, json["jobs"]?.ToJsonString().ToInt() ?? 0,
            json["description"]?.GetValue<string>() ?? "",
            new ConstructionDraft(c["productId"]?.GetValue<string>(), c["quantity"]?.ToJsonString().ToDouble() ?? 0,
                (c["otherMaterials"] as JsonArray ?? []).Select(o => (o!["productId"]!.GetValue<string>(), o["quantity"]!.ToJsonString().ToDouble())).ToList(),
                c["days"]?.ToJsonString().ToInt() ?? 0),
            recipes);
    }

    /// <summary>
    /// Change un type de bâtiment du jeu : nom, catégorie, niveau, liste, emplois, description, construction et
    /// recettes (remplacées toutes ensemble). Rien ne change en cas d'erreur.
    /// </summary>
    public List<string> UpdateBuilding(BuildingEditDraft draft)
    {
        var type = BuildingTypes.FirstOrDefault(t => t.Id == draft.Id);
        if (type is null)
            return [$"Type de bâtiment inconnu « {draft.Id} »."];

        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(draft.Name))
            errors.Add("Le nom est vide.");
        if (string.IsNullOrWhiteSpace(draft.Category))
            errors.Add("La catégorie est vide.");
        if (draft.Level < 0)
            errors.Add("Le niveau ne peut pas être négatif.");
        if (draft.Tier is < 1 or > 3)
            errors.Add("La liste doit être 1, 2 ou 3.");
        CheckPositive(errors, draft.Jobs, "Emplois productifs");

        var construction = draft.Construction;
        if (construction.ProductId is { } main && Products.All(p => p.Id != main))
            errors.Add($"Matière de construction inconnue « {main} ».");
        CheckPositive(errors, construction.Quantity, "Quantité de la matière de construction");
        if (construction.Days < 0)
            errors.Add("La durée du chantier ne peut pas être négative.");
        foreach (var (materialId, quantity) in construction.Others)
        {
            if (Products.All(p => p.Id != materialId))
                errors.Add($"Matière de construction inconnue « {materialId} ».");
            CheckPositive(errors, quantity, $"Quantité de {materialId}", strict: true);
        }

        var materials = construction.Others.Select(o => o.ProductId).Prepend(construction.ProductId).OfType<string>().ToList();
        if (materials.Distinct().Count() != materials.Count)
            errors.Add("La même matière de construction est donnée deux fois.");

        foreach (var recipe in draft.Recipes)
            errors.AddRange(CheckRecipe(recipe with { TypeId = draft.Id }, null, draft.Jobs));
        var signatures = draft.Recipes.Select(r => Signature(r.ProductId, r.Materials.Select(m => m.ProductId))).ToList();
        if (signatures.Distinct().Count() != signatures.Count)
            errors.Add("Deux recettes font le même produit avec les mêmes matières.");
        if (errors.Count > 0)
            return errors;

        var json = BuildingJson(draft.Id);
        var before = json.ToJsonString();
        var changed = new List<string>();
        void Set(string key, JsonNode? value, string label, string[] after)
        {
            var old = json[key]?.ToJsonString();
            if (value is null)
            {
                if (json.Remove(key))
                    changed.Add(label);
                return;
            }

            if (old == value.ToJsonString())
                return;
            if (json.ContainsKey(key))
                json[key] = value;
            else
                InsertAfter(json, key, value, after);
            changed.Add(label);
        }

        Set("name", draft.Name.Trim(), "nom", ["id"]);
        Set("category", draft.Category.Trim(), "catégorie", ["name"]);
        Set("level", draft.Level, "niveau", ["category"]);
        Set("description", draft.Description.Trim(), "description", ["level"]);
        Set("jobs", draft.Jobs > 0 ? draft.Jobs : null, "emplois", ["description"]);
        if (draft.Jobs > 0 && json["wages"] is null)
        {
            var ratios = new JsonObject();
            var wages = new JsonObject();
            foreach (var (rank, wage, ratio) in DefaultStaff)
            {
                wages[rank.ToString()] = Number(wage);
                if (ratio > 0)
                    ratios[rank.ToString()] = Number(ratio);
            }

            InsertAfter(json, "staffRatios", ratios, ["jobs"]);
            InsertAfter(json, "wages", wages, ["staffRatios"]);
            changed.Add("salaires de l'atelier par défaut (proposition)");
        }

        // Les recettes remplacent l'ancienne production unique.
        var recipes = new JsonArray(draft.Recipes.Select(r => (JsonNode)RecipeJson(r)).ToArray());
        var oldRecipes = json["recipes"]?.ToJsonString() ?? (json["production"] is { } single ? new JsonArray(single.DeepClone()).ToJsonString() : null);
        if (oldRecipes != (recipes.Count > 0 ? recipes.ToJsonString() : null))
        {
            json.Remove("production");
            json.Remove("recipes");
            if (recipes.Count > 0)
                InsertAfter(json, "recipes", recipes, ["mainRank", "wages", "staffRatios", "jobs"]);
            changed.Add("recettes");
        }

        var cost = new JsonObject();
        if (construction.ProductId is { } productId)
            cost["productId"] = productId;
        cost["quantity"] = Number(construction.Quantity);
        if (construction.Others.Count > 0)
        {
            var others = new JsonArray();
            foreach (var (materialId, quantity) in construction.Others)
                others.Add(new JsonObject { ["productId"] = materialId, ["quantity"] = Number(quantity) });
            cost["otherMaterials"] = others;
        }

        cost["days"] = construction.Days;
        Set("construction", cost, "construction", ["tier"]);
        Set("tier", draft.Tier, "liste", ["posts"]);

        if (json.ToJsonString() != before)
            Changes.Add($"Bâtiment modifié : {draft.Name.Trim()} ({draft.Id}) — {string.Join(", ", changed)}");
        Reload();
        return errors;
    }

    /// <summary>
    /// Les endroits qui nomment un type de bâtiment : les autres fichiers de données (partie de départ, d'exil, Grand
    /// Œuvre, cartes…) et, si on les donne, les dossiers de code (« "athanor" » dans le moteur).
    /// </summary>
    public List<string> UsesOf(string id, IEnumerable<string>? codeFolders = null)
    {
        var uses = new List<string>();
        var files = Directory.GetFiles(_dataDirectory, "*.json", SearchOption.AllDirectories)
            .Where(f => !Path.GetFileName(f).Equals(BuildingsFile, StringComparison.OrdinalIgnoreCase));
        foreach (var file in files)
        {
            var name = Path.GetRelativePath(_dataDirectory, file);
            var text = _json.TryGetValue(name, out var node) ? node.ToJsonString() : File.ReadAllText(file);
            if (!text.Contains(id, StringComparison.Ordinal))
                continue;
            var count = Strings(JsonNode.Parse(text)).Count(s => s.Split('|').Contains(id));
            if (count > 0)
                uses.Add($"{name} ({count} fois)");
        }

        foreach (var folder in codeFolders ?? [])
        {
            if (!Directory.Exists(folder))
                continue;
            foreach (var file in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                    continue;
                var count = CountOf(File.ReadAllText(file), $"\"{id}\"");
                if (count > 0)
                    uses.Add($"code {Path.GetFileName(file)} ({count} fois)");
            }
        }

        return uses;
    }

    private static int CountOf(string text, string part)
    {
        var count = 0;
        for (var i = text.IndexOf(part, StringComparison.Ordinal); i >= 0; i = text.IndexOf(part, i + part.Length, StringComparison.Ordinal))
            count++;
        return count;
    }

    private static IEnumerable<string> Strings(JsonNode? node) => node switch
    {
        JsonObject o => o.SelectMany(p => Strings(p.Value)),
        JsonArray a => a.SelectMany(Strings),
        JsonValue v when v.TryGetValue<string>(out var s) => [s],
        _ => [],
    };

    /// <summary>Retire un type de bâtiment du catalogue, seulement si rien d'autre ne le nomme.</summary>
    public List<string> RemoveBuilding(string id, IEnumerable<string>? codeFolders = null)
    {
        var type = BuildingTypes.FirstOrDefault(t => t.Id == id);
        if (type is null)
            return [$"Type de bâtiment inconnu « {id} »."];
        var uses = UsesOf(id, codeFolders);
        if (uses.Count > 0)
            return [$"« {type.Name} » est utilisé ailleurs, il n'est pas supprimé : {string.Join(", ", uses)}."];

        _json[BuildingsFile].AsArray().Remove(BuildingJson(id));
        Changes.Add($"Type de bâtiment supprimé : {type.Name} ({id})");
        Reload();
        return [];
    }

    // Prix ----------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Le prix de chaque produit tel que le jeu le calcule au démarrage : recalculé (30 % de bénéfice) quand un
    /// bâtiment le fabrique, sinon le prix de secours du catalogue.
    /// </summary>
    public static Dictionary<string, (double Price, bool Calculated)> PricesOf(IContentSource content)
    {
        var saved = Balance.Current;
        try
        {
            Balance.Current = content.LoadBalance();
            var catalogue = content.LoadBuildingTypes();
            return Pricing.WithReferencePrices(content.LoadProducts(), catalogue)
                .ToDictionary(p => p.Id, p => (p.BasePrice, Pricing.ReferenceFor(p.Id, catalogue) is not null));
        }
        finally
        {
            Balance.Current = saved;
        }
    }

    /// <summary>Ce que la création a changé aux prix, pour le journal : les nouveaux produits et les prix qui ont bougé.</summary>
    public IEnumerable<string> PriceChanges()
    {
        var names = Products.ToDictionary(p => p.Id, p => p.Name);
        foreach (var (id, (price, calculated)) in PricesOf(Source()))
        {
            var how = calculated ? "calculé" : "de secours : aucun bâtiment ne le fabrique encore";
            if (!_pricesAtStart.TryGetValue(id, out var old))
                yield return $"Prix de {names[id]} : {price:0.##} ({how})";
            else if (Math.Abs(old.Price - price) > 0.005)
                yield return $"Prix de {names[id]} : {old.Price:0.##} → {price:0.##} ({how})";
        }
    }

    // Écriture ----------------------------------------------------------------------------------------------------

    /// <summary>Vérifie que le jeu démarre avec les nouveaux fichiers, puis les écrit. Renvoie les erreurs.</summary>
    public List<string> Save()
    {
        var written = _json.ToDictionary(j => j.Key, j => JsonFormat.Write(j.Value, _texts[j.Key]));

        // Chaque besoin d'un produit doit être dans la liste des besoins.
        var source = new JsonContentSource(file => written.TryGetValue(file, out var text) ? text : ReadOther(file));
        var needIds = source.LoadNeeds().Select(n => n.Id).ToHashSet();
        var unknown = source.LoadProducts().Where(p => p.Need is { } need && !needIds.Contains(need.Id)).ToList();
        if (unknown.Count > 0)
            return unknown.Select(p => $"Le produit « {p.Id} » couvre un besoin inconnu « {p.Need} ».").ToList();

        var saved = Balance.Current;
        try
        {
            PrototypeScenario.Create(source).AdvanceDay();
        }
        catch (Exception e)
        {
            return [$"Le jeu ne démarre pas avec ces changements, rien n'a été écrit : {e.Message}"];
        }
        finally
        {
            Balance.Current = saved;
        }

        foreach (var (file, text) in written.Where(w => w.Value != _texts[w.Key]))
        {
            File.WriteAllText(Path.Combine(_dataDirectory, file), text);
            _texts[file] = text;
        }

        return [];
    }
}

/// <summary>Un nombre JSON relu, quel que soit son type en mémoire (entier long ou décimal).</summary>
internal static class JsonNumbers
{
    public static double ToDouble(this string json) => double.Parse(json, System.Globalization.CultureInfo.InvariantCulture);

    public static int ToInt(this string json) => (int)Math.Round(json.ToDouble());
}
