using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Demos.Game.Map;

/// <summary>
/// La page du menu Carte : la vue de base (Monde), une case à cocher par filtre d'information (on peut les superposer),
/// une légende qui suit les filtres cochés, et quelques chiffres sur ce que montrent ces filtres. Les filtres restent
/// cochés sur la carte quand le menu se ferme.
/// </summary>
public partial class MapPage : ScrollContainer, IMenuPage
{
    private readonly MapCanvas _map;
    private readonly VBoxContainer _legend;
    private readonly Label _stats;
    private readonly Dictionary<MapFilters, CheckBox> _boxes = [];

    // Le nom des biomes et des gisements pour le joueur.
    private static readonly Dictionary<string, string> KindNames = new()
    {
        ["foret"] = "Forêt",
        ["fertile"] = "Terres fertiles",
        ["marais"] = "Marais",
        ["plage"] = "Plage",
        ["falaise"] = "Falaise",
        ["desert"] = "Désert",
        ["glacier"] = "Glacier",
        ["pierre"] = "Pierre (carrières)",
        ["charbon"] = "Charbon (bassins houillers)",
        ["fer"] = "Fer (minerai)",
    };

    public MapPage(MapCanvas map)
    {
        _map = map;
        HorizontalScrollMode = ScrollMode.Disabled;

        var content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        content.AddThemeConstantOverride("separation", 10);
        AddChild(content);

        content.AddChild(UiTheme.Title("Vue de base : Monde"));
        content.AddChild(new Label
        {
            Text = "Le terrain, l'eau, les forêts, les bâtiments et le nom des communes. Cochez des filtres pour y superposer des informations.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });

        var recenterButton = new Button
        {
            Text = "  Recadrer la carte sur la capitale",
            Icon = IconRegistry.GetMenuIcon("Carte", 18),
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(250, 34),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
        };
        recenterButton.Pressed += () => _map.CenterOnCapital();
        content.AddChild(recenterButton);

        content.AddChild(new HSeparator());
        content.AddChild(UiTheme.Caption("Filtres d'information :"));
        foreach (var (filter, name, description) in MapFilterCatalog.All)
        {
            var filterIcon = filter switch
            {
                MapFilters.Physical => IconRegistry.GetCategoryIcon("Eau", 16) ?? IconRegistry.GetMenuIcon("Carte", 16),
                MapFilters.Biomes => IconRegistry.GetProductIcon("Bois", 16),
                MapFilters.Deposits => IconRegistry.GetCategoryIcon("Extraction", 16),
                MapFilters.Politics => IconRegistry.GetMenuIcon("Structure", 16),
                MapFilters.ProductionTransport => IconRegistry.GetCategoryIcon("Logistique", 16),
                _ => null,
            };
            var box = new CheckBox
            {
                Text = $"  {name}",
                Icon = filterIcon,
                TooltipText = description,
                ButtonPressed = _map.HasFilter(filter),
                FocusMode = FocusModeEnum.None,
            };
            box.Toggled += on => _map.SetFilter(filter, on);
            content.AddChild(box);
            _boxes[filter] = box;
        }

        content.AddChild(new HSeparator());
        content.AddChild(UiTheme.Caption("Légende :"));
        _legend = new VBoxContainer();
        _legend.AddThemeConstantOverride("separation", 6);
        content.AddChild(_legend);

        content.AddChild(new HSeparator());
        _stats = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        content.AddChild(_stats);

        BuildLegend();
        UpdateStats();
    }

    public void Refresh() => UpdateStats();

    // Un filtre peut aussi se cocher sans clic ici (choix d'un emplacement, 28 décembre 2026) : cases et légende suivent.
    public override void _EnterTree() => _map.FiltersChanged += FollowFilters;

    public override void _ExitTree() => _map.FiltersChanged -= FollowFilters;

    private void FollowFilters()
    {
        foreach (var (filter, box) in _boxes)
            box.SetPressedNoSignal(_map.HasFilter(filter));
        BuildLegend();
        UpdateStats();
    }

    private void UpdateStats()
    {
        var vMap = _map.VectorMap;
        var view = _map.GameView;
        var communesCount = view?.Communes().Count ?? vMap?.AllCommunes.Count ?? _map.Communes.Count;

        var lines = new List<string>
        {
            $"Monde : {(vMap != null ? $"{Demos.Domain.Map.MapScale.ToKm(vMap.Width):N0} × {Demos.Domain.Map.MapScale.ToKm(vMap.Height):N0}" : "100 × 64")} km, {communesCount} commune(s).",
        };
        if (_map.HasFilter(MapFilters.Physical))
            lines.Add($"Géographie physique : {vMap?.Contours.Count ?? 0} courbes de niveau, {vMap?.SpotElevations.Count ?? 0} points cotés, {vMap?.AllRivers.Count ?? 0} cours d'eau.");
        if (_map.HasFilter(MapFilters.Biomes))
            lines.Add($"Biomes : {vMap?.AllBiomes.Count ?? 0} zones naturelles.");
        if (_map.HasFilter(MapFilters.Deposits))
            lines.Add($"Ressources minières et sols : {vMap?.AllResourceZones.Count ?? 0} gisements.");
        if (_map.HasFilter(MapFilters.Politics))
            lines.Add($"Politique : {view?.Prefectures().Count ?? 0} préfecture(s), {view?.Communes().Sum(c => c.Residents) ?? 0:N0} habitants.");
        if (_map.HasFilter(MapFilters.ProductionTransport))
            lines.Add($"Production et transport : {view?.BuildingPositions().Count ?? 0} bâtiment(s) posé(s) sur la carte, {view?.Roads().Count ?? 0} liaison(s) (sentiers, routes), {vMap?.AllRivers.Count ?? 0} voies navigables ; perte de transport de 5 % à 60 % selon la distance, moins la moitié sur une route.");
        _stats.Text = string.Join("\n", lines);
    }

    /// <summary>La légende : celle de la vue Monde, puis celle de chaque filtre coché.</summary>
    private void BuildLegend()
    {
        foreach (var child in _legend.GetChildren())
        {
            _legend.RemoveChild(child);
            child.QueueFree();
        }

        var vMap = _map.VectorMap;
        Section("Monde");
        Item(MapPalette.Water, "Mer et lacs");
        Item(MapPalette.River, "Fleuves et rivières");
        Item(MapPalette.BiomeSoft("foret").Fill, "Forêts et leurs bosquets");
        Item(MapPalette.TerrainLegend, "Terrain coloré selon l'altitude, avec les ombres du relief");
        Item(MapPalette.CommuneMark, "Commune et son nom");
        Item(Layers.ProductionLayer.ZoneColor(null), "Bâtiment d'extraction, de la couleur de sa zone (nom au survol)");
        Item(MapPalette.RoadSurface, "Sentier : le trafic entre communes le crée ; route : le joueur la construit");
        _legend.AddChild(new Label
        {
            Text = "Un toit figure un îlot de maisons (environ 100 m), un arbre un bosquet.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });

        if (_map.HasFilter(MapFilters.Physical))
        {
            Section("Géographie physique");
            Item(MapPalette.ContourIndex, "Courbe maîtresse (tous les 100 m), avec sa cote");
            Item(MapPalette.ContourStandard, "Courbe intermédiaire");
            Item(MapPalette.SpotElevation, "Point coté (sommet, col, lieu-dit)");
            Item(MapPalette.River, "Nom des cours d'eau, de près");
        }

        if (_map.HasFilter(MapFilters.Biomes))
        {
            Section("Biomes");
            foreach (var kind in Kinds(vMap?.AllBiomes.Select(b => b.Kind)))
                Item(MapPalette.BiomeCrisp(kind).Fill, KindName(kind));
        }

        if (_map.HasFilter(MapFilters.Deposits))
        {
            Section("Ressources minières et sols");
            foreach (var kind in Kinds(vMap?.AllResourceZones.Select(z => z.Kind)))
            {
                var (_, stroke, icon) = MapPalette.Deposit(kind);
                Item(stroke, $"{icon} {KindName(kind)}");
            }
            if (_map.GameView?.LandAlertThresholds is { } wear)
            {
                Item(new Color(UiTheme.LandWorn, 0.4f), "Forêt ou terre fertile qui s'use (plus marqué quand elle s'use)");
                Item(UiTheme.LandWorn, $"Terre usée : {wear.Worn:0 %} de son état ou moins");
                Item(UiTheme.LandVeryWorn, $"Terre très usée : {wear.VeryWorn:0 %} ou moins");
                Item(UiTheme.LandRegenerating, "Contour : terre en régénération");
            }
        }

        if (_map.HasFilter(MapFilters.Politics))
        {
            Section("Politique");
            Item(MapPalette.BlasonGold, "Capitale (sceau or et carmin)");
            Item(MapPalette.PrefectureSeat, "Chef-lieu de préfecture (sceau pourpre)");
            Item(MapPalette.PrefectureBorder, "Frontière d'une préfecture");
            Item(MapPalette.AdministrativeLink, "Liaison entre le chef-lieu et une commune membre");
            Item(MapPalette.InfluenceBorder, "Ressort d'une commune sans préfecture");
        }

        if (_map.HasFilter(MapFilters.ProductionTransport))
        {
            Section("Production et transport");
            Item(MapPalette.ExtractionLink, "Lien d'un bâtiment d'extraction à sa commune (noms de près)");
            Item(MapPalette.TradeRiverHighlight, "Voie navigable");
            Item(MapPalette.TradeFlow, "Échange entre communes : ce qui circule en un mois, et la perte en route");
            Item(MapPalette.RoadSurface, "Une route retire la moitié de la perte ; le trafic ouvre des sentiers, le joueur les fait routes");
        }
    }

    private static IEnumerable<string> Kinds(IEnumerable<string>? kinds) =>
        (kinds ?? []).Select(k => k.ToLowerInvariant()).Distinct().OrderBy(KindName);

    private static string KindName(string kind) => KindNames.TryGetValue(kind, out var name) ? name : kind;

    private void Section(string title) => _legend.AddChild(UiTheme.Caption(title));

    private void Item(Color color, string text)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(new ColorRect
        {
            Color = color,
            CustomMinimumSize = new Vector2(16, 16),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        });
        // Le texte passe à la ligne : la page tient dans le volet des calques de la barre de la carte (21 décembre 2026).
        row.AddChild(new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _legend.AddChild(row);
    }
}
