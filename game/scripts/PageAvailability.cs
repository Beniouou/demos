using Demos.Application;
using Demos.Domain.Acts;

namespace Demos.Game;

/// <summary>
/// Les pages vides (décidé le 22 décembre 2026, Socle « Données affichées, messages et pages vides ») : une page sans contenu
/// est grisée dans son menu, avec sa raison au survol, et s'ouvre dès qu'elle en a un. Organisme et Projets de recherche
/// sont « à venir » ; La Promesse n'a rien à montrer sans exil (partie sans Promesse) ; le chantier du Grand Œuvre, rien
/// avant l'acte III. Chaque raison vaut null quand la page a un contenu. Sans Godot (testé dans Demos.Tests) ; lu par
/// <see cref="MainMenu"/> à chaque image, d'où les lectures légères de <see cref="GameView"/>.
/// </summary>
public static class PageAvailability
{
    /// <summary>La raison d'une page qui n'est pas encore faite.</summary>
    public const string ComingSoon = "À venir";

    /// <summary>La Promesse : grisée quand la partie n'en a pas (bac à sable, ou nation qui continue sans elle).</summary>
    public static string? Promise(bool hasPromise) =>
        hasPromise ? null : "Sans exil : cette partie n'a pas de Promesse.";

    /// <summary>Le chantier du Grand Œuvre : grisé avant l'acte III, qui commence quand l'Œuvre est choisi.</summary>
    public static string? GreatWork(Act act) =>
        act >= Act.GreatWork ? null : "Avant l'acte III : le chantier s'ouvre quand le Grand Œuvre est choisi (Savoir → L'Athanor).";

    public static string? Promise(GameView view) => Promise(view.HasPromise);

    public static string? GreatWork(GameView view) => GreatWork(view.CurrentAct);
}
