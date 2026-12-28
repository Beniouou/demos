using System;
using Godot;

namespace Demos.Game.Map.Layers;

/// <summary>
/// La production : les bâtiments d'extraction posés sur la carte (décidé le 10 novembre 2026), dans toutes les vues : de
/// près, un médaillon avec leur logo cerclé de la couleur de leur zone (29 novembre 2026) ; de loin, un disque de cette
/// couleur (creux pendant le chantier). Filtre Production et transport : un pointillé les
/// relie à leur commune, et de près tous leurs noms sont écrits (sinon la carte montre seulement celui sous la souris).
/// </summary>
public sealed class ProductionLayer : MapLayer
{
    public override string Name => "Production";
    public override string Content => "Les bâtiments d'extraction posés sur la carte";
    public override MapChange RedrawOn => MapChange.Camera | MapChange.Filters | MapChange.Game;

    /// <summary>Tous les noms des bâtiments d'extraction sont écrits de près, avec le filtre Production et transport.</summary>
    public static bool ShowsAllNames(MapFilters filters, float zoom) => (filters & MapFilters.ProductionTransport) != 0 && zoom >= 1.5f;

    public static Color ZoneColor(string? kind) => kind switch
    {
        "foret" => new Color("#3f7a3a"),
        "fertile" => new Color("#c9a227"),
        "pierre" => new Color("#7b8794"),
        "charbon" => new Color("#2b2b2e"),
        "fer" => new Color("#a2502f"),
        _ => new Color("#6b7280"),
    };

    /// <summary>À partir de ce zoom, un bâtiment est un médaillon avec son logo ; en dessous, un simple disque coloré.</summary>
    private const float MedallionZoom = 0.9f;

    /// <summary>Le rayon de l'icône d'un bâtiment, en pixels : le médaillon (11 à 18), ou le disque de loin (4 à 10).</summary>
    public static float IconRadius(float zoom) =>
        zoom >= MedallionZoom ? Math.Clamp(11f * zoom, 11f, 18f) : Math.Clamp(6f * zoom, 4f, 10f);

    private static readonly Color MedallionFill = new("#f7f1e3");

    public override void Draw(MapDrawContext c)
    {
        if (c.GameView is null)
            return;

        var positions = c.GameView.BuildingPositions();
        if (positions.Count == 0)
            return;

        var links = c.Has(MapFilters.ProductionTransport);
        var buildings = MapData.ExtractionBuildings(c.GameView);
        var radius = IconRadius(c.Zoom);
        foreach (var (id, worldPos) in positions)
        {
            if (!buildings.TryGetValue(id, out var info))
                continue;

            var center = c.ToScreen(new Vector2((float)worldPos.X, (float)worldPos.Y));
            if (links && info.CommuneId is { } communeId && c.Data.CommunePosition(communeId) is { } commune)
                c.Pen.DrawDashedLine(center, c.ToScreen(commune), MapPalette.ExtractionLink, 1.2f, 6f);

            var color = ZoneColor(info.Kind);
            if (c.Zoom >= MedallionZoom && IconRegistry.GetBuildingIcon(info.TypeId, null, 48) is { } icon)
                DrawMedallion(c.Pen, center, radius, color, icon, info);
            else if (info.Building)
            {
                c.Pen.DrawArc(center, radius, 0, Mathf.Tau, 24, color, 2f, antialiased: true);
                DrawProgress(c.Pen, center, radius + 2.5f, info.Progress);
            }
            else
            {
                c.Pen.DrawCircle(center, radius + 1.5f, Colors.White);
                c.Pen.DrawCircle(center, radius, color);
            }
        }
    }

    /// <summary>
    /// Le médaillon d'un bâtiment (29 novembre 2026) : son logo (déjà rond), cerclé d'un liseré clair puis de la couleur de sa zone ; en
    /// chantier, logo pâli et cercle en pointillé ; en déménagement, logo pâli et une flèche.
    /// </summary>
    private static void DrawMedallion(CanvasItem pen, Vector2 center, float radius, Color zone, Texture2D icon, ExtractionBuildingInfo info)
    {
        var faded = info.Building || info.Moving;
        // Les logos du jeu sont déjà des médaillons ronds : le logo remplit le rond, le liseré de la zone l'entoure.
        pen.DrawCircle(center + new Vector2(1, 1.5f), radius + 3f, new Color(0, 0, 0, 0.3f));
        pen.DrawCircle(center, radius + 2.5f, faded ? new Color(MedallionFill, 0.6f) : MedallionFill);
        if (info.Building)
        {
            // Le cercle en pointillé : douze traits.
            for (var k = 0; k < 12; k++)
                pen.DrawArc(center, radius + 2.5f, k * Mathf.Tau / 12, (k + 0.55f) * Mathf.Tau / 12, 4, zone, 3f, antialiased: true);
            DrawProgress(pen, center, radius + 6f, info.Progress);
        }
        else
            pen.DrawArc(center, radius + 2.5f, 0, Mathf.Tau, 40, zone, 3f, antialiased: true);

        var side = radius * 2f;
        pen.DrawTextureRect(icon, new Rect2(center - new Vector2(side, side) / 2, new Vector2(side, side)), false,
            faded ? new Color(1, 1, 1, 0.45f) : Colors.White);

        if (info.Moving)
        {
            // Une flèche orange en bas à droite : il déménage.
            var start = center + new Vector2(radius * 0.25f, radius * 0.95f);
            var end = start + new Vector2(radius * 0.9f, 0);
            var orange = new Color("#d9822b");
            pen.DrawLine(start, end, orange, 2.5f, antialiased: true);
            pen.DrawLine(end, end + new Vector2(-radius * 0.35f, -radius * 0.3f), orange, 2.5f, antialiased: true);
            pen.DrawLine(end, end + new Vector2(-radius * 0.35f, radius * 0.3f), orange, 2.5f, antialiased: true);
        }
    }

    public override void DrawLabels(MapDrawContext c)
    {
        if (c.GameView is null || !ShowsAllNames(c.Filters, c.Zoom))
            return;

        var positions = c.GameView.BuildingPositions();
        if (positions.Count == 0)
            return;

        var buildings = MapData.ExtractionBuildings(c.GameView);
        foreach (var (id, worldPos) in positions)
            if (buildings.TryGetValue(id, out var info))
                DrawName(c.Pen, c.Font, c.ToScreen(new Vector2((float)worldPos.X, (float)worldPos.Y)), IconRadius(c.Zoom), info);
    }

    /// <summary>
    /// Le nom d'un bâtiment, à droite de son icône ; pendant le chantier, les jours qu'il reste (« (chantier, 12 j) »,
    /// 16 décembre 2026) ; l'état de sa terre (28 décembre 2026).
    /// </summary>
    public static void DrawName(CanvasItem pen, Font font, Vector2 center, float radius, ExtractionBuildingInfo info) =>
        pen.DrawString(font, center + new Vector2(radius + 3, 4), info.Building ? $"{info.Name} (chantier, {info.DaysLeft} j)"
            : info.Land is { } land ? $"{info.Name} ({land})" : info.Name,
            HorizontalAlignment.Left, -1, 11, MapPalette.InkText);

    /// <summary>
    /// La progression d'un chantier (décidé le 16 décembre 2026) : un arc doré qui part du haut et fait le tour dans le sens
    /// des aiguilles d'une montre à mesure que les travaux avancent, sur un cercle gris qui montre le tour complet.
    /// </summary>
    private static void DrawProgress(CanvasItem pen, Vector2 center, float radius, double progress)
    {
        pen.DrawArc(center, radius, 0, Mathf.Tau, 40, new Color(0, 0, 0, 0.35f), 3f, antialiased: true);
        if (progress <= 0)
            return;
        var start = -Mathf.Pi / 2;
        pen.DrawArc(center, radius, start, start + (float)progress * Mathf.Tau, 40, UiTheme.Accent, 3f, antialiased: true);
    }
}
