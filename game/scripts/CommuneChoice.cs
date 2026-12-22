using System.Collections.Generic;
using System.Linq;
using Demos.Application;

namespace Demos.Game;

/// <summary>
/// Le lieu d'une page qui montre toute la nation ou une commune (Besoins, Groupes et attentes, Évolution) : « Toute la
/// nation » puis chaque commune. Depuis le 22 décembre 2026 (forme des menus, « Choix du lieu »), il se choisit dans la
/// pastille à droite de l'en-tête du panneau (<see cref="PlacePill"/>) et non plus dans une liste « Commune » de la page.
/// <see cref="SelectedId"/> est null pour toute la nation ; une commune qui disparaît rend la nation.
/// </summary>
public sealed class CommuneChoice
{
    private readonly List<CommuneView> _communes = [];

    /// <summary>La commune choisie, ou null pour toute la nation.</summary>
    public string? SelectedId { get; private set; }

    /// <summary>Les communes de la partie (une commune fondée s'ajoute ; le choix en cours est gardé).</summary>
    public void Fill(IReadOnlyList<CommuneView> communes)
    {
        _communes.Clear();
        _communes.AddRange(communes);
        if (SelectedId is { } id && communes.All(c => c.Id != id))
            SelectedId = null;
    }

    /// <summary>Les lieux de la pastille : « Toute la nation », puis chaque commune.</summary>
    public IReadOnlyList<PlaceOption> Places() =>
        [PlaceOption.Nation, .. _communes.Select(c => PlaceOption.Commune(c.Id, c.Name))];

    public void Choose(string? communeId) => SelectedId = communeId;
}
