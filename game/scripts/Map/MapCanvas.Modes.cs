using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Demos.Game.Map.Layers;
using Godot;

namespace Demos.Game.Map;

/// <summary>
/// Les modes de carte à un clic (décidé le 16 décembre 2026, Socle, « Lecture de la nation ») : le mode choisi et ses
/// chiffres, lus dans la vue et donnés au calque <see cref="MapModeLayer"/>, refaits une fois par jour de jeu.
/// </summary>
public partial class MapCanvas
{
    public MapMode Mode { get; private set; } = MapMode.World;

    /// <summary>La vue du mode Légitimité ; gardée d'une ouverture à l'autre (Adhésion au départ).</summary>
    public LegitimacyMapView LegitimacyView { get; private set; } = LegitimacyMapView.Adhesion;

    /// <summary>Le jour des chiffres du mode affichés : ils ne se recalculent qu'au jour suivant ou au changement de mode.</summary>
    private System.DateOnly? _modeDay;

    private MapModeLayer? ModeLayer => _layers?.Layers.OfType<MapModeLayer>().FirstOrDefault();

    /// <summary>Choisit un mode (un seul à la fois) ; Monde revient à la carte seule.</summary>
    public void SetMode(MapMode mode)
    {
        if (mode == Mode)
            return;
        Mode = mode;
        _modeDay = null;
        if (GameView is { } view)
            RefreshMode(view);
    }

    /// <summary>Choisit la vue du mode Légitimité, que ce mode soit affiché ou non.</summary>
    public void SetLegitimacyView(LegitimacyMapView view)
    {
        if (view == LegitimacyView)
            return;
        LegitimacyView = view;
        _modeDay = null;
        if (Mode == MapMode.Legitimacy && GameView is { } game)
            RefreshMode(game);
    }

    /// <summary>Refait les chiffres du mode choisi s'il le faut (un nouveau jour), puis redessine son calque.</summary>
    public void RefreshMode(GameView view)
    {
        if (ModeLayer is not { } layer || (_modeDay == view.Today && layer.Mode == Mode))
            return;
        _modeDay = view.Today;
        layer.Mode = Mode;
        switch (Mode)
        {
            case MapMode.Unemployment:
                layer.CommuneValues = view.Communes().ToDictionary(c => c.Id, c =>
                {
                    var rate = PopulationStats.Of([c]).UnemploymentRate(null);
                    return (Shade(rate / MapModes.UnemploymentScale), $"{rate:P0}");
                });
                break;
            case MapMode.Needs:
                layer.CommuneValues = view.Communes().ToDictionary(c => c.Id, c =>
                {
                    var needs = PopulationStats.Of([c]).Needs;
                    return (Shade(needs), $"{needs:P0}");
                });
                break;
            case MapMode.Legitimacy:
                layer.CommuneValues = LegitimacyValues(view);
                break;
            case MapMode.Owner:
                OwnersOf(view, layer);
                break;
        }
        Redraw(MapChange.Filters);
    }

    /// <summary>La couleur d'une part (0 à 1) dans la teinte du mode affiché.</summary>
    private Color Shade(double share) => UiTheme.ModeColor(MapModes.Hue(Mode), share);

    /// <summary>La couleur et le texte de chaque commune dans la vue choisie du mode Légitimité (22 décembre 2026).</summary>
    private Dictionary<string, (Color, string)> LegitimacyValues(GameView view)
    {
        switch (LegitimacyView)
        {
            case LegitimacyMapView.Production:
            {
                var produced = LegitimacyMap.ProductionPerMonth(view.LegitimacyLedger());
                var most = produced.Values.DefaultIfEmpty(0).Max();
                return view.Communes().ToDictionary(c => c.Id, c =>
                {
                    var value = produced.GetValueOrDefault(c.Id);
                    var text = LegitimacyText.Signed(value, "N1");
                    return (Shade(most > 0 ? value / most : 0), text == "–" ? "aucune" : $"{text}/mois");
                });
            }
            case LegitimacyMapView.MainPole:
            {
                var poles = CommuneComparison.MainPoles(view.LegitimacyLedger().Gains);
                return view.Communes().ToDictionary(c => c.Id, c => poles.TryGetValue(c.Id, out var main)
                    ? (UiTheme.PoleColor(main.Pole), $"Surtout {main.Pole.Code}")
                    : (UiTheme.Muted, "aucune"));
            }
            default:
                // Une commune sans habitant n'a pas d'adhésion : rien plutôt qu'un « 0 % » trompeur.
                return view.Communes().Select(c => (c.Id, Stats: PopulationStats.Of([c]))).Where(c => c.Stats.Members > 0)
                    .ToDictionary(c => c.Id, c => (Shade(c.Stats.Adhesion), $"Adhésion {c.Stats.Adhesion:P0}"));
        }
    }

    /// <summary>Le propriétaire de chaque bâtiment, et la part de chacun parmi les bâtiments de chaque commune.</summary>
    private static void OwnersOf(GameView view, MapModeLayer layer)
    {
        var owners = new Dictionary<string, Color>();
        var byCommune = new Dictionary<string, List<Color>>();
        void Visit(StructureNode node, string? communeId)
        {
            var commune = node.Kind == StructureNodeKind.Commune ? node.Id : communeId;
            if (node.Kind == StructureNodeKind.Building)
            {
                var color = UiTheme.OwnerColor(node.Ownership, node.StateOwned);
                owners[node.Id] = color;
                if (commune is not null)
                {
                    if (!byCommune.TryGetValue(commune, out var list))
                        byCommune[commune] = list = [];
                    list.Add(color);
                }
            }
            foreach (var child in node.Children)
                Visit(child, commune);
        }
        foreach (var root in view.StructureTree())
            Visit(root, null);

        layer.BuildingOwners = owners;
        layer.CommuneOwners = byCommune.ToDictionary(
            c => c.Key,
            c => (IReadOnlyList<(Color, double)>)c.Value.GroupBy(color => color)
                .Select(g => (g.Key, (double)g.Count() / c.Value.Count)).ToList());
    }
}
