using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Demos.Game.Map;

/// <summary>
/// Les modes de carte à un clic (décidés le 16 décembre 2026, Socle, « Lecture de la nation ») : un seul à la fois, par-dessus
/// les filtres du menu Carte. Monde : la carte seule.
/// </summary>
public enum MapMode
{
    World,
    /// <summary>La part de chômeurs de chaque commune.</summary>
    Unemployment,
    /// <summary>La satisfaction moyenne des besoins des habitants de chaque commune.</summary>
    Needs,
    /// <summary>La légitimité, en trois vues au choix (<see cref="LegitimacyMapView"/>).</summary>
    Legitimacy,
    /// <summary>Le propriétaire des bâtiments : État, commune, SCOP, privé.</summary>
    Owner,
}

/// <summary>Le nom, la bulle, la teinte et la légende de chaque mode, dans l'ordre de la barre.</summary>
public static class MapModes
{
    /// <summary>Au-delà de cette part de chômeurs, la couleur du mode Chômage est la plus franche (échelle d'affichage).</summary>
    public const double UnemploymentScale = 0.2;

    public static readonly IReadOnlyList<(MapMode Mode, string Name, string Tooltip)> All =
    [
        (MapMode.World, "Monde", "La carte seule, sans mode."),
        (MapMode.Unemployment, "Chômage", "La part de chômeurs dans chaque commune : plus la couleur est franche, plus il y en a (20 % et plus : la plus franche)."),
        (MapMode.Needs, "Besoins", "La satisfaction moyenne des besoins des habitants de chaque commune : plus la couleur est franche, mieux ils sont couverts."),
        (MapMode.Legitimacy, "Légitimité", "La légitimité de chaque commune, en trois vues au choix : adhésion des habitants, production par mois, pôle principal."),
        (MapMode.Owner, "Propriétaire", "Le propriétaire des bâtiments : un cercle autour de chaque bâtiment posé, un anneau des bâtiments de chaque commune."),
    ];

    public static Color Hue(MapMode mode) => mode switch
    {
        MapMode.Unemployment => UiTheme.ModeUnemployment,
        MapMode.Needs => UiTheme.ModeNeeds,
        _ => UiTheme.ModeLegitimacy,
    };

    /// <summary>La légende du mode : ses deux bouts, ou les couleurs des propriétaires.</summary>
    public static IReadOnlyList<(Color Color, string Text)> Legend(MapMode mode, LegitimacyMapView view) => mode switch
    {
        MapMode.Unemployment => [(UiTheme.ModeColor(Hue(mode), 0), "0 %"), (UiTheme.ModeColor(Hue(mode), 1), "20 % et plus")],
        MapMode.Needs => [(UiTheme.ModeColor(Hue(mode), 0), "0 %"), (UiTheme.ModeColor(Hue(mode), 1), "100 %")],
        MapMode.Legitimacy when view == LegitimacyMapView.Adhesion =>
            [(UiTheme.ModeColor(Hue(mode), 0), "0 %"), (UiTheme.ModeColor(Hue(mode), 1), "100 %")],
        MapMode.Legitimacy when view == LegitimacyMapView.MainPole =>
            [.. Demos.Domain.Politics.Orientation.All.Select(pole => (UiTheme.PoleColor(pole), pole.Code)), (UiTheme.Muted, "aucune")],
        MapMode.Legitimacy => [(UiTheme.ModeColor(Hue(mode), 0), "aucune"), (UiTheme.ModeColor(Hue(mode), 1), "la plus forte")],
        MapMode.Owner =>
        [
            (UiTheme.OwnerColor(Demos.Domain.Politics.Ownership.Public, true), "État"),
            (UiTheme.CommuneOwned, "commune"),
            (UiTheme.OwnershipColor(Demos.Domain.Politics.Ownership.Cooperative), "SCOP"),
            (UiTheme.OwnershipColor(Demos.Domain.Politics.Ownership.Private), "privé"),
        ],
        _ => [],
    };
}
