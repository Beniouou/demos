using System.Collections.Generic;
using System.Linq;
using Demos.Application;
using Demos.Domain.Population;

namespace Demos.Game;

/// <summary>
/// Les indicateurs au choix de la barre du haut (décidé le 26 décembre 2026), dans l'ordre de la liste : chômage (au départ),
/// besoins couverts, logements libres, adhésion, stockage occupé.
/// </summary>
public enum BarIndicator { Unemployment, Needs, FreeHousing, Adhesion, Storage }

/// <summary>
/// Les chiffres d'un lieu (une commune, ou toutes pour la nation) dans la barre du haut : les mêmes que ceux du comparatif des
/// communes (moyennes pondérées par les membres des groupes). Lus dans la vue ; aucune règle du jeu ici. Sans Godot.
/// </summary>
public sealed record PlaceFigures(
    double Residents, double Unemployment, double Needs, double FreeHousing, double Adhesion, double StorageShare)
{
    public static PlaceFigures Of(IReadOnlyCollection<CommuneView> communes)
    {
        double members = 0, unemployed = 0, needs = 0, adhesion = 0;
        foreach (var group in communes.SelectMany(c => c.Classes))
        {
            members += group.Population;
            unemployed += group.Unemployed;
            needs += group.NeedsSatisfaction * group.Population;
            adhesion += group.Adhesion * group.Population;
        }
        double Mean(double sum) => members > 0 ? sum / members : 0;
        double capacity = communes.Sum(c => c.StorageCapacity);
        var residents = communes.Sum(c => c.Residents);
        return new PlaceFigures(residents, Mean(unemployed), Mean(needs), communes.Sum(c => c.HousingPlaces) - residents,
            Mean(adhesion), capacity > 0 ? communes.Sum(c => c.Stored) / capacity : 0);
    }

    public double Of(BarIndicator indicator) => indicator switch
    {
        BarIndicator.Unemployment => Unemployment,
        BarIndicator.Needs => Needs,
        BarIndicator.FreeHousing => FreeHousing,
        BarIndicator.Adhesion => Adhesion,
        _ => StorageShare,
    };

    /// <summary>
    /// Vrai si le chiffre s'écrit en rouge : chômage au-dessus du seuil de la règle, besoins sous le seuil de l'alerte de creux,
    /// logements manquants, stockage plein (les trois derniers : proposition d'affichage). L'adhésion n'a pas de seuil.
    /// </summary>
    public bool IsBad(BarIndicator indicator) => indicator switch
    {
        BarIndicator.Unemployment => Unemployment > ClassTransitions.UnemploymentThreshold,
        BarIndicator.Needs => Needs < SocietyAlerts.NeedDipThreshold,
        BarIndicator.FreeHousing => FreeHousing <= -1,
        BarIndicator.Storage => StorageShare >= 0.995,
        _ => false,
    };

    /// <summary>La colonne du comparatif qui montre cet indicateur, et si le tri qui met le pire en tête est décroissant.</summary>
    public static (ComparisonColumn Column, bool Descending) ComparisonOf(BarIndicator indicator) => indicator switch
    {
        BarIndicator.Unemployment => (ComparisonColumn.Unemployment, true),
        BarIndicator.Needs => (ComparisonColumn.Needs, false),
        BarIndicator.FreeHousing => (ComparisonColumn.FreeHousing, false),
        BarIndicator.Adhesion => (ComparisonColumn.Adhesion, false),
        _ => (ComparisonColumn.Storage, true),
    };
}
