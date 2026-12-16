using System.Collections.Generic;
using Godot;

namespace Demos.Game.Map.Layers;

/// <summary>
/// Le mode de carte choisi d'un clic (décidé le 16 décembre 2026, Socle, « Lecture de la nation ») : un seul à la fois, par
/// la barre des modes (<see cref="MapModeBar"/>). Les modes Chômage, Besoins et Légitimité colorent le ressort de chaque
/// commune selon son chiffre, écrit à côté ; le mode Propriétaire entoure chaque bâtiment posé de la couleur de son
/// propriétaire et chaque commune d'un anneau des propriétaires de ses bâtiments. Les chiffres sont donnés par la carte
/// (<see cref="MapCanvas.RefreshMode"/>), lus dans la vue ; aucune règle ici.
/// </summary>
public sealed class MapModeLayer : MapLayer
{
    public override string Name => "Mode de carte";
    public override string Content => "Le chiffre du mode choisi pour chaque commune, ou le propriétaire des bâtiments";
    public override MapChange RedrawOn => MapChange.Camera | MapChange.Filters | MapChange.Game;

    public MapMode Mode { get; set; } = MapMode.World;

    /// <summary>Pour chaque commune : la part qui donne sa couleur (0 à 1) et le texte écrit à côté.</summary>
    public IReadOnlyDictionary<string, (double Share, string Text)> CommuneValues { get; set; } =
        new Dictionary<string, (double, string)>();

    /// <summary>Mode Propriétaire : la couleur de chaque bâtiment.</summary>
    public IReadOnlyDictionary<string, Color> BuildingOwners { get; set; } = new Dictionary<string, Color>();

    /// <summary>Mode Propriétaire : pour chaque commune, la part de ses bâtiments par couleur de propriétaire.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<(Color Color, double Share)>> CommuneOwners { get; set; } =
        new Dictionary<string, IReadOnlyList<(Color, double)>>();

    public override void Draw(MapDrawContext c)
    {
        if (Mode == MapMode.World || c.GameView is null)
            return;

        if (Mode == MapMode.Owner)
        {
            DrawOwners(c);
            return;
        }

        var hue = MapModes.Hue(Mode);
        var radius = c.Data.CommuneRadius() * c.Zoom;
        foreach (var (id, _, worldPos, _) in c.Data.Communes())
        {
            if (!CommuneValues.TryGetValue(id, out var value))
                continue;
            var center = c.ToScreen(worldPos);
            var color = UiTheme.ModeColor(hue, value.Share);
            c.Pen.DrawCircle(center, radius, new Color(color, 0.55f));
            c.Pen.DrawArc(center, radius, 0, Mathf.Tau, 64, color.Darkened(0.3f), 2f, true);
        }
    }

    private void DrawOwners(MapDrawContext c)
    {
        var s = c.SymbolScale;
        foreach (var (id, worldPos) in c.GameView!.BuildingPositions())
        {
            if (BuildingOwners.TryGetValue(id, out var color))
                c.Pen.DrawArc(c.ToScreen(new Vector2((float)worldPos.X, (float)worldPos.Y)), 15 * s, 0, Mathf.Tau, 32, color, 4 * s, true);
        }
        foreach (var (id, _, worldPos, _) in c.Data.Communes())
        {
            if (!CommuneOwners.TryGetValue(id, out var shares))
                continue;
            var center = c.ToScreen(worldPos);
            var start = -Mathf.Pi / 2;
            foreach (var (color, share) in shares)
            {
                var end = start + (float)(share * Mathf.Tau);
                c.Pen.DrawArc(center, 52 * s, start, end, 48, color, 8 * s, true);
                start = end;
            }
        }
    }

    public override void DrawLabels(MapDrawContext c)
    {
        if (Mode is MapMode.World or MapMode.Owner || c.GameView is null)
            return;
        var radius = c.Data.CommuneRadius() * c.Zoom;
        var fontSize = (int)Mathf.Clamp(14 * c.SymbolScale, 11, 22);
        foreach (var (id, _, worldPos, _) in c.Data.Communes())
        {
            if (!CommuneValues.TryGetValue(id, out var value))
                continue;
            var at = c.ToScreen(worldPos) + new Vector2(0, -radius * 0.7f);
            var size = c.Font.GetStringSize(value.Text, HorizontalAlignment.Left, -1, fontSize);
            var box = new Rect2(at - new Vector2(size.X / 2 + 5, size.Y / 2 + 2), size + new Vector2(10, 4));
            c.Pen.DrawRect(box, new Color(0.08f, 0.09f, 0.11f, 0.85f));
            c.Pen.DrawString(c.Font, new Vector2(box.Position.X + 5, box.Position.Y + size.Y - 1), value.Text,
                HorizontalAlignment.Left, -1, fontSize, UiTheme.Text);
        }
    }
}
