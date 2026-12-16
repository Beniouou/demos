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
                    return (rate / MapModes.UnemploymentScale, $"{rate:P0}");
                });
                break;
            case MapMode.Needs:
                layer.CommuneValues = view.Communes().ToDictionary(c => c.Id, c =>
                {
                    var needs = PopulationStats.Of([c]).Needs;
                    return (needs, $"{needs:P0}");
                });
                break;
            case MapMode.Legitimacy:
            {
                var produced = view.LegitimacyLedger().Gains.Where(g => g.CommuneId is not null)
                    .GroupBy(g => g.CommuneId!).ToDictionary(g => g.Key, g => g.Sum(x => x.Total));
                var total = produced.Values.Where(v => v > 0).Sum();
                var most = produced.Values.DefaultIfEmpty(0).Max();
                layer.CommuneValues = view.Communes().ToDictionary(c => c.Id, c =>
                {
                    var value = produced.GetValueOrDefault(c.Id);
                    return (most > 0 ? value / most : 0, total > 0 ? $"{value / total:P0}" : "0 %");
                });
                break;
            }
            case MapMode.Owner:
                OwnersOf(view, layer);
                break;
        }
        Redraw(MapChange.Filters);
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
