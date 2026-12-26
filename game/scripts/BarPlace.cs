using System.Collections.Generic;
using System.Linq;

namespace Demos.Game;

/// <summary>
/// Le lieu de la barre du haut (décidé le 26 décembre 2026) : toute la nation (au départ) ou la commune choisie. Il commande
/// l'argent, les habitants, l'indicateur et les ressources de la barre. Choisir une commune, dans la barre ou ailleurs
/// (menus, carte), la montre ici ; choisir la nation ne change pas la commune des menus. Sans Godot.
/// </summary>
public sealed class BarPlace
{
    private readonly CommuneFocus _focus;

    public BarPlace(CommuneFocus focus)
    {
        _focus = focus;
        focus.Chosen += _ => IsNation = false;
    }

    public bool IsNation { get; private set; } = true;

    /// <summary>La commune montrée, ou null pour toute la nation (aussi tant qu'il n'y a pas de commune).</summary>
    public string? CommuneId(IReadOnlyList<(string Id, string Name)> communes)
    {
        if (IsNation || communes.Count == 0)
            return null;
        return communes.Any(c => c.Id == _focus.Id) ? _focus.Id : communes[0].Id;
    }

    /// <summary>Montre un lieu : une commune, ou null pour toute la nation.</summary>
    public void Show(string? communeId)
    {
        if (communeId is null)
            IsNation = true;
        else
            _focus.Select(communeId);
    }

    /// <summary>De la commune à la nation, et retour à la même commune (la première si aucune n'est choisie).</summary>
    public void Toggle(IReadOnlyList<(string Id, string Name)> communes)
    {
        if (!IsNation)
            Show(null);
        else if (communes.Count > 0)
            Show(communes.Any(c => c.Id == _focus.Id) ? _focus.Id : communes[0].Id);
    }

    /// <summary>Le lieu suivant (+1) ou précédent (−1), en faisant le tour : la nation, puis chaque commune.</summary>
    public void Step(IReadOnlyList<(string Id, string Name)> communes, int direction)
    {
        var places = communes.Select(c => (string?)c.Id).Prepend(null).ToList();
        var index = places.IndexOf(CommuneId(communes));
        Show(places[((index + direction) % places.Count + places.Count) % places.Count]);
    }
}
