using ClosedXML.Excel;
using Demos.Application;
using Demos.Application.Ports;
using Demos.Domain.Economy;
using Demos.Domain.Politics;
using Demos.Domain.Population;
using Demos.Domain.Shared;
using Demos.Infrastructure;

// Outil d'équilibrage, à lancer depuis le dossier demos :
//   dotnet run --project tools/Demos.Equilibrage -- generer          refait le tableur depuis les données du jeu
//   dotnet run --project tools/Demos.Equilibrage -- appliquer        reporte les cellules jaunes du tableur dans game/data
//   dotnet run --project tools/Demos.Equilibrage -- simuler [années] [commune[=km]] [colons]
//                                     simule la partie de départ (avec une 2e commune si « commune », placée à 50 km
//                                     de la capitale, ou à la distance donnée : « commune=150 ») et écrit un rapport HTML
//   dotnet run --project tools/Demos.Equilibrage -- service-commun [années]
//                                     compare la partie de départ sans et avec la loi « Service commun » (dans la console)
// Le tableur (equilibrage demos.xlsx) et le rapport (rapport simulation.html) sont à côté du dossier demos.

Console.OutputEncoding = System.Text.Encoding.UTF8;
var command = args.Length > 0 ? args[0].ToLowerInvariant() : "generer";
var paths = ToolPaths.Find();
var content = paths.Content();

switch (command)
{
    case "generer":
        WorkbookGenerator.Generate(content, paths.Workbook);
        Console.WriteLine($"Tableur d'équilibrage écrit : {paths.Workbook}");
        return 0;
    case "appliquer":
        return BalanceApplier.Apply(paths.Workbook, paths.Data, content);
    case "simuler":
        var years = args.Skip(1).Select(a => int.TryParse(a, out var y) ? y : 0).FirstOrDefault(y => y > 0, 3);
        // « commune » : une 2e commune à 50 km de la capitale ; « commune=150 » : à 150 km.
        var communeArg = args.Skip(1).FirstOrDefault(a => a.StartsWith("commune", StringComparison.OrdinalIgnoreCase));
        double? secondCommuneDistance = null;
        if (communeArg is not null)
        {
            secondCommuneDistance = SimulationReport.ParseSecondCommune(communeArg, out var communeError);
            if (communeError is not null)
            {
                Console.WriteLine(communeError);
                return 1;
            }
        }
        // « colons » : la capitale, associée à la fondation, envoie aussi ses sans-emploi volontaires (28 décembre 2026).
        SimulationReport.Write(content, years, secondCommuneDistance, paths.Report,
            settlers: args.Skip(1).Any(a => a.Equals("colons", StringComparison.OrdinalIgnoreCase)));
        return 0;
    case "chaines":
        // La carte des chaînes, jeu et plan (30 novembre 2026) ; « chaines editer » : l'éditeur servi en local (1er décembre 2026).
        // « chaines lot fichier.json » : une suite de demandes au jeu, comme celles de la carte, en une fois.
        if (args.Length > 2 && args[1].Equals("lot", StringComparison.OrdinalIgnoreCase))
        {
            var lot = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(args[2]))!;
            var result = ChainServer.AddToGame(paths, lot as System.Text.Json.Nodes.JsonObject ?? new System.Text.Json.Nodes.JsonObject { ["commandes"] = lot.DeepClone() },
                withWorkbook: !args.Any(a => a.Equals("sans-tableur", StringComparison.OrdinalIgnoreCase)));
            foreach (var line in result["journal"]!.AsArray()) Console.WriteLine(line);
            foreach (var line in result["erreurs"]!.AsArray()) Console.WriteLine("ERREUR : " + line);
            return result["ok"]!.GetValue<bool>() ? 0 : 1;
        }
        if (args.Skip(1).Any(a => a.Equals("editer", StringComparison.OrdinalIgnoreCase)))
            return ChainServer.Run(paths, openBrowser: !args.Any(a => a.Equals("sans-navigateur", StringComparison.OrdinalIgnoreCase)));
        Console.WriteLine($"Carte des chaînes écrite : {ChainMap.Write(paths)}");
        return 0;
    case "service-commun":
        // Le Service commun (27 décembre 2026) : sans la loi, avec le pain acheté, avec le pain fait par l'État.
        CommonServiceReport.Write(content, args.Skip(1).Select(a => int.TryParse(a, out var y) ? y : 0).FirstOrDefault(y => y > 0, 3));
        return 0;
    case "exil":
        // Le départ d'exil, sans rien faire, mois par mois (décidé le 27 novembre 2026).
        ExileReport.Write(content, args.Skip(1).Select(a => int.TryParse(a, out var y) ? y : 0).FirstOrDefault(y => y > 0, 1));
        return 0;
    default:
        Console.WriteLine("Commandes : generer, appliquer, simuler [années] [commune[=km]] [colons], exil [années], service-commun [années], chaines [editer].");
        return 1;
}

/// <summary>
/// Les chemins des outils : les données du jeu (game/data), et à côté du dossier demos le tableur et le rapport.
/// </summary>
public sealed record ToolPaths(string Data, string Workbook, string Report)
{
    /// <summary>Cherche game/data en remontant depuis le dossier courant (puis depuis celui du programme).</summary>
    public static ToolPaths Find()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
            {
                var data = Path.Combine(directory.FullName, "game", "data");
                if (!Directory.Exists(data))
                    continue;

                // demos/game/data → le dossier qui contient demos.
                var outside = directory.Parent?.FullName ?? directory.FullName;
                return new ToolPaths(data, Path.Combine(outside, "equilibrage demos.xlsx"), Path.Combine(outside, "rapport simulation.html"));
            }
        }

        throw new DirectoryNotFoundException("Dossier game/data introuvable : lancez l'outil depuis le dépôt.");
    }

    public JsonContentSource Content() => new(file => File.ReadAllText(Path.Combine(Data, file)), file => File.ReadAllBytes(Path.Combine(Data, file)));
}

/// <summary>Refait le tableur d'équilibrage depuis les données du jeu.</summary>
public static class WorkbookGenerator
{
    public static void Generate(IContentSource content, string workbookPath)
    {
        var world = PrototypeScenario.Create(content).World;
        using var workbook = new XLWorkbook();
        var catalogueWoodPrice = content.LoadProducts().First(p => p.Id == Energy.DefaultHeating).BasePrice;
        var book = new Book(workbook, world, Balance.Current, catalogueWoodPrice, content.LoadNeeds());
        book.WriteReadMe();
        book.WriteLists();
        book.WriteConstants();
        book.WriteBuildings();
        book.WriteRecipes();
        book.WriteProducts();
        book.WriteNeeds();
        book.WriteStartingGame();
        book.WriteTransitions();
        book.WritePromises(content.LoadPromises());
        book.WriteEngagements(content.LoadEngagements());

        // Les bâtiments et les recettes sont écrits avant les produits (les prix s'y réfèrent), mais rangés après.
        workbook.Worksheet("Produits").Position = 3;
        workbook.Worksheet("Listes").Position = workbook.Worksheets.Count;
        book.ProtectSheets();
        workbook.SaveAs(workbookPath);
    }
}

/// <summary>Écrit les feuilles du tableur et garde l'adresse des cellules utiles aux formules.</summary>
internal sealed class Book(XLWorkbook workbook, World world, BalanceSettings balance, double catalogueWoodPrice,
    IReadOnlyList<NeedDefinition> needs)
{
    private static readonly XLColor InputColor = XLColor.FromHtml("#FFF4C2");
    private static readonly XLColor HeaderColor = XLColor.FromHtml("#DCE6F1");

    // Adresse absolue des constantes, par clé (par exemple « Marge » → Constantes!$B$3).
    private readonly Dictionary<string, string> _constants = [];

    // Feuille Produits : ligne de chaque produit, et plages pour les recherches.
    private readonly Dictionary<string, int> _productRows = [];
    // Plages des identifiants et des prix recalculés : connues dès le départ (une ligne par produit, dans l'ordre du
    // catalogue), car les feuilles Recettes et Bâtiments, écrites avant la feuille Produits, s'en servent déjà.
    private string _productIds => $"Produits!$A$2:$A${world.Products.Count + 1}";
    private string _productPrices => $"Produits!${Letter(Layout.ProductPrice)}$2:${Letter(Layout.ProductPrice)}${world.Products.Count + 1}";

    private const int Materials = Layout.MaxMaterials;

    private static string Letter(int column) => Layout.Letter(column);

    /// <summary>Les titres des colonnes de matières : « Matière 1 », « Quantité 1 », « Matière 2 »…</summary>
    private static IEnumerable<string> MaterialTitles() =>
        Enumerable.Range(1, Materials).SelectMany(m => new[] { $"Matière {m}", $"Quantité {m}" });

    /// <summary>Coût des matières d'une ligne : la somme des quantités par leur prix.</summary>
    private string MaterialCost(int row, Func<int, int> material, Func<int, int> quantity) =>
        string.Join("+", Enumerable.Range(0, Materials).Select(m => $"{Letter(quantity(m))}{row}*{Price($"{Letter(material(m))}{row}")}"));

    // Feuille Besoins : ligne de chaque besoin, et produit principal de chaque besoin.
    private readonly Dictionary<NeedCategory, int> _needRows = [];
    private readonly Dictionary<NeedCategory, string> _mainProductOfNeed = [];

    private static readonly Rank[] Ranks = Labels.Ranks;

    private static string RankName(Rank rank) => Labels.RankName(rank);

    // Nom affiché de chaque besoin (game/data/besoins.json).
    private string NeedName(NeedCategory need) => needs.FirstOrDefault(n => n.Id == need.Id)?.Name ?? need.Id;

    private string C(string key) => _constants[key];

    // TVA des entreprises, État et commune ensemble.
    private string Vat => $"({C("TvaEtat")}+{C("TvaCommune")})";

    private string Price(string productCell) => $"IFERROR(INDEX({_productPrices},MATCH({productCell},{_productIds},0)),0)";

    // Feuille Bâtiments : dernière ligne, pour les recherches par identifiant de type.
    private int _buildingLast;

    // Feuille Recettes : ligne de chaque recette (type, numéro de la recette dans le type).
    private readonly Dictionary<(string TypeId, int Index), int> _recipeRows = [];

    /// <summary>La possession visée par personne d'un besoin durable pour un rang (0 sans réglage).</summary>
    private static double Possession(BalanceSettings balance, Rank rank, NeedCategory need) =>
        balance.PossessionByRank.GetValueOrDefault(rank)?.GetValueOrDefault(need) ?? 0;

    /// <summary>Les réglages de la feuille Constantes que « appliquer » reporte dans equilibrage.json.</summary>
    public static readonly HashSet<string> AppliedConstants =
    [
        "Marge", "Encadrement", "Direction", "MultOuvriers", "MultPI", "MultCadres", "Chauffage", "Eau", "Hiver", "Printemps",
        "Ete", "Automne", "SansEnergie", "ReserveCombustible", "ReserveEntreprise", "ReserveDepart", "EpargneReserve", "ImpotEtat", "ImpotCommune", "Transport",
        "TransportDistance", "TransportMin", "TransportMax", "PollutionLoin", "PollutionDistance", "ExtractionDistance", "ExtractionEcart", "RessortCommune", "CommuneEcart", "RessortPrefecture", "RouteSeuilSentier", "RouteMateriauParKm", "RouteJours",
        "RouteEntretienRoute", "RouteMontee", "RouteBaisseRoute",
        "TransportVitesseSentier", "TransportVitesseRoute", "CapaciteEnvoiNiveau1", "CapaciteEnvoiNiveau2",
        "CapaciteCharrette", "TailleMinimum", "TailleMateriauxMinimum", "DeplacementMateriaux", "DeplacementJours", "JoursStockBatiment", "ZoneRayon", "ZoneDensiteFertile", "ZoneDensiteForet",
        "ZoneDensiteGisement", "TerreUsure", "TerreRepos", "TerrePlancher", "TerreCarre", "TerreRegenerationCout", "TerreRegenerationGain", "TerreRegenerationDuree", "TerreAlerte", "TerreAlerteForte",
        "OutilsParEmploi", "OutilsPenalite", "PossessionRattrapage", "PossessionHabillerOuvriers", "PossessionHabillerPI",
        "PossessionHabillerCadres", "PossessionMeublerOuvriers", "PossessionMeublerPI", "PossessionMeublerCadres",
        "TracePenteMax", "TracePoidsPente", "TraceReutilisation", "TraceCase", "SeuilPollution", "Dotation", "CampLegitimite", "FondationApportMax", "StockFondation", "TvaEtat", "TvaCommune", "LicenciementInvendus", "EmbaucheInvendus", "VitessePublic", "VitesseScop",
        "VitessePrive", "BaisseSalaireScop", "BaisseSalaireScopMax", "LoiRemboursement", "LoiNonVises", "LoiVerrou", "LoiRegalien", "LoiMinimum", "DetteLegitimite", "LegitimiteParMembre", "LoiCoutParMembre", "UsureLegitimite", "BudgetDotationParHabitant", "BudgetChantiers", "BudgetRoutes", "BudgetInvestissements", "BudgetRallonges", "BudgetPrefectureParHabitant", "DotationProjetPlafond", "BudgetVoteBase", "BudgetVoteParMille", "CoutPopulationReference", "CoutEmploisReference", "VenteLegitimite", "RachatDifficulteLegitimite", "RachatLegitimite", "ExpropriationLegitimite",
        "ExtensionPopulation", "ExtensionBatiments", "ExtensionAutonomes", "ExtensionContenues", "ExtensionPartComptee", "ExtensionDistance", "BureaucratieEchelon",
        "PrefectureEmplois", "PrefectureLegitimite", "RattachementLegitimite", "PrefectureMinimum",
        "ExtensionOrganisme", "OrganismeLegitimite", "OrganismeBatimentsParCadre", "OrganismeSalaireCadre", "OrganismeReserveMois",
        "ExilCouverture", "ExilMois", "ExilPrefectures", "ExilCommunes", "ExilUniversites", "PenseeAthanor", "PenseeUniversite", "PenseeFaculte", "RecherchePensee",
        "RechercheJoursMin", "OeuvreRejet", "OeuvreRenoncement", "OeuvreRenoncementBlessure", "EpilogueJaugeHaute", "EpilogueJaugeBasse", "EpilogueAdhesion",
    ];

    /// <summary>Ligne de la recette d'un bâtiment dans la feuille Recettes, ou null si elle n'y est pas.</summary>
    private int? RecipeRowOf(string? typeId, Production? recipe)
    {
        if (typeId is null || recipe is null || !world.BuildingTypes.TryGetValue(typeId, out var type))
            return null;

        var index = type.AvailableRecipes.ToList().FindIndex(r => r.Label == recipe.Value.Label);
        return _recipeRows.TryGetValue((typeId, index), out var row) ? row : null;
    }

    private string BuildingColumn(string column) => $"'Bâtiments'!${column}$2:${column}${_buildingLast}";

    /// <summary>Valeur d'une colonne de la feuille Bâtiments pour un type (par son identifiant).</summary>
    private string Lookup(string typeIdCell, string column) =>
        $"IFERROR(INDEX({BuildingColumn(column)},MATCH({typeIdCell},{BuildingColumn("A")},0)),0)";

    // Colonnes de la feuille Bâtiments : proportion d'emplois et salaire de chaque rang, salaires par emploi productif.
    private static readonly string[] RatioColumns = ["I", "J", "K"];
    private static readonly string[] WageColumns = ["L", "M", "N"];
    private const string WageBillColumn = "O";

    /// <summary>Énergie d'une unité (emploi ou place) sur l'année, pour un bâtiment de la liste 1.</summary>
    private string EnergyPerUnitFormula(int tier, bool constantHeating, string productCell)
    {
        if (tier != 1)
            return "0";

        // Comme le jeu : le bois et l'eau comptent leur chauffage au prix de catalogue du bois, pour éviter une boucle.
        var factor = constantHeating ? "1" : C("FacteurMoyen");
        var fuelPrice = $"IF(OR({productCell}=\"{Energy.DefaultHeating}\",{productCell}=\"{Energy.Water}\"),{C("PrixCatalogueBois")},{C("PrixCombustible")})";
        return $"{C("Chauffage")}*{factor}*{fuelPrice}+IF({productCell}=\"{Energy.Water}\",0,{C("Eau")}*{C("PrixEau")})";
    }

    private static void Header(IXLWorksheet sheet, int row, params string[] titles)
    {
        for (var i = 0; i < titles.Length; i++)
        {
            var cell = sheet.Cell(row, i + 1);
            cell.Value = titles[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = HeaderColor;
            cell.Style.Alignment.WrapText = true;
        }
    }

    /// <summary>Un réglage : une case jaune, la seule modifiable une fois la feuille protégée.</summary>
    private static void Input(IXLCell cell, XLCellValue value)
    {
        cell.Value = value;
        cell.Style.Fill.BackgroundColor = InputColor;
        cell.Style.Protection.Locked = false;
    }

    /// <summary>Un réglage à choisir dans un menu déroulant : une plage de la feuille Listes, ou une liste écrite (« a,b »).</summary>
    private static void Choice(IXLCell cell, string value, string list, bool allowBlank = false)
    {
        Input(cell, value == "" ? Blank.Value : value);
        // Excel refuse une liste écrite de plus de 255 caractères (l'atelier fait plus de vingt produits) : on laisse la
        // case libre, l'application du tableur vérifie la valeur.
        if (!list.StartsWith('=') && list.Length + 2 > 255)
            return;
        var validation = cell.CreateDataValidation();
        validation.List(list.StartsWith('=') ? list[1..] : $"\"{list}\"", true);
        validation.IgnoreBlanks = allowBlank;
        validation.ErrorStyle = XLErrorStyle.Stop;
        validation.ErrorTitle = "Valeur impossible";
        validation.ErrorMessage = "Choisissez une valeur dans le menu déroulant.";
    }

    // Feuille Listes (cachée) : les valeurs des menus déroulants.
    private string _productList = "";
    private string _rankList = "";
    private string _yesNoList = "";
    private string _storageKindList = "";
    private string _ownershipList = "";
    private string _classList = "";

    /// <summary>Écrit la feuille cachée des listes des menus déroulants.</summary>
    public void WriteLists()
    {
        var sheet = workbook.AddWorksheet("Listes");
        string Column(int column, string title, IEnumerable<string> values)
        {
            sheet.Cell(1, column).Value = title;
            var items = values.ToList();
            for (var i = 0; i < items.Count; i++)
                sheet.Cell(i + 2, column).Value = items[i];
            var letter = XLHelper.GetColumnLetterFromNumber(column);
            return $"=Listes!${letter}$2:${letter}${Math.Max(2, items.Count + 1)}";
        }

        _productList = Column(1, "Produits", world.Products.Select(p => p.Id));
        _rankList = Column(2, "Rangs", Ranks.Select(RankName));
        _yesNoList = Column(3, "Oui ou non", [Labels.Yes, Labels.No]);
        _storageKindList = Column(4, "Sortes de stockage", Labels.StorageKinds.Select(Labels.StorageKindName));
        _ownershipList = Column(5, "Propriété", Labels.Ownerships.Select(Labels.OwnershipName));
        _classList = Column(6, "Classes de départ", world.Classes.Select(c => c.Name).Distinct());
        sheet.Visibility = XLWorksheetVisibility.Hidden;
    }

    /// <summary>Protège chaque feuille, sans mot de passe : seules les cases jaunes restent modifiables.</summary>
    public void ProtectSheets()
    {
        foreach (var sheet in workbook.Worksheets)
            sheet.Protect()
                .AllowElement(XLSheetProtectionElements.SelectEverything)
                .AllowElement(XLSheetProtectionElements.FormatColumns)
                .AllowElement(XLSheetProtectionElements.FormatRows)
                .AllowElement(XLSheetProtectionElements.AutoFilter)
                .AllowElement(XLSheetProtectionElements.Sort);
    }

    /// <summary>Renvoie à une cellule de la feuille Recettes, ou écrit la valeur si la recette n'y est pas.</summary>
    private static void SetOrRefer(IXLCell cell, int? recipeRow, string column, double value)
    {
        if (recipeRow is { } row)
            cell.FormulaA1 = $"Recettes!${column}${row}";
        else
            cell.Value = value;
    }

    private static void Finish(IXLWorksheet sheet, int headerRow)
    {
        sheet.SheetView.FreezeRows(headerRow);
        sheet.Columns().AdjustToContents(headerRow, headerRow + 200, 8, 40);
        sheet.Row(headerRow).Height = 32;
    }

    public void WriteReadMe()
    {
        var sheet = workbook.AddWorksheet("Lisez-moi");
        string[] lines =
        [
            "Tableur d'équilibrage de Projet Démos",
            "",
            "Généré depuis les données du jeu (game/data : produits, bâtiments, equilibrage.json, partie-depart.json).",
            "Les cellules jaunes sont des réglages : changez-les pour voir l'effet ; tout le reste se recalcule par formules.",
            "Les mots à choisir (rang, produit, matière, propriétaire, sorte de stockage, oui ou non) ont un menu déroulant.",
            "Les feuilles sont protégées, sans mot de passe : seules les cases jaunes se modifient. Pour changer autre chose,",
            "Révision → Ôter la protection de la feuille (ce qui n'est pas jaune n'est de toute façon pas reporté dans le jeu).",
            "Les colonnes « Clé (ne pas modifier) » servent à retrouver chaque réglage dans les données du jeu.",
            "Après un changement de rang productif ou de produit fabriqué, appliquez puis régénérez pour revoir les proportions et les calculs.",
            "",
            "Trois commandes, à lancer en double-cliquant sur les fichiers .bat du dossier demos :",
            "- appliquer-equilibrage.bat : reporte les cellules jaunes dans le jeu (game/data). Les valeurs sont vérifiées d'abord :",
            "  en cas d'erreur, rien n'est écrit et la feuille et la cellule fautives sont indiquées. Affiche ce qui a changé.",
            "- simuler.bat : simule la partie de départ (3 ans) et ouvre le rapport « rapport simulation.html ».",
            "- generer-equilibrage.bat : refait ce tableur depuis le jeu. Attention : les modifications non appliquées sont perdues.",
            "  Fermez le tableur avant d'appliquer ou de régénérer (et enregistrez-le avant d'appliquer).",
            "- editeur.bat : ouvre l'éditeur de contenu pour créer un produit, une recette, un type de bâtiment ou un besoin ;",
            "  il applique d'abord ce tableur, ajoute l'élément au jeu, puis régénère le tableur (fermez-le avant).",
            "",
            "Feuilles :",
            "- Constantes : marge, salaires, encadrement, énergie, saisons, impôts, réserves…",
            "- Produits : prix recalculé avec la règle des 30 % (salaires, énergie, matières), comparé au prix du jeu ; durée de vie.",
            "- Bâtiments : tous les types du catalogue, avec leurs emplois, coûts, places, stockage et énergie.",
            "- Recettes : chaque recette à plein régime : production, valeur, coûts et bénéfice par jour.",
            "- Besoins : quantités par rang, coût de la vie par jour comparé au salaire de chaque rang.",
            "- Partie de départ : population, emplois des bâtiments de départ, production comparée à la demande.",
            "- Passages : les réglages de la dérive des classes (chômage, crise, propriété, production, école de La Promesse).",
            "- Promesses : les 26 Promesses des exilés (1 à 3 axes) ; leur nom se change dans la colonne jaune.",
            "- Engagements : le catalogue des engagements de La Promesse (texte, acte qui le rompt, difficulté, retenu ou écarté).",
            "",
            "Les prix recalculés suivent les mêmes règles que le jeu ; la colonne Écart doit rester à 0 tant que rien n'est changé.",
            "Le jeu recalcule ses prix à partir des réglages : après « appliquer », régénérez pour voir les nouveaux prix du jeu.",
        ];
        for (var i = 0; i < lines.Length; i++)
            sheet.Cell(i + 1, 1).Value = lines[i];
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 14;
        sheet.Column(1).Width = 110;
    }

    public void WriteConstants()
    {
        var sheet = workbook.AddWorksheet("Constantes");
        Header(sheet, 1, "Réglage", "Valeur", "Explication", "Clé (ne pas modifier)");

        var averageRent = world.Structures.Values.Where(s => s.HousingPlaces > 0) is var housing && housing.Sum(s => s.HousingPlaces) > 0
            ? housing.Sum(s => s.HousingPlaces * s.DailyRent) / housing.Sum(s => s.HousingPlaces)
            : 0;

        (string Key, string Label, object Value, string Note)[] rows =
        [
            ("Marge", "Marge", balance.Margin, "Bénéfice d'un bâtiment de référence à plein régime : fixe les prix."),
            ("Encadrement", "Encadrement par emploi (par défaut)", balance.SupervisorsPerJob, "Pour un bâtiment sans proportions propres ; voir la feuille Bâtiments."),
            ("Direction", "Direction par emploi (par défaut)", balance.DirectorsPerJob, "Pour un bâtiment sans proportions propres."),
            ("MultOuvriers", "Multiplicateur de salaire : ouvriers (par défaut)", balance.WageMultipliers[Rank.Workers], "Pour un bâtiment sans salaires propres ; voir la feuille Bâtiments."),
            ("MultPI", "Multiplicateur de salaire : prof. intermédiaires (par défaut)", balance.WageMultipliers[Rank.Intermediate], ""),
            ("MultCadres", "Multiplicateur de salaire : cadres (par défaut)", balance.WageMultipliers[Rank.Executives], ""),
            ("Chauffage", "Chauffage par emploi ou place et par jour", balance.HeatingPerUnit, "Bois ou charbon, au printemps et en automne."),
            ("Eau", "Eau par emploi ou place et par jour", balance.WaterPerUnit, ""),
            ("Hiver", "Chauffage en hiver (×)", balance.HeatingBySeason[Season.Winter], ""),
            ("Printemps", "Chauffage au printemps (×)", balance.HeatingBySeason[Season.Spring], ""),
            ("Ete", "Chauffage en été (×)", balance.HeatingBySeason[Season.Summer], ""),
            ("Automne", "Chauffage en automne (×)", balance.HeatingBySeason[Season.Autumn], ""),
            ("FacteurMoyen", "Chauffage moyen sur l'année (×)", "=MOYENNE", "Calculé."),
            ("SansEnergie", "Activité sans énergie", balance.OutputWithoutEnergy, "Part de l'activité gardée sans chauffage ni eau."),
            ("ReserveCombustible", "Réserve de combustible (jours)", balance.FuelReserveDays, "Jours de chauffage normal gardés dans chaque bâtiment."),
            ("ReserveEntreprise", "Réserve des entreprises (jours)", balance.CompanyReserveDays, "Jours de salaires et d'énergie gardés en caisse ; au-delà, tout va aux propriétaires."),
            ("ReserveDepart", "Réserve de départ des entreprises (jours)", balance.StartingReserveDays,
                "Prise aux propriétaires au début de la partie ; une entreprise ne rouvre que les postes que sa caisse paie ce nombre de jours."),
            ("EpargneReserve", "Part du bénéfice mise en réserve", balance.ReserveSavingsShare,
                "Tant que la réserve n'est pas pleine ; le reste va aux propriétaires. 1 : tout est gardé jusqu'à la remplir."),
            ("ImpotEtat", "Impôt d'État (par jour)", balance.StateTaxRate, "Part de la richesse versée chaque jour au trésor."),
            ("ImpotCommune", "Impôt communal (par jour)", balance.CommuneTaxRate, "Part de la richesse versée chaque jour à la caisse de la commune."),
            ("TvaEtat", "TVA des entreprises : État", balance.VatStateRate,
                "Part de la valeur ajoutée (ventes moins matières) des entreprises privées et des SCOP versée au trésor. Les prix l'incluent."),
            ("TvaCommune", "TVA des entreprises : commune", balance.VatCommuneRate, "Part versée à la caisse de la commune."),
            ("Transport", "Perte en route entre communes", balance.TransportLoss,
                "À la distance de référence, ou si une commune n'a pas de position sur la carte."),
            ("TransportDistance", "Transport : distance de référence (km)", balance.TransportReferenceDistance,
                "Perte = perte en route × (0,5 + 0,5 × distance ÷ cette distance), entre le minimum et le maximum."),
            ("TransportMin", "Transport : perte minimale", balance.TransportLossMin, "Entre deux communes distinctes, même voisines."),
            ("TransportMax", "Transport : perte maximale", balance.TransportLossMax, "Même entre communes très éloignées."),
            ("PollutionLoin", "Part de la pollution des autres communes", balance.DistantPollutionShare, "Au contact (distance nulle)."),
            ("PollutionDistance", "Pollution : distance de dispersion (km)", balance.PollutionDispersionDistance,
                "À cette distance, la part reçue est divisée par 2 : part ÷ (1 + (distance ÷ cette distance)²)."),
            ("ExtractionDistance", "Extraction : distance maximale à la commune (km)", balance.ExtractionMaxDistance,
                "Un bâtiment d'extraction se pose sur une zone de la carte qui correspond, à cette distance de sa commune au plus."),
            ("ExtractionEcart", "Extraction : distance minimale à une commune ou un autre bâtiment (km)", balance.ExtractionMinDistance,
                "Pour que l'icône du bâtiment ne soit pas cachée sur la carte ; le départ le pose à cette distance au moins."),
            ("RessortCommune", "Ressort d'une commune : rayon (km)", balance.CommuneJurisdictionRadius,
                "Le territoire qu'une commune tient autour d'elle (dessiné sur la carte)."),
            ("CommuneEcart", "Fondation : distance minimale à une autre commune (km)", balance.CommuneMinDistance,
                "Une commune ne se fonde pas plus près d'une autre (deux ressorts de commune)."),
            ("RessortPrefecture", "Ressort d'une préfecture : rayon autour du chef-lieu (km)", balance.PrefectureJurisdictionRadius,
                "S'ajoute aux ressorts des communes de la préfecture."),
            ("RouteSeuilSentier", "Routes : trafic d'un mois pour un sentier", balance.RoadTrailTraffic,
                "Produits échangés en un mois entre deux lieux (dans les deux sens). Le trafic crée les sentiers, gratuits et sans entretien ; le joueur en fait des routes."),
            (Layout.RoadMaterialKey, "Routes : matériau d'un chantier de route", balance.RoadMaterial,
                "Pris comme pour un bâtiment dans la commune qui fait le chantier ; les achats sont payés par la structure qui paie la route."),
            ("RouteMateriauParKm", "Routes : matériau d'un chantier de route (par km)", balance.RoadMaterialPerKm,
                "Par km de longueur comptée avec la montée."),
            ("RouteJours", "Routes : durée d'un chantier de route (jours)", balance.RoadDays,
                "Plus le trajet des matériaux venus d'une autre commune ; la liaison reste un sentier pendant le chantier."),
            ("RouteEntretienRoute", "Routes : entretien d'une route (par km et par an)", balance.RoadRoadUpkeep,
                "Payé par la plus petite structure qui contient les deux lieux (commune, préfecture, sinon l'État) ; impayé, la route redevient un sentier."),
            ("RouteMontee", "Routes : km comptés par mètre de montée", balance.RoadClimbLength,
                "Chantier et entretien suivent la longueur plus la montée × ce chiffre."),
            ("RouteBaisseRoute", "Routes : perte de transport retirée sur une route", balance.RoadRoadLossCut, ""),
            ("TransportVitesseSentier", "Transport : km par jour sans liaison ou sur un sentier", balance.TransportSpeedTrail,
                "Durée d'un trajet entre communes : distance ÷ vitesse, arrondie au jour supérieur, au moins 1 jour."),
            ("TransportVitesseRoute", "Transport : km par jour sur une route", balance.TransportSpeedRoad, ""),
            ("CapaciteEnvoiNiveau1", "Transport : capacité d'envoi par jour (grenier, entrepôt, silo)", balance.ShippingCapacityLevel1,
                "Unités envoyées par jour vers les autres communes, par bâtiment logistique de niveau 1."),
            ("CapaciteEnvoiNiveau2", "Transport : capacité d'envoi par jour (dépôt logistique)", balance.ShippingCapacityLevel2,
                "Par bâtiment logistique de niveau 2 ou plus."),
            ("CapaciteCharrette", "Transport : capacité d'envoi par jour d'une charrette", balance.CartCapacity,
                "S'ajoute à celle des bâtiments logistiques, pour chaque charrette gardée par la commune."),
            ("TailleMinimum", "Taille d'un bâtiment : emplois ou places au moins", balance.BuildingMinUnits,
                "Le joueur choisit une taille de 10 % à 100 % du type ; emplois, places, stockage et coût suivent."),
            ("TailleMateriauxMinimum", "Taille d'un bâtiment : matériaux au moins", balance.BuildingMinMaterials, ""),
            ("DeplacementMateriaux", "Déplacer un bâtiment d'extraction : part des matériaux de sa construction", balance.MoveMaterialShare,
                "Le coût de transfert, à taille égale (25 % décidé le 29 novembre 2026)."),
            ("DeplacementJours", "Déplacer un bâtiment d'extraction : jours d'arrêt", balance.MoveDays,
                "Sans production, salaires payés ; plus le trajet des matériaux venus d'une autre commune."),
            ("JoursStockBatiment", "Stock propre d'un bâtiment de production (jours de production)", balance.OwnStockDays, "Chaque bâtiment qui produit garde sa production jusqu'à ce nombre de jours à plein régime, dans le stockage de sa commune."),
            ("ZoneRayon", "Zones : rayon où l'on compte la surface de la zone (km)", balance.ZoneRadius,
                "Autour d'un bâtiment d'extraction ; les emplois de tous les bâtiments de la zone dans ce rayon se partagent la surface."),
            ("ZoneDensiteFertile", "Zones : emplois par km² sur une terre fertile", balance.ZoneDensityFertile, ""),
            ("ZoneDensiteForet", "Zones : emplois par km² dans une forêt", balance.ZoneDensityForest, ""),
            ("ZoneDensiteGisement", "Zones : emplois par km² sur un gisement (pierre, charbon, fer)", balance.ZoneDensityDeposit, ""),
            ("TerreUsure", "Usure des terres : état perdu par an sur une terre entièrement occupée", balance.LandYearlyWear,
                "Forêts et terres fertiles, en proportion de la part occupée (emplois posés ÷ emplois possibles). Proposition du 28 décembre 2026. Les prix du tableur comptent une terre intacte."),
            ("TerreRepos", "Usure des terres : état regagné par an sans bâtiment", balance.LandYearlyRest, "Proposition."),
            ("TerrePlancher", "Usure des terres : état le plus bas", balance.LandFloor, "L'état multiplie la production. Proposition."),
            ("TerreCarre", "Usure des terres : côté des carrés qui gardent l'état (km)", balance.LandCellSize, "L'état d'un bâtiment est la moyenne de ses carrés."),
            ("TerreRegenerationCout", "Régénérer une terre : légitimité EC", balance.LandRegenerationCost, "À crédit jusqu'à la dette permise. Proposition."),
            ("TerreRegenerationGain", "Régénérer une terre : état regagné en tout", balance.LandRegenerationGain, "Proposition."),
            ("TerreRegenerationDuree", "Régénérer une terre : durée (années)", balance.LandRegenerationYears, "Proposition."),
            ("TerreAlerte", "Usure des terres : alerte « usée » à cet état", balance.LandAlertThreshold, ""),
            ("TerreAlerteForte", "Usure des terres : alerte « très usée » à cet état", balance.LandCriticalThreshold, ""),
            ("OutilsParEmploi", "Outils visés par emploi productif", balance.ToolsPerJob,
                "Pour chaque bâtiment qui a une recette ; durée d'usage des outils : feuille Produits."),
            ("OutilsPenalite", "Production perdue sans aucun outil", balance.ToolShortagePenalty,
                "En proportion de la part d'outils qui manque au bâtiment."),
            ("PossessionRattrapage", "Objets durables : part du manque comblée par jour", balance.PossessionCatchUp,
                "En plus de l'usure, rachetée chaque jour."),
            ("PossessionHabillerOuvriers", "S'habiller : possession visée par ouvrier", Possession(balance, Rank.Workers, NeedCategory.Clothing),
                "Objets durables : le besoin est couvert dans la mesure où le stock du groupe atteint cette possession."),
            ("PossessionHabillerPI", "S'habiller : possession visée par profession intermédiaire", Possession(balance, Rank.Intermediate, NeedCategory.Clothing), ""),
            ("PossessionHabillerCadres", "S'habiller : possession visée par cadre", Possession(balance, Rank.Executives, NeedCategory.Clothing), ""),
            ("PossessionMeublerOuvriers", "Se meubler : possession visée par ouvrier", Possession(balance, Rank.Workers, NeedCategory.Furniture), ""),
            ("PossessionMeublerPI", "Se meubler : possession visée par profession intermédiaire", Possession(balance, Rank.Intermediate, NeedCategory.Furniture), ""),
            ("PossessionMeublerCadres", "Se meubler : possession visée par cadre", Possession(balance, Rank.Executives, NeedCategory.Furniture), ""),
            ("TracePenteMax", "Tracé : pente maximale (%)", balance.RoadMaxSlope, "Au-delà, le tracé contourne."),
            ("TracePoidsPente", "Tracé : poids de la pente", balance.RoadSlopeWeight, "Un pas coûte sa longueur × (1 + ce poids × la pente en %)."),
            ("TraceReutilisation", "Tracé : prix d'un pas sur une voie existante", balance.RoadReuseFactor,
                "Part du prix normal : le réseau se ramifie."),
            ("TraceCase", "Tracé : taille d'une case (km)", balance.RoadGridCell, "La grille posée sur la carte d'altitude."),
            ("SeuilPollution", "Seuil de pollution (par habitant et par jour)", balance.PollutedThreshold, ""),
            ("Dotation", "Dotation d'une nouvelle commune (jours)", balance.FoundingGrantDays, "Jours de salaires du camp de base."),
            ("ExilCouverture", "Sortir de l'exil : couverture de se nourrir, se loger, se distraire", balance.ExileCoverage, "Moyenne du mois, pour toute la population."),
            ("ExilMois", "Sortir de l'exil : mois de suite", balance.ExileMonths, "Mois de suite où les trois besoins sont couverts."),
            ("ExilPrefectures", "Sortir de l'exil : préfectures", balance.ExilePrefectures, "Au moins."),
            ("ExilCommunes", "Sortir de l'exil : communes", balance.ExileCommunes, "Au moins."),
            ("ExilUniversites", "Sortir de l'exil : facultés ou universités", balance.ExileUniversities, "Au moins ; une université compte comme une faculté."),
            ("PenseeAthanor", "Recherche : pensée par jour de l'Athanor", balance.AthanorThought, "× la satisfaction des besoins × l'adhésion, sous le plafond."),
            ("PenseeUniversite", "Recherche : pensée par jour d'une université", balance.UniversityThought, "S'ajoute à celle de l'Athanor."),
            ("PenseeFaculte", "Recherche : pensée par jour d'une faculté", balance.FacultyThought, "S'ajoute à celle de l'Athanor."),
            ("RecherchePensee", "Recherche : points de pensée de toute la recherche", balance.ResearchThought, "Une question à chaque quart."),
            ("RechercheJoursMin", "Recherche : durée la plus courte (jours)", balance.ResearchMinDays, "Le plafond de vitesse : points ÷ jours par jour au plus."),
            ("OeuvreRejet", "Grand Œuvre : adhésion perdue par les classes qui le rejettent", balance.GreatWorkRejectionLoss, "Au choix ; revient comme la méfiance."),
            ("OeuvreRenoncement", "Grand Œuvre : adhésion perdue au renoncement", balance.GreatWorkRenounceLoss, "Par les classes qui l'avaient accepté."),
            ("OeuvreRenoncementBlessure", "Grand Œuvre : blessure de la jauge au renoncement", balance.GreatWorkRenounceWound, "Elle guérit comme une trahison."),
            ("EpilogueJaugeHaute", "Épilogue : jauge de l'Œuvre accompli dans l'esprit de la promesse", balance.EpilogueHighGauge, "Au moins."),
            ("EpilogueJaugeBasse", "Épilogue : jauge sous laquelle c'est un Œuvre de pierre", balance.EpilogueLowGauge, ""),
            ("EpilogueAdhesion", "Épilogue : adhésion de toute la nation", balance.EpilogueAdhesion, "Adhésion moyenne au moins."),
            ("CampLegitimite", "Fondation : légitimité d'un camp de base", balance.BaseCampLegitimacyCost, "En légitimité PO (fonder dégrade la terre), × la taille de la nation (CoutPopulationReference) et le défrichement voté."),
            ("FondationApportMax", "Fondation : part de sa caisse qu'une commune associée peut apporter", balance.FoundingPartnerMaxShare, "0,25 = 25 % (proposition). Cet argent réduit la dotation prise au poste Investissements."),
            ("UsureLegitimite", "Légitimité : usure par an", balance.LegitimacyYearlyErosion, "Part du stock positif de chaque pôle perdue en un an (un douzième chaque mois) ; une dette ne s'use pas."),
            ("BudgetDotationParHabitant", "Budget de départ : dotations aux communes (par habitant et par an)", balance.BudgetGrantPerResident, "Versées le 1er de chaque mois : un douzième × les habitants de chaque commune."),
            ("BudgetChantiers", "Budget de départ : chantiers (par an)", balance.BudgetConstruction, "Les matériaux achetés pour construire."),
            ("BudgetRoutes", "Budget de départ : routes (par an)", balance.BudgetRoads, "Construction et entretien des liaisons payées par l'État."),
            ("BudgetInvestissements", "Budget de départ : investissements (par an)", balance.BudgetInvestment, "Dotation de fondation d'une commune, rachat d'une nationalisation, prêts aux communes."),
            ("BudgetRallonges", "Budget de départ : rallonges de dotation (par an)", balance.BudgetSupplements, "Suppléments accordés à des communes pauvres ; au-delà, pris sur les dotations."),
            ("BudgetPrefectureParHabitant", "Budget de départ : dotation des préfectures (par habitant et par an)", balance.BudgetPrefecturePerResident, "Versée chaque mois à la caisse de chaque préfecture au siège bâti : un douzième × les habitants de ses communes (proposition)."),
            ("DotationProjetPlafond", "Dotation de projet : part la plus grande payée par l'État", balance.ProjectGrantMaxShare, "Part des achats d'un chantier communal (0,8 = 80 %), quand la caisse de la commune ne suffit pas."),
            ("BudgetVoteBase", "Vote du budget : coût de base d'un poste qui augmente", balance.BudgetVoteBaseCost, "En légitimité du pôle du poste."),
            ("BudgetVoteParMille", "Vote du budget : légitimité par 1 000 d'augmentation", balance.BudgetVoteCostPerThousand, "S'ajoute au coût de base."),
            ("CoutPopulationReference", "Coûts fixes : population de référence", balance.LegitimacyCostReferencePopulation,
                "Fonder et rattacher coûtent leur coût de base × population de la nation ÷ cette valeur (au moins ×1) ; une préfecture, selon les habitants qu'elle regroupe."),
            ("CoutEmploisReference", "Coûts fixes : emplois de référence d'un bâtiment", balance.LegitimacyCostReferenceJobs,
                "Vendre ou nationaliser coûte son coût de base × emplois du bâtiment ÷ cette valeur (au moins le coût minimal d'une brique)."),
            ("VenteLegitimite", "Vente au privé : légitimité LI", balance.SaleLegitimacyCost, "Pour un bâtiment de référence."),
            ("RachatDifficulteLegitimite", "Rachat d'une entreprise en difficulté : légitimité CO", balance.NationalizationStrugglingLegitimacyCost, "Pour un bâtiment de référence."),
            ("RachatLegitimite", "Rachat d'une entreprise qui marche : légitimité CO", balance.NationalizationThrivingLegitimacyCost, "Pour un bâtiment de référence."),
            ("ExpropriationLegitimite", "Expropriation : légitimité CO", balance.ExpropriationLegitimacyCost, "Pour un bâtiment de référence."),
            ("StockFondation", "Réserve de chantier d'une commune à sa fondation", balance.FoundingMaterials, "Matériaux de construction, hors stockage : pour ses premiers chantiers (et ceux de la première commune)."),
            ("LicenciementInvendus", "Licenciement : invendus (jours de production)", balance.LayoffUnsoldDays,
                "Au changement de mois, une entreprise licencie si ses invendus dépassent ce nombre de jours de production."),
            ("EmbaucheInvendus", "Embauche : invendus (jours de production)", balance.HireUnsoldDays,
                "Elle réembauche si ses invendus sont en dessous, et si elle paie tous ses salaires."),
            ("VitessePublic", "Licenciement ou embauche par mois : public", balance.JobChangePerMonth[Ownership.Public], "Part de la capacité du bâtiment (au moins un poste)."),
            ("VitesseScop", "Licenciement ou embauche par mois : SCOP", balance.JobChangePerMonth[Ownership.Cooperative], ""),
            ("VitessePrive", "Licenciement ou embauche par mois : privé", balance.JobChangePerMonth[Ownership.Private], ""),
            ("BaisseSalaireScop", "Baisse des salaires d'une SCOP par mois", balance.CooperativeWageCutStep, "Avant de licencier, une SCOP en difficulté baisse ses salaires."),
            ("BaisseSalaireScopMax", "Baisse maximale des salaires d'une SCOP", balance.CooperativeWageCutMax, "Au-delà, elle licencie."),
            ("LegitimiteParMembre", "Légitimité produite par membre et par jour", balance.LegitimacyPerMemberPerDay,
                "Par membre qui accepte une brique de loi (0,0001 : 1 point par jour pour 10 000 membres)."),
            ("LoiCoutParMembre", "Lois : taux du coût par membre et par jour", balance.LawCostPerMemberPerDay,
                "Coût d'une brique = membres × ce taux × jours de remboursement × écart × poids ; au-dessus de la production, une loi se rembourse plus lentement."),
            ("LoiRemboursement", "Lois : jours de remboursement", balance.LawPaybackDays,
                "Une brique de loi coûte de quoi être remboursée en ce nombre de jours si tous les membres touchés l'acceptaient."),
            ("LoiNonVises", "Lois : poids des membres non visés", balance.UntargetedMemberWeight,
                "Membres du niveau que le sujet d'une brique ne vise pas (les visés comptent pour 1)."),
            ("LoiVerrou", "Lois : coût d'une brique verrouillée (×)", balance.LockedBrickCostFactor, ""),
            ("LoiRegalien", "Lois : coût d'un domaine régalien sous l'État (×)", balance.RegalianCostFactor, ""),
            ("LoiMinimum", "Lois : coût minimal d'une brique", balance.MinimumBrickCost, "En points de légitimité."),
            ("DetteLegitimite", "Lois : dette de légitimité permise par pôle", balance.LegitimacyMaxDebt,
                "Voter à crédit : un pôle peut descendre jusqu'à −cette valeur ; les classes qui acceptent la loi remboursent la dette."),
            ("ExtensionPopulation", "Extension : capacité en population comptée", balance.ExtensionPopulationCapacity,
                "Charge 1 : au-delà, l'efficacité de l'entité baisse (efficacité = 1 / charge)."),
            ("ExtensionBatiments", "Extension : capacité en bâtiments directs", balance.ExtensionBuildingCapacity, "Bâtiments publics gérés en direct par l'entité."),
            ("ExtensionAutonomes", "Extension : poids d'un bâtiment autonome", balance.ExtensionAutonomousWeight, "SCOP et privé, par rapport à un bâtiment public."),
            ("ExtensionContenues", "Extension : poids des entités contenues", balance.ExtensionChildWeight, "Part de leur charge hors population."),
            ("ExtensionPartComptee", "Extension : part de population comptée en remontant", balance.ExtensionCountedShare,
                "Une préfecture ou l'État compte cette part de ce que comptent ses entités, en cascade."),
            ("ExtensionDistance", "Extension : km pour 1 point de charge", balance.ExtensionDistancePerLoad,
                "Somme des distances entre le chef-lieu (la capitale pour l'État) et les entités contenues, divisée par ce nombre."),
            ("BureaucratieEchelon", "Bureaucratie : perte par échelon", balance.BureaucracyLossPerLevel, "Par préfecture traversée."),
            ("PrefectureEmplois", "Préfecture : emplois par entité contenue", balance.PrefectureJobsPerEntity,
                "S'ajoutent aux emplois du type Préfecture (professions intermédiaires)."),
            ("PrefectureLegitimite", "Préfecture : légitimité pour la fonder", balance.PrefectureLegitimacyCost, "Dans un pôle choisi par le joueur."),
            ("RattachementLegitimite", "Préfecture : légitimité pour rattacher une entité", balance.AttachLegitimacyCost,
                "Gratuit pour les entités choisies à la fondation."),
            ("PrefectureMinimum", "Préfecture : entités minimum à regrouper", balance.PrefectureMinimumMembers, "Communes ou préfectures."),
            ("ExtensionOrganisme", "Extension : poids d'un bâtiment confié à un organisme", balance.ExtensionOrganizedWeight,
                "Par rapport à un bâtiment public géré en direct, quand la direction de l'organisme est au complet (proposition)."),
            ("OrganismeLegitimite", "Organisme : légitimité CO pour le créer", balance.OrganizationLegitimacyCost, "Proposition."),
            ("OrganismeBatimentsParCadre", "Organisme : bâtiments gérés par cadre", balance.OrganizationBuildingsPerDirector, "Au moins un cadre (proposition)."),
            ("OrganismeSalaireCadre", "Organisme : salaire d'un cadre de sa direction (par jour)", balance.OrganizationDirectorWage, "Proposition."),
            ("OrganismeReserveMois", "Organisme : mois de dépenses que sa caisse peut garder", balance.OrganizationReserveMonths,
                "Au-delà, son budget n'est plus versé ; jamais moins d'un mois de budget (proposition)."),
            ("ServiceCommunSurplus", "Service commun : surplus de production au départ", balance.CommonServiceSurplus, "0,1 = 10 % de plus que les besoins (proposition)."),
            ("ServiceCommunSurplusMax", "Service commun : surplus de production maximum", balance.CommonServiceSurplusMax, "Ce que le joueur peut choisir (proposition)."),
            ("PrixCombustible", "Prix du combustible de référence (bois)", world.PriceOf(Energy.DefaultHeating), "Prix du jeu ; sert au coût du chauffage."),
            ("PrixEau", "Prix de l'eau", world.PriceOf(Energy.Water), "Prix du jeu ; sert au coût de l'eau."),
            ("PrixCatalogueBois", "Prix de catalogue du bois", catalogueWoodPrice,
                "Le bois et l'eau comptent leur chauffage à ce prix, comme le jeu (pour éviter une boucle de calcul)."),
            ("LoyerMoyen", "Loyer moyen d'une place (partie de départ)", averageRent, "Sert au coût du logement dans la feuille Besoins."),
        ];

        for (var i = 0; i < rows.Length; i++)
        {
            var (key, label, value, note) = rows[i];
            var row = i + 2;
            sheet.Cell(row, 1).Value = label;
            if (key == "FacteurMoyen")
                sheet.Cell(row, 2).FormulaA1 = $"AVERAGE({C("Hiver")},{C("Printemps")},{C("Ete")},{C("Automne")})";
            else if (key == Layout.RoadMaterialKey)
                Choice(sheet.Cell(row, 2), (string)value, _productList);
            else if (AppliedConstants.Contains(key))
                Input(sheet.Cell(row, 2), Convert.ToDouble(value));
            else
                sheet.Cell(row, 2).Value = Convert.ToDouble(value);
            sheet.Cell(row, 3).Value = note;
            sheet.Cell(row, 4).Value = key;
            _constants[key] = $"Constantes!$B${row}";
        }

        Finish(sheet, 1);
    }

    public void WriteProducts()
    {
        var sheet = workbook.AddWorksheet("Produits");
        Header(sheet, 1, ["Id", "Nom", "Besoin", "Stockable", "Durée de vie (jours)", "Bâtiment de référence", "Liste",
            "Rang productif", "Salaires par emploi productif (feuille Bâtiments)", "Production par travailleur", .. MaterialTitles(),
            "Coût salarial par emploi", "Énergie par emploi", "Coût des matières", "Prix recalculé", "Prix du jeu", "Écart",
            Layout.ProductUsageHeader]);

        // Colonnes après les matières : coûts par emploi, coût des matières, prix recalculé, prix du jeu, écart.
        const int wages = Layout.ProductWages, energy = wages + 1, materials = wages + 2, price = Layout.ProductPrice, game = price + 1, gap = price + 2;
        string At(int column, int row) => $"{Letter(column)}{row}";

        var products = world.Products;
        for (var i = 0; i < products.Count; i++)
            _productRows[products[i].Id] = i + 2;
        var last = products.Count + 1;

        foreach (var product in products)
        {
            var row = _productRows[product.Id];
            sheet.Cell(row, 1).Value = product.Id;
            sheet.Cell(row, 2).Value = product.Name;
            sheet.Cell(row, 3).Value = product.Need is { } need ? NeedName(need) : "";
            sheet.Cell(row, 4).Value = product.Stockable ? "oui" : "non";
            if (product.ShelfLifeDays is { } life)
                Input(sheet.Cell(row, 5), life);
            // Durée d'usage d'un objet durable (décidé le 20 novembre 2026) : case vide pour ce qui se consomme.
            if (product.UsageDays is { } usage)
                Input(sheet.Cell(row, Layout.ProductUsage), usage);
            else
                Input(sheet.Cell(row, Layout.ProductUsage), Blank.Value);
            sheet.Cell(row, game).Value = world.PriceOf(product.Id);

            if (Pricing.ReferenceFor(product.Id, world.BuildingTypes.Values) is not { } reference)
            {
                sheet.Cell(row, 6).Value = "—";
                sheet.Cell(row, price).FormulaA1 = At(game, row);
                sheet.Cell(row, gap).FormulaA1 = $"{At(price, row)}-{At(game, row)}";
                continue;
            }

            var (type, recipe) = reference;
            sheet.Cell(row, 6).Value = type.Id;
            sheet.Cell(row, 7).Value = type.Tier;
            sheet.Cell(row, 8).Value = RankName(type.MainRank);
            sheet.Cell(row, 9).FormulaA1 = Lookup($"F{row}", WageBillColumn);

            // La production et les matières se règlent dans la feuille Recettes : on y renvoie.
            var recipeRow = RecipeRowOf(type.Id, recipe);
            sheet.Cell(row, 10).FormulaA1 = recipeRow is { } r ? $"Recettes!$H${r}" : recipe.QuantityPerWorker.ToString(System.Globalization.CultureInfo.InvariantCulture);
            for (var m = 0; m < Math.Min(Materials, recipe.Materials.Count); m++)
            {
                sheet.Cell(row, Layout.ProductMaterial(m)).Value = recipe.Materials[m].ProductId;
                sheet.Cell(row, Layout.ProductQuantity(m)).FormulaA1 = recipeRow is { } rr
                    ? $"Recettes!${Letter(Layout.RecipeQuantity(m))}${rr}"
                    : recipe.Materials[m].Quantity.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            sheet.Cell(row, wages).FormulaA1 = $"I{row}";
            sheet.Cell(row, energy).FormulaA1 = EnergyPerUnitFormula(type.Tier, type.ConstantHeating, $"A{row}");
            sheet.Cell(row, materials).FormulaA1 = MaterialCost(row, Layout.ProductMaterial, Layout.ProductQuantity);
            // Le prix inclut la TVA, payée sur la valeur ajoutée (prix moins matières) ; la marge se calcule hors taxes.
            sheet.Cell(row, price).FormulaA1 = $"(1+{C("Marge")})*(({At(wages, row)}+{At(energy, row)})/J{row}/(1-{Vat})+{At(materials, row)})";
            sheet.Cell(row, gap).FormulaA1 = $"{At(price, row)}-{At(game, row)}";
        }

        sheet.Range(2, wages, last, gap).Style.NumberFormat.Format = "0.00";
        Finish(sheet, 1);
    }

    public void WriteBuildings()
    {
        var sheet = workbook.AddWorksheet("Bâtiments");
        Header(sheet, 1, "Id", "Nom", "Catégorie", "Niveau", "Liste", "Chauffage constant", "Rang productif", "Emplois productifs",
            "Ouvriers par emploi productif", "Prof. intermédiaires par emploi productif", "Cadres par emploi productif",
            "Salaire : ouvriers", "Salaire : prof. intermédiaires", "Salaire : cadres", "Salaires par emploi productif",
            "Emplois d'ouvriers", "Emplois de prof. intermédiaires", "Emplois de cadres", "Salaires par jour",
            "Places de logement", "Loyer par place", "Places d'élèves", "Frais par élève", "Stockage", "Sorte de stockage",
            "Pollution par travailleur", "Unités d'énergie", "Chauffage par jour (moyen)", "Eau par jour", "Recettes", "Produit stocké (stockage spécifique)",
            "Matériau de construction", "Quantité de construction", "Durée de construction (jours)", "Coût de construction (au prix du marché)",
            "Deuxième matériau de construction", "Quantité du deuxième matériau", "Qualité des logements (0 à 1)");

        var types = world.BuildingTypes.Values.OrderBy(t => t.Category).ThenBy(t => t.Level).ToList();
        _buildingLast = types.Count + 1;
        var row = 2;
        foreach (var type in types)
        {
            sheet.Cell(row, 1).Value = type.Id;
            sheet.Cell(row, 2).Value = type.Name;
            sheet.Cell(row, 3).Value = type.Category;
            sheet.Cell(row, 4).Value = type.Level;
            Input(sheet.Cell(row, 5), type.Tier);
            Choice(sheet.Cell(row, 6), type.ConstantHeating ? Labels.Yes : Labels.No, _yesNoList);
            Choice(sheet.Cell(row, 7), RankName(type.MainRank), _rankList);
            Input(sheet.Cell(row, 8), type.Jobs);
            for (var r = 0; r < Ranks.Length; r++)
            {
                // Le rang productif compte 1 par emploi productif ; les autres rangs se règlent.
                var ratio = Staffing.RatioOf(type.MainRank, type.StaffRatios, Ranks[r]);
                if (Ranks[r] == type.MainRank)
                    sheet.Cell(row, 9 + r).Value = ratio;
                else
                    Input(sheet.Cell(row, 9 + r), ratio);
                Input(sheet.Cell(row, 12 + r), Staffing.WageOf(type.DailyWage, type.Wages, Ranks[r]));
                sheet.Cell(row, 16 + r).FormulaA1 = $"H{row}*{RatioColumns[r]}{row}";
            }

            sheet.Cell(row, 15).FormulaA1 = $"I{row}*L{row}+J{row}*M{row}+K{row}*N{row}";
            sheet.Cell(row, 19).FormulaA1 = $"H{row}*O{row}";
            Input(sheet.Cell(row, 20), type.HousingPlaces);
            Input(sheet.Cell(row, 21), type.DailyRent);
            Input(sheet.Cell(row, 22), type.SchoolPlaces);
            Input(sheet.Cell(row, 23), type.DailyTuition);
            Input(sheet.Cell(row, 24), type.StorageCapacity);
            Choice(sheet.Cell(row, 25), Labels.StorageKindName(type.StorageKind), _storageKindList);
            Choice(sheet.Cell(row, 31), type.StorageProductId ?? "", _productList, allowBlank: true);
            Input(sheet.Cell(row, 26), type.PollutionPerWorker);
            sheet.Cell(row, 27).FormulaA1 = $"H{row}+T{row}+V{row}";
            var factor = type.ConstantHeating ? "1" : C("FacteurMoyen");
            sheet.Cell(row, 28).FormulaA1 = $"IF(E{row}=1,AA{row}*{C("Chauffage")}*{factor},0)";
            var producesWater = type.AvailableRecipes.Any(r => r.ProductId == Energy.Water);
            sheet.Cell(row, 29).FormulaA1 = producesWater ? "0" : $"IF(E{row}=1,AA{row}*{C("Eau")},0)";
            sheet.Cell(row, 30).Value = string.Join(" ; ", type.AvailableRecipes.Select(r => $"{r.Label} ({r.QuantityPerWorker})"));
            // Coût de construction : un matériau, sa quantité et la durée du chantier ; vide pour un type qui ne se construit pas.
            Choice(sheet.Cell(row, 32), type.Construction?.ProductId ?? "", _productList, allowBlank: true);
            Input(sheet.Cell(row, 33), type.Construction is { } cost ? (XLCellValue)cost.Quantity : Blank.Value);
            Input(sheet.Cell(row, 34), type.Construction is { } c ? (XLCellValue)c.Days : Blank.Value);
            // Un deuxième matériau (décidé le 28 novembre 2026 : l'atelier coûte du bois et de la pierre) ; un chantier sans
            // matière a une durée, sans matériau ni quantité.
            var second = type.Construction?.OtherMaterials is { Count: > 0 } others ? others[0] : (MaterialCost?)null;
            Choice(sheet.Cell(row, 36), second?.ProductId ?? "", _productList, allowBlank: true);
            Input(sheet.Cell(row, 37), second is { } s ? (XLCellValue)s.Quantity : Blank.Value);
            Input(sheet.Cell(row, 38), type.HousingQuality);
            sheet.Cell(row, 35).FormulaA1 = $"IF(AF{row}=\"\",0,AG{row}*{Price($"AF{row}")})+IF(AJ{row}=\"\",0,AK{row}*{Price($"AJ{row}")})";
            row++;
        }

        sheet.Range(2, 15, row - 1, 19).Style.NumberFormat.Format = "0.00";
        sheet.Range(2, 28, row - 1, 29).Style.NumberFormat.Format = "0.00";
        sheet.Range(2, 35, row - 1, 35).Style.NumberFormat.Format = "0.00";
        Finish(sheet, 1);
    }

    public void WriteRecipes()
    {
        var sheet = workbook.AddWorksheet("Recettes");
        Header(sheet, 1, ["Bâtiment", "Niveau", "Liste", "Rang productif", "Emplois productifs",
            "Salaires par emploi productif (feuille Bâtiments)", "Produit", "Production par travailleur", .. MaterialTitles(),
            "Production par jour", "Valeur par jour", "Matières par jour", "Salaires par jour", "Énergie par jour",
            "Bénéfice par jour", "Marge réelle"]);

        // Colonnes après les matières : production, valeur, matières, salaires, énergie, bénéfice, marge, clé.
        const int production = Layout.RecipeProduction, value = production + 1, materials = production + 2, wages = production + 3,
            energy = production + 4, profit = production + 5, margin = production + 6, key = Layout.RecipeKey;
        sheet.Cell(1, key).Value = "Clé (ne pas modifier)";
        var row = 2;
        foreach (var type in world.BuildingTypes.Values.Where(t => t.Jobs > 0).OrderBy(t => t.Category).ThenBy(t => t.Level))
        {
            for (var index = 0; index < type.AvailableRecipes.Count; index++)
            {
                var recipe = type.AvailableRecipes[index];
                _recipeRows[(type.Id, index)] = row;
                sheet.Cell(row, key).Value = $"{type.Id}#{index}";
                sheet.Cell(row, 1).Value = type.Id;
                sheet.Cell(row, 2).Value = type.Level;
                sheet.Cell(row, 3).Value = type.Tier;
                sheet.Cell(row, 4).Value = RankName(type.MainRank);
                sheet.Cell(row, 5).FormulaA1 = Lookup($"A{row}", "H");
                sheet.Cell(row, 6).FormulaA1 = Lookup($"A{row}", WageBillColumn);
                // Le produit fait partie de la définition du bâtiment : il ne se règle pas ici.
                sheet.Cell(row, 7).Value = recipe.ProductId;
                Input(sheet.Cell(row, 8), recipe.QuantityPerWorker);
                for (var m = 0; m < Materials; m++)
                {
                    // Une case vide veut dire « pas de matière ».
                    var material = m < recipe.Materials.Count ? recipe.Materials[m] : (RecipeInput?)null;
                    Choice(sheet.Cell(row, Layout.RecipeMaterial(m)), material?.ProductId ?? "", _productList, allowBlank: true);
                    if (material is { } input)
                        Input(sheet.Cell(row, Layout.RecipeQuantity(m)), input.Quantity);
                    else
                        Input(sheet.Cell(row, Layout.RecipeQuantity(m)), Blank.Value);
                }

                string At(int column) => $"{Letter(column)}{row}";
                sheet.Cell(row, production).FormulaA1 = $"E{row}*H{row}";
                sheet.Cell(row, value).FormulaA1 = $"{At(production)}*{Price($"G{row}")}";
                sheet.Cell(row, materials).FormulaA1 = $"{At(production)}*({MaterialCost(row, Layout.RecipeMaterial, Layout.RecipeQuantity)})";
                sheet.Cell(row, wages).FormulaA1 = $"E{row}*F{row}";
                sheet.Cell(row, energy).FormulaA1 = $"E{row}*({EnergyPerUnitFormula(type.Tier, type.ConstantHeating, $"G{row}")})";
                // Bénéfice d'une entreprise : la TVA sur sa valeur ajoutée est déduite (un bâtiment public ne la paie pas).
                sheet.Cell(row, profit).FormulaA1 =
                    $"{At(value)}-{Vat}*({At(value)}-{At(materials)})-{At(materials)}-{At(wages)}-{At(energy)}";
                sheet.Cell(row, margin).FormulaA1 = $"IFERROR({At(profit)}/({At(materials)}+{At(wages)}+{At(energy)}),0)";
                row++;
            }
        }

        sheet.Range(2, production, row - 1, profit).Style.NumberFormat.Format = "0.00";
        sheet.Range(2, margin, row - 1, margin).Style.NumberFormat.Format = "0%";
        Finish(sheet, 1);
    }

    public void WriteNeeds()
    {
        var sheet = workbook.AddWorksheet("Besoins");
        Header(sheet, 1, "Besoin", "Produit principal (le moins cher produit au départ)", "Prix", RankName(Rank.Workers), RankName(Rank.Intermediate),
            RankName(Rank.Executives), "Clé (ne pas modifier)");

        // Tous les besoins de la liste (besoins.json) qui s'achètent : se loger a sa propre ligne, l'énergie n'est pas un achat.
        var consumed = needs.Select(n => n.Category).Where(n => n != NeedCategory.Housing && n != NeedCategory.Energy).ToList();
        var row = 2;
        foreach (var need in consumed)
        {
            // Le produit principal : le moins cher parmi ceux que la partie de départ produit, sinon le moins cher de tous.
            var produced = world.Structures.Values.Select(s => s.Production?.ProductId).ToHashSet();
            var candidates = world.Products.Where(p => p.Need == need).OrderBy(p => world.PriceOf(p.Id)).ToList();
            var main = candidates.FirstOrDefault(p => produced.Contains(p.Id)) ?? candidates.FirstOrDefault();
            _needRows[need] = row;
            if (main is not null)
                _mainProductOfNeed[need] = main.Id;

            sheet.Cell(row, 1).Value = NeedName(need);
            sheet.Cell(row, 2).Value = main?.Id ?? "aucun";
            sheet.Cell(row, 3).FormulaA1 = Price($"B{row}");
            for (var r = 0; r < Ranks.Length; r++)
                Input(sheet.Cell(row, 4 + r), Consumption.NeedsOf(Ranks[r]).GetValueOrDefault(need));
            sheet.Cell(row, 7).Value = need.ToString();
            row++;
        }

        sheet.Cell(row, 1).Value = "Se loger (places)";
        sheet.Cell(row, 7).Value = "Housing";
        sheet.Cell(row, 2).Value = "loyer moyen";
        sheet.Cell(row, 3).FormulaA1 = C("LoyerMoyen");
        for (var r = 0; r < Ranks.Length; r++)
            Input(sheet.Cell(row, 4 + r), Housing.PlacesPerPerson(Ranks[r]));
        var lastNeedRow = row;
        row += 2;

        sheet.Cell(row, 1).Value = "Coût des besoins par jour";
        sheet.Cell(row + 1, 1).Value = "Salaire par jour dans une ferme (feuille Bâtiments)";
        sheet.Cell(row + 2, 1).Value = "Part du salaire";
        for (var r = 0; r < Ranks.Length; r++)
        {
            var column = XLHelper.GetColumnLetterFromNumber(4 + r);
            sheet.Cell(row, 4 + r).FormulaA1 = $"SUMPRODUCT($C$2:$C${lastNeedRow},{column}2:{column}{lastNeedRow})";
            sheet.Cell(row + 1, 4 + r).FormulaA1 = Lookup("\"ferme\"", WageColumns[r]);
            sheet.Cell(row + 2, 4 + r).FormulaA1 = $"{column}{row}/{column}{row + 1}";
        }

        sheet.Range(row, 1, row + 2, 1).Style.Font.Bold = true;
        sheet.Range(2, 3, row + 1, 6).Style.NumberFormat.Format = "0.000";
        sheet.Range(row + 2, 4, row + 2, 6).Style.NumberFormat.Format = "0%";
        Finish(sheet, 1);
    }

    /// <summary>Les réglages des passages entre classes (la dérive) : clé, nom, valeur, explication.</summary>
    public static (string Key, string Label, Func<BalanceSettings, double> Value, string Note)[] TransitionRows =>
    [
        ("PassageEducation", "Points d'éducation pour monter d'un rang", b => b.TransitionEducationPointsPerPromotion,
            "Une année d'études : 365 points (un élève d'école en rapporte 1 par jour, de lycée 2)."),
        ("PassageEducationReserve", "Années de promotions gardées d'avance", b => b.TransitionEducationStockYears,
            "Une classe ne garde pas plus de points d'éducation que ces années de promotions ; le reste est perdu (proposition)."),
        ("PassagePromotionMax", "Part qui peut monter de rang par an", b => b.TransitionMaxYearlyPromotionShare, "Au plus cette part des membres d'une classe, chaque 1er janvier."),
        ("PassageChomageSeuil", "Chômage : seuil", b => b.TransitionUnemploymentThreshold, "Au-delà de cette part de chômeurs (et si la richesse par membre ne monte plus), la classe est en crise."),
        ("PassageChomagePart", "Chômage : part des chômeurs qui descendent d'un rang", b => b.TransitionUnemployedShare,
            "Chaque saison ; ils basculent aussi sur l'axe hiérarchie selon la confiance et le déclassement."),
        ("PassagePleinEmploiSeuil", "Plein emploi : seuil", b => b.TransitionFullEmploymentThreshold, "Sous cette part de chômeurs, la classe est en plein emploi."),
        ("PassagePleinEmploiPart", "Plein emploi : part qui redevient égalitariste", b => b.TransitionFullEmploymentShare, "Chaque saison, pour une classe ségrégationniste."),
        ("PassageManqueArgentSeuil", "Manque d'argent : seuil", b => b.TransitionMoneyShortfallThreshold,
            "Part des besoins non couverte faute d'argent au-delà de laquelle une classe qui travaille est en crise."),
        ("PassagePrelevementSeuil", "Prélèvements lourds : seuil", b => b.TransitionHeavyTaxThreshold, "Part des revenus de la saison prélevée par l'impôt."),
        ("PassageCombleSeuil", "Classe comblée : seuil", b => b.TransitionFullySatisfiedThreshold,
            "Besoins couverts au-delà de ce seuil : comblée et fortement prélevée, elle devient ségrégationniste."),
        ("PassageHierarchiePart", "Axe hiérarchie : part qui bascule", b => b.TransitionHierarchyShare, "Chaque saison, par le manque d'argent ou les prélèvements lourds."),
        ("PassageConfiance", "Crise : adhésion de la confiance", b => b.TransitionTrustThreshold,
            "À partir de cette adhésion, une classe en crise fait confiance : sans déclassement, elle devient égalitariste (solidarité)."),
        ("PassageCriseDivise", "Crise : part vers l'égalitarisme quand elle divise", b => b.TransitionCrisisSplit,
            "Confiance et déclassement mêlés : cette part va vers l'égalitarisme, le reste vers le ségrégationnisme."),
        ("PassageProprietePart", "Axe propriété : part qui bascule", b => b.TransitionPropertyShare,
            "Chaque saison, parmi les membres que leur lieu de travail ou ce qu'ils possèdent pousse."),
        ("PassagePenurieSeuil", "Manque de produits : seuil", b => b.TransitionSupplyShortageThreshold,
            "Part des besoins non couverte faute de produits ou de places au-delà de laquelle la classe devient positiviste."),
        ("PassageProductionPart", "Axe production : part qui bascule", b => b.TransitionProductionShare,
            "Chaque saison, par la pollution (seuil : SeuilPollution, feuille Constantes) ou le manque de produits."),
        ("PassageEcolePromesse", "École : part des élèves qui rejoignent La Promesse", b => b.TransitionPromiseSchoolShare,
            "Chaque saison, en mode avec promesse, sur le premier axe où la classe s'écarte de La Promesse."),
        ("PromesseTrahison", "Promesse : blessure d'une trahison", b => b.PromiseBetrayalWound,
            "Ce qu'une trahison d'engagement retire à la jauge de la promesse."),
        ("PromesseTrahisonDurable", "Promesse : part de la blessure qui reste", b => b.PromiseBetrayalPermanent,
            "Cette part ne guérit jamais ; le reste guérit chaque mois."),
        ("PromesseGuerison", "Promesse : guérison par mois", b => b.PromiseHealingPerMonth,
            "Ce que guérit chaque blessure par mois ; la méfiance des classes trahies revient au même rythme."),
        ("PromesseCharte", "Promesse : pénalité des chartes contraires", b => b.PromiseCharterPenalty,
            "× la part de la population qui vit dans une commune dont la charte va contre un pôle de La Promesse."),
        ("PromesseSeuil", "Promesse : seuil de rupture", b => b.PromiseRuptureThreshold, "Sous ce seuil, les mois se comptent."),
        ("PromesseMoisRupture", "Promesse : mois sous le seuil avant le pacte déchiré", b => b.PromiseRuptureMonths, "Nombre de mois de suite."),
        ("PromesseMefiance", "Promesse : méfiance des classes trahies", b => b.BetrayalAdhesionLoss,
            "Adhésion retirée aux classes attachées au pôle d'un engagement trahi."),
        ("PromesseRefondationCrise", "Refondation : crise", b => b.RefoundingAdhesionLoss, "Adhésion retirée à toutes les classes."),
        ("PromesseRefondationCicatrice", "Refondation : cicatrice", b => b.RefoundingScar, "Blessure permanente de la nouvelle jauge."),
    ];

    /// <summary>Les réglages des passages entre classes, en cases jaunes.</summary>
    public void WriteTransitions()
    {
        var sheet = workbook.AddWorksheet("Passages");
        Header(sheet, 1, "Réglage", "Valeur", "Explication", "Clé (ne pas modifier)");
        var row = 2;
        foreach (var (key, label, value, note) in TransitionRows)
        {
            sheet.Cell(row, 1).Value = label;
            Input(sheet.Cell(row, 2), value(balance));
            sheet.Cell(row, 3).Value = note;
            sheet.Cell(row, 4).Value = key;
            row++;
        }

        Finish(sheet, 1);
        sheet.Column(3).Width = 90;
    }

    /// <summary>
    /// Les Promesses des exilés : une ligne par combinaison de pôles, de la plus courte à la plus longue ; le nom est un
    /// réglage (case jaune), les pôles et la clé ne se changent pas.
    /// </summary>
    public void WritePromises(IReadOnlyList<PromiseDefinition> promises)
    {
        var sheet = workbook.AddWorksheet("Promesses");
        Header(sheet, 1, "Nom", "Axes", "Hiérarchie", "Production", "Propriété", "Clé (ne pas modifier)",
            "Première phrase du serment (après « Nous, peuple de X, »)");
        var axes = new[] { IdeologicalAxis.Hierarchy, IdeologicalAxis.Production, IdeologicalAxis.Property };
        var row = 2;
        foreach (var promise in promises.OrderBy(p => p.Poles.Count))
        {
            Input(sheet.Cell(row, 1), promise.Name);
            sheet.Cell(row, 2).Value = promise.Poles.Count;
            for (var a = 0; a < axes.Length; a++)
                sheet.Cell(row, 3 + a).Value = promise.PoleOn(axes[a]) is { } pole ? PoleName(pole.Code) : "libre";
            sheet.Cell(row, 6).Value = promise.Id;
            Input(sheet.Cell(row, 7), promise.Opening ?? "");
            row++;
        }

        Finish(sheet, 1);
        sheet.Column(1).Width = 32;
        sheet.Column(7).Width = 70;
    }

    /// <summary>
    /// Le catalogue des engagements de La Promesse, pôle par pôle, de principe puis concrets : le texte, l'acte qui le
    /// rompt, la difficulté et « retenu » sont des réglages (cases jaunes) ; un engagement écarté reste pour mémoire.
    /// </summary>
    public void WriteEngagements(IReadOnlyList<EngagementDefinition> engagements)
    {
        var sheet = workbook.AddWorksheet("Engagements");
        Header(sheet, 1, "Pôle", "Type", "Engagement", "Ce qui le rompt", "Difficulté (1 à 3)", "Retenu", "Note", "Clé (ne pas modifier)");
        var poles = Orientation.All.Select(o => o.Code).ToList();
        var row = 2;
        foreach (var engagement in engagements.OrderBy(e => poles.IndexOf(e.Pole)).ThenBy(e => e.Kind))
        {
            sheet.Cell(row, 1).Value = $"{engagement.Pole} {PoleName(engagement.Pole)}";
            sheet.Cell(row, 2).Value = engagement.Kind == EngagementKind.Principle ? "De principe" : "Concret";
            Input(sheet.Cell(row, 3), engagement.Text);
            Input(sheet.Cell(row, 4), engagement.Breach);
            Input(sheet.Cell(row, 5), engagement.Difficulty);
            Choice(sheet.Cell(row, 6), engagement.Kept ? Labels.Yes : Labels.No, _yesNoList);
            sheet.Cell(row, 7).Value = engagement.Note ?? "";
            sheet.Cell(row, 8).Value = engagement.Id;
            row++;
        }

        Finish(sheet, 1);
        sheet.Column(3).Width = 42;
        sheet.Column(4).Width = 60;
    }

    private static string PoleName(string code) => code switch
    {
        "EG" => "égalitariste",
        "SE" => "ségrégationniste",
        "PO" => "positiviste",
        "EC" => "écologiste",
        "CO" => "collectiviste",
        "LI" => "libéral",
        _ => code,
    };

    public void WriteStartingGame()
    {
        var sheet = workbook.AddWorksheet("Partie de départ");

        // Population par rang.
        sheet.Cell(1, 1).Value = "Population de départ";
        sheet.Cell(1, 1).Style.Font.Bold = true;
        var populationCells = new Dictionary<Rank, string>();
        for (var r = 0; r < Ranks.Length; r++)
        {
            sheet.Cell(2 + r, 1).Value = RankName(Ranks[r]);
            Input(sheet.Cell(2 + r, 2), world.Classes.Where(c => c.Rank == Ranks[r]).Sum(c => c.Population));
            sheet.Cell(2 + r, 3).Value = Ranks[r].ToString();
            populationCells[Ranks[r]] = $"$B${2 + r}";
        }

        sheet.Cell(1, 3).Value = "Clé (ne pas modifier)";

        // Bâtiments de départ.
        const int header = 7;
        sheet.Cell(header - 1, 1).Value = "Bâtiments de départ (à plein régime)";
        sheet.Cell(header - 1, 1).Style.Font.Bold = true;
        Header(sheet, header, ["Nom", "Type", "Propriétaire", "Liste", "Rang productif", "Emplois productifs", "Salaires par emploi productif (feuille Bâtiments)",
            "Produit", "Production par travailleur", .. MaterialTitles(), "Production par jour",
            .. Enumerable.Range(1, Materials).Select(m => $"Matière {m} par jour"), "Combustible", "Unités d'énergie", "Chauffage par jour (moyen)", "Eau par jour",
            "Emplois ouvriers", "Emplois prof. intermédiaires", "Emplois cadres", "Valeur par jour", "Matières par jour",
            "Salaires par jour", "Énergie par jour", "Loyers et frais par jour", "Bénéfice par jour", "Clé (ne pas modifier)", "Classe propriétaire"]);

        // Colonnes après les matières : production et matières par jour, puis énergie, emplois et comptes du bâtiment.
        const int production = Layout.StartProduction, fuel = Layout.StartFuel, units = fuel + 1, heating = fuel + 2, water = fuel + 3,
            jobs = fuel + 4, value = fuel + 7, materials = fuel + 8, wages = fuel + 9, energy = fuel + 10, rents = fuel + 11, profit = fuel + 12;

        var buildings = world.Structures.Values.Where(s => s.Kind == StructureKind.Building).ToList();
        var row = header + 1;
        foreach (var building in buildings)
        {
            var type = building.TypeId is { } typeId ? world.BuildingTypes.GetValueOrDefault(typeId) : null;
            var tier = world.TierOf(building);
            sheet.Cell(row, 1).Value = building.Name;
            sheet.Cell(row, 2).Value = type?.Id ?? "—";
            // Propriétaire : la propriété, et la classe propriétaire pour une coopérative ou une entreprise privée.
            Choice(sheet.Cell(row, 3), Labels.OwnershipName(building.Ownership), _ownershipList);
            var ownerName = building.OwnerClassId is { } ownerId && world.ClassesById.TryGetValue(ownerId, out var o) ? o.Name : "";
            Choice(sheet.Cell(row, Layout.StartOwnerClass), ownerName, _classList, allowBlank: true);
            sheet.Cell(row, 4).Value = tier;
            sheet.Cell(row, 5).Value = RankName(building.MainRank);
            Input(sheet.Cell(row, 6), building.Jobs);
            sheet.Cell(row, 7).FormulaA1 = Lookup($"B{row}", WageBillColumn);
            if (building.Production is { } recipe)
            {
                // La production et les matières se règlent dans la feuille Recettes : on y renvoie.
                var recipeRow = RecipeRowOf(building.TypeId, recipe);
                // Le produit fabriqué se choisit parmi les recettes du type, quand il y en a plusieurs.
                var products = type?.AvailableRecipes.Select(r => r.ProductId).Distinct().ToList() ?? [];
                if (products.Count > 1)
                    Choice(sheet.Cell(row, 8), recipe.ProductId, string.Join(",", products));
                else
                    sheet.Cell(row, 8).Value = recipe.ProductId;
                SetOrRefer(sheet.Cell(row, 9), recipeRow, "H", recipe.QuantityPerWorker);
                for (var m = 0; m < Math.Min(Materials, recipe.Materials.Count); m++)
                {
                    sheet.Cell(row, Layout.StartMaterial(m)).Value = recipe.Materials[m].ProductId;
                    SetOrRefer(sheet.Cell(row, Layout.StartQuantity(m)), recipeRow, Letter(Layout.RecipeQuantity(m)), recipe.Materials[m].Quantity);
                }
            }

            sheet.Cell(row, Layout.StartKey).Value = building.Id;

            string At(int column) => $"{Letter(column)}{row}";
            sheet.Cell(row, production).FormulaA1 = $"F{row}*I{row}";
            for (var m = 0; m < Materials; m++)
                sheet.Cell(row, Layout.StartMaterialPerDay(m)).FormulaA1 = $"{At(production)}*{At(Layout.StartQuantity(m))}";
            sheet.Cell(row, fuel).Value = tier == 1 ? building.HeatingProductId ?? Energy.DefaultHeating : "";
            sheet.Cell(row, units).FormulaA1 = $"F{row}+{building.HousingPlaces}+{building.SchoolPlaces}";
            var factor = world.HeatsAllYear(building) ? "1" : C("FacteurMoyen");
            sheet.Cell(row, heating).FormulaA1 = $"IF(D{row}=1,{At(units)}*{C("Chauffage")}*{factor},0)";
            sheet.Cell(row, water).FormulaA1 = $"IF(AND(D{row}=1,H{row}<>\"eau\"),{At(units)}*{C("Eau")},0)";
            for (var r = 0; r < Ranks.Length; r++)
                sheet.Cell(row, jobs + r).FormulaA1 = $"F{row}*{Lookup($"B{row}", RatioColumns[r])}";
            sheet.Cell(row, value).FormulaA1 = $"{At(production)}*{Price($"H{row}")}";
            sheet.Cell(row, materials).FormulaA1 = string.Join("+", Enumerable.Range(0, Materials)
                .Select(m => $"{At(Layout.StartMaterialPerDay(m))}*{Price(At(Layout.StartMaterial(m)))}"));
            sheet.Cell(row, wages).FormulaA1 = $"F{row}*G{row}";
            sheet.Cell(row, energy).FormulaA1 = $"{At(heating)}*{Price(At(fuel))}+{At(water)}*{C("PrixEau")}";
            sheet.Cell(row, rents).Value = building.HousingPlaces * building.DailyRent + building.SchoolPlaces * building.DailyTuition;
            var taxed = building.Ownership == Ownership.Public ? "" : $"-{Vat}*({At(value)}-{At(materials)})";
            sheet.Cell(row, profit).FormulaA1 = $"{At(value)}-{At(materials)}-{At(wages)}-{At(energy)}+{At(rents)}{taxed}";
            row++;
        }

        var first = header + 1;
        var last = row - 1;
        sheet.Range(first, production, last, profit).Style.NumberFormat.Format = "0.00";
        string Col(int column) => $"${Letter(column)}${first}:${Letter(column)}${last}";

        // Emplois comparés à la population.
        row += 2;
        sheet.Cell(row, 1).Value = "Emplois et population";
        sheet.Cell(row, 1).Style.Font.Bold = true;
        Header(sheet, row + 1, "Rang", "Emplois", "Population", "Sans emploi", "Taux de chômage");
        for (var r = 0; r < Ranks.Length; r++)
        {
            var line = row + 2 + r;
            sheet.Cell(line, 1).Value = RankName(Ranks[r]);
            sheet.Cell(line, 2).FormulaA1 = $"SUM({Col(jobs + r)})";
            sheet.Cell(line, 3).FormulaA1 = populationCells[Ranks[r]];
            sheet.Cell(line, 4).FormulaA1 = $"MAX(0,C{line}-B{line})";
            sheet.Cell(line, 5).FormulaA1 = $"IFERROR(D{line}/C{line},0)";
            sheet.Cell(line, 5).Style.NumberFormat.Format = "0%";
        }

        // Production comparée à la demande, produit par produit.
        row += 7;
        sheet.Cell(row, 1).Value = "Production et demande par jour (à plein régime)";
        sheet.Cell(row, 1).Style.Font.Bold = true;
        Header(sheet, row + 1, "Produit", "Production", "Utilisé comme matière", "Brûlé pour se chauffer", "Eau des bâtiments",
            "Demande des habitants", "Solde", "Solde en % de la production");
        var line2 = row + 2;
        foreach (var product in world.Products)
        {
            sheet.Cell(line2, 1).Value = product.Id;
            sheet.Cell(line2, 2).FormulaA1 = $"SUMIF({Col(8)},A{line2},{Col(production)})";
            sheet.Cell(line2, 3).FormulaA1 = string.Join("+", Enumerable.Range(0, Materials)
                .Select(m => $"SUMIF({Col(Layout.StartMaterial(m))},A{line2},{Col(Layout.StartMaterialPerDay(m))})"));
            sheet.Cell(line2, 4).FormulaA1 = $"SUMIF({Col(fuel)},A{line2},{Col(heating)})";
            sheet.Cell(line2, 5).FormulaA1 = product.Id == Energy.Water ? $"SUM({Col(water)})" : "0";

            var demand = product.Need is { } need && _mainProductOfNeed.GetValueOrDefault(need) == product.Id && _needRows.TryGetValue(need, out var needRow)
                ? string.Join("+", Ranks.Select((rank, r) =>
                    $"{populationCells[rank]}*Besoins!${XLHelper.GetColumnLetterFromNumber(4 + r)}${needRow}"))
                : "0";
            sheet.Cell(line2, 6).FormulaA1 = demand;
            sheet.Cell(line2, 7).FormulaA1 = $"B{line2}-C{line2}-D{line2}-E{line2}-F{line2}";
            sheet.Cell(line2, 8).FormulaA1 = $"IFERROR(G{line2}/B{line2},0)";
            sheet.Cell(line2, 8).Style.NumberFormat.Format = "0%";
            line2++;
        }

        sheet.Range(row + 2, 2, line2 - 1, 7).Style.NumberFormat.Format = "0.0";
        sheet.SheetView.FreezeColumns(1);
        sheet.Columns().AdjustToContents(header, line2, 8, 40);
        sheet.Row(header).Height = 32;
    }
}
