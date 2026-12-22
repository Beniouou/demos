using System.Collections.Generic;

namespace Demos.Game.Map;

/// <summary>
/// Le mode de carte lié au domaine (Lecture de la nation, décidé le 21 décembre 2026) : ouvrir un domaine de la colonne de
/// gauche met la carte dans son mode (Politique → Légitimité, Société → Besoins, Économie → Propriétaire ; les autres ne
/// changent rien) ; le fermer rend le mode d'avant. Un mode choisi à la main dans la barre des modes l'emporte jusqu'à ce que
/// le joueur revienne à « Monde ». Carte cachée (Schéma de la nation en plein écran) : rien ne change. Sans Godot, pour
/// les tests : les modes sont désignés par leur nom dans la barre (<c>MapModes.All</c>).
/// </summary>
public sealed class DomainMapMode
{
    /// <summary>Le nom du mode « carte seule » dans la barre.</summary>
    public const string World = "Monde";

    /// <summary>Le mode de chaque domaine qui en a un (titres des domaines de <c>MainMenu</c>, noms des modes de la barre).</summary>
    public static readonly IReadOnlyDictionary<string, string> Links = new Dictionary<string, string>
    {
        ["Politique"] = "Légitimité",
        ["Société"] = "Besoins",
        ["Économie"] = "Propriétaire",
    };

    /// <summary>Le mode d'un domaine, ou null s'il n'en a pas (Savoir, Journal, Aide, Schéma de la nation).</summary>
    public static string? ModeOf(string? domain) => domain is not null && Links.TryGetValue(domain, out var mode) ? mode : null;

    /// <summary>Le mode affiché.</summary>
    public string Current { get; private set; } = World;

    /// <summary>Vrai tant qu'un mode choisi à la main (autre que « Monde ») tient la carte.</summary>
    public bool ByHand { get; private set; }

    // Le mode d'avant le changement fait par un domaine, rendu à sa fermeture ; null si aucun domaine n'a changé le mode.
    private string? _before;

    /// <summary>Le joueur choisit un mode dans la barre : il l'emporte sur les domaines, sauf « Monde » qui leur rend la main.</summary>
    public void ChooseByHand(string mode)
    {
        Current = mode;
        ByHand = mode != World;
        _before = null;
    }

    /// <summary>
    /// Un domaine s'ouvre (ou un autre prend sa place) ; null : le menu se ferme. Rend le mode à mettre sur la carte, ou null
    /// s'il ne change pas.
    /// </summary>
    public string? DomainChanged(string? domain, bool mapVisible)
    {
        if (!mapVisible || ByHand)
            return null;
        if (ModeOf(domain) is { } wanted)
        {
            _before ??= Current;
            return Set(wanted);
        }
        // Un domaine sans mode, ou le menu fermé : le mode d'avant revient.
        if (_before is not { } before)
            return null;
        _before = null;
        return Set(before);
    }

    private string? Set(string mode)
    {
        if (mode == Current)
            return null;
        Current = mode;
        return mode;
    }
}
