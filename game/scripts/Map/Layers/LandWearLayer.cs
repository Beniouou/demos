using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Godot;

namespace Demos.Game.Map.Layers;

/// <summary>
/// Les terres altérées (filtre Ressources minières et sols, 28 décembre 2026) : les carrés de forêt et de terre fertile
/// usés, de l'orange léger au rouge (<see cref="UiTheme.LandWearColor"/>), même sans bâtiment ; un contour vert autour de
/// ceux en régénération. L'état exact se lit au survol, dans le cartouche du bas.
/// </summary>
public sealed class LandWearLayer : MapLayer
{
    public override string Name => "Terres altérées";
    public override string Content => "Les forêts et les terres fertiles usées ou en régénération";
    public override MapChange RedrawOn => MapChange.Camera | MapChange.Filters | MapChange.Game;

    public override void Draw(MapDrawContext c)
    {
        if (c.GameView is null || !c.Has(MapFilters.Deposits))
            return;

        var thresholds = c.GameView.LandAlertThresholds;
        var screen = new Rect2(Vector2.Zero, c.Size);
        foreach (var land in c.Data.AlteredLands)
            if (land.State < 1 && ScreenRect(c, land) is var rect && screen.Intersects(rect))
                c.Pen.DrawRect(rect, UiTheme.LandWearColor(land.State, thresholds));

        // Le contour des terres en régénération : seulement les côtés sans voisin de la même terre.
        foreach (var kind in c.Data.AlteredLands.Where(l => l.Regenerating).GroupBy(l => l.Kind))
        {
            var cells = kind.ToDictionary(Cell);
            foreach (var (cell, land) in cells)
            {
                var rect = ScreenRect(c, land);
                if (!screen.Intersects(rect.Grow(2)))
                    continue;
                var (topLeft, bottomRight) = (rect.Position, rect.End);
                var (topRight, bottomLeft) = (new Vector2(rect.End.X, rect.Position.Y), new Vector2(rect.Position.X, rect.End.Y));
                Side(cells, cell + Vector2I.Up, topLeft, topRight);
                Side(cells, cell + Vector2I.Down, bottomLeft, bottomRight);
                Side(cells, cell + Vector2I.Left, topLeft, bottomLeft);
                Side(cells, cell + Vector2I.Right, topRight, bottomRight);
            }
        }

        void Side(Dictionary<Vector2I, AlteredLandView> cells, Vector2I neighbour, Vector2 from, Vector2 to)
        {
            if (!cells.ContainsKey(neighbour))
                c.Pen.DrawLine(from, to, UiTheme.LandRegenerating, 2.5f);
        }
    }

    private static Vector2I Cell(AlteredLandView land) =>
        new(Mathf.RoundToInt(land.Corner.X / land.Side), Mathf.RoundToInt(land.Corner.Y / land.Side));

    /// <summary>Le carré à l'écran, calé au pixel : deux voisins se touchent sans se recouvrir.</summary>
    private static Rect2 ScreenRect(MapDrawContext c, AlteredLandView land)
    {
        var from = c.ToScreen(new Vector2((float)land.Corner.X, (float)land.Corner.Y)).Round();
        var to = c.ToScreen(new Vector2((float)(land.Corner.X + land.Side), (float)(land.Corner.Y + land.Side))).Round();
        return new Rect2(from, to - from);
    }
}
