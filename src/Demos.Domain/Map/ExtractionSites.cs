using System;
using System.Collections.Generic;
using System.Linq;

namespace Demos.Domain.Map;

/// <summary>
/// Où se posent les bâtiments d'extraction (décidé le 10 novembre 2026) : sur une zone de la carte qui correspond à ce
/// qu'ils extraient (forêt, terre fertile, pierre, charbon, fer), à une distance limitée de leur commune (en km). Plusieurs
/// bâtiments peuvent partager une zone ; la distance n'a pas d'effet sur la production pour l'instant. Les bâtiments
/// sans zone sur la carte (tour de forage, puits…) se posent sans contrainte.
/// </summary>
public static class ExtractionSites
{
    /// <summary>Les zones de la carte qu'un type de bâtiment demande, selon sa recette ; vide s'il n'en demande pas.</summary>
    public static IReadOnlyList<string> ZonesFor(string? typeId, string? productId) => typeId switch
    {
        "camp-forestier" => ["foret"],
        "ferme" or "entreprise-agricole" => ["fertile"],
        "carriere" => ["pierre"],
        "mine" or "mine-souterraine" => productId switch
        {
            "charbon" => ["charbon"],
            "minerai-fer" => ["fer"],
            // Les autres minerais n'ont pas encore de zone : charbon ou fer.
            _ => ["charbon", "fer"],
        },
        _ => [],
    };

    /// <summary>Le nom d'une zone pour le joueur (« une forêt », « un gisement de charbon »).</summary>
    public static string ZoneName(string kind) => kind switch
    {
        "foret" => "une forêt",
        "fertile" => "une terre fertile",
        "pierre" => "un gisement de pierre",
        "charbon" => "un gisement de charbon",
        "fer" => "un gisement de fer",
        _ => $"une zone « {kind} »",
    };

    /// <summary>
    /// Ce qui empêche de poser le bâtiment à cette position, ou null si c'est permis : hors de portée de la commune, ou
    /// pas sur une zone qui correspond.
    /// </summary>
    public static string? ProblemWith(IReadOnlyList<string> kinds, Point2D position, Point2D communePosition, double maxDistance,
        IEnumerable<PolygonArea> zones)
    {
        if (kinds.Count == 0)
            return null;
        var distance = MapScale.KmBetween(position, communePosition);
        if (distance > maxDistance)
            return $"trop loin de la commune ({MapScale.Format(distance)} ; {MapScale.Format(maxDistance)} au plus)";
        return zones.Any(z => kinds.Contains(z.Kind) && Contains(z, position))
            ? null
            : $"il faut le poser sur {string.Join(" ou ", kinds.Select(ZoneName))}";
    }

    /// <summary>
    /// Ce qui empêche de poser un bâtiment à cette position parce qu'une commune ou un autre bâtiment posé est trop
    /// près (décidé le 8 décembre 2026 : sur la carte, son icône serait cachée sous l'autre), ou null.
    /// </summary>
    public static string? CrowdingProblem(Point2D position, IEnumerable<(string Name, Point2D Position)> neighbours, double minDistance)
    {
        if (minDistance <= 0)
            return null;
        var nearest = neighbours
            .Select(n => (n.Name, Distance: MapScale.KmBetween(position, n.Position)))
            .Where(n => n.Distance < minDistance)
            .OrderBy(n => n.Distance)
            .FirstOrDefault();
        return nearest.Name is null
            ? null
            : $"trop près de {nearest.Name} ({MapScale.Format(nearest.Distance)} ; {MapScale.Format(minDistance)} au moins)";
    }

    /// <summary>
    /// L'emplacement permis le plus proche de la commune : la commune elle-même si elle est sur une zone qui correspond
    /// (et sans distance minimale), sinon le point le plus proche d'une telle zone, s'il est à portée ; null s'il n'y en a
    /// pas. Avec une distance minimale, le point est à cette distance au moins de la commune et des positions déjà
    /// prises (<paramref name="taken"/> : autres communes, autres bâtiments).
    /// </summary>
    public static Point2D? NearestSite(IReadOnlyList<string> kinds, Point2D communePosition, double maxDistance, IEnumerable<PolygonArea> zones,
        double minDistance = 0, IEnumerable<Point2D>? taken = null)
    {
        var matching = zones.Where(z => kinds.Contains(z.Kind)).ToList();
        var others = (taken ?? []).ToList();
        bool Free(Point2D p) =>
            minDistance <= 0 || others.All(o => MapScale.KmBetween(p, o) >= minDistance);
        bool InZone(Point2D p) => matching.Any(z => Contains(z, p));

        if (minDistance <= 0 && InZone(communePosition) && Free(communePosition))
            return communePosition;

        // Un sommet du contour, rapproché un peu du centre de la zone pour être sûr d'être dedans.
        var vertex = matching
            .SelectMany(z => z.Boundary.Select(p => (Zone: z, Point: Inside(z, p))))
            .Where(c => Contains(c.Zone, c.Point))
            .Select(c => (c.Point, Distance: MapScale.KmBetween(c.Point, communePosition)))
            .Where(c => c.Distance >= minDistance && c.Distance <= maxDistance && Free(c.Point))
            .OrderBy(c => c.Distance)
            .Select(c => ((Point2D Point, double Distance)?)c)
            .FirstOrDefault();

        // Avec une distance minimale, la commune peut être au milieu de la zone, loin de tout sommet : on cherche aussi sur
        // des cercles autour d'elle, de la distance minimale vers l'extérieur, tous les 500 m et tous les 15°.
        if (minDistance > 0)
        {
            for (var km = minDistance; km <= maxDistance && (vertex is null || km < vertex.Value.Distance); km += 0.5)
            {
                var units = MapScale.ToUnits(km);
                for (var step = 0; step < 24; step++)
                {
                    var angle = step * Math.PI / 12;
                    var p = new Point2D(communePosition.X + units * Math.Cos(angle), communePosition.Y + units * Math.Sin(angle));
                    if (InZone(p) && Free(p))
                        return p;
                }
            }
        }
        return vertex?.Point;
    }

    /// <summary>Vrai si le point est dans la zone, et pas dans un de ses trous.</summary>
    public static bool Contains(PolygonArea zone, Point2D point) =>
        InPolygon(zone.Boundary, point) && !(zone.Holes ?? []).Any(hole => InPolygon(hole, point));

    private static bool InPolygon(IReadOnlyList<Point2D> polygon, Point2D point)
    {
        var inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var (a, b) = (polygon[i], polygon[j]);
            if ((a.Y > point.Y) != (b.Y > point.Y)
                && point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X)
                inside = !inside;
        }
        return inside;
    }

    private static Point2D Inside(PolygonArea zone, Point2D vertex)
    {
        var cx = zone.Boundary.Average(p => p.X);
        var cy = zone.Boundary.Average(p => p.Y);
        return new Point2D(vertex.X + (cx - vertex.X) * 0.02, vertex.Y + (cy - vertex.Y) * 0.02);
    }
}
