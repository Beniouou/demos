using System;
using System.Collections.Generic;

namespace Demos.Game;

/// <summary>Les catégories de messages que le joueur règle (décidé le 17 décembre 2026, Socle « Lecture de la nation »).</summary>
public enum MessageCategory
{
    /// <summary>Chantier lancé, bâtiment terminé ou déplacé.</summary>
    Construction,
    /// <summary>Lois et budget : nationalisation par la loi.</summary>
    Laws,
    /// <summary>Routes finies et bilan des sentiers.</summary>
    Roads,
    /// <summary>La Promesse (trahison) et le Grand Œuvre (Athanor, questions, épreuves, étapes).</summary>
    PromiseAndWork,
    /// <summary>Bilans : fin du mois, saison, fin de l'année.</summary>
    Reviews,
    /// <summary>Le résultat d'une action du joueur (pose sur la carte, fondation, placement annulé…).</summary>
    Actions,
}

/// <summary>Ce que devient un message d'une catégorie.</summary>
public enum MessageChoice
{
    /// <summary>Au journal, et en notification en bas à droite.</summary>
    NotifyAndJournal,
    /// <summary>Au journal seulement.</summary>
    JournalOnly,
    /// <summary>Nulle part.</summary>
    Nothing,
}

/// <summary>
/// Le réglage des messages (décidé le 17 décembre 2026) : pour chaque catégorie, « Notification + Journal », « Journal
/// seulement » ou « Rien » (Journal → Réglage des messages). Il ne dure que la partie. Par défaut, tout est en « Notification + Journal »
/// sauf les routes (journal seulement, comme avant). Un message déjà donné en notification par l'action du joueur (chantier
/// lancé) ne se répète pas. Le bilan de l'année met toujours le jeu en pause (règle décidée le 16 décembre 2026) : seul son
/// message se règle. Sans Godot (testé dans Demos.Tests) ; aucune règle du jeu ici.
/// </summary>
public sealed class MessageSettings
{
    private readonly Dictionary<MessageCategory, MessageChoice> _choices = new()
    {
        [MessageCategory.Roads] = MessageChoice.JournalOnly,
    };

    public event Action? Changed;

    public MessageChoice Of(MessageCategory category) => _choices.GetValueOrDefault(category, MessageChoice.NotifyAndJournal);

    public void Set(MessageCategory category, MessageChoice choice)
    {
        if (Of(category) == choice)
            return;
        _choices[category] = choice;
        Changed?.Invoke();
    }

    /// <summary>
    /// Où va un message : au journal, en notification. Le résultat d'une action (<see cref="EventWeight.Action"/>) n'allait
    /// qu'en notification : en « Notification + Journal », il va aux deux, en « Journal seulement », au journal.
    /// </summary>
    public (bool Journal, bool Notify) Route(JournalEntry entry) => Of(entry.Category) switch
    {
        MessageChoice.Nothing => (false, false),
        MessageChoice.JournalOnly => (true, false),
        _ => (true, !entry.AlreadyShown),
    };

    /// <summary>Le nom d'une catégorie dans la page du réglage.</summary>
    public static string Name(MessageCategory category) => category switch
    {
        MessageCategory.Construction => "Chantiers",
        MessageCategory.Laws => "Lois et budget",
        MessageCategory.Roads => "Routes",
        MessageCategory.PromiseAndWork => "La Promesse et le Grand Œuvre",
        MessageCategory.Reviews => "Bilans (mois, saison, année)",
        _ => "Résultat de vos actions",
    };

    /// <summary>Ce que la catégorie contient, en bulle.</summary>
    public static string Description(MessageCategory category) => category switch
    {
        MessageCategory.Construction => "Chantier lancé, bâtiment terminé ou déplacé.",
        MessageCategory.Laws => "Entreprises nationalisées par une loi. Les lois qui entrent en vigueur ont toujours leur fenêtre au 1er du mois.",
        MessageCategory.Roads => "Route finie, sentiers nés ou effacés par le trafic.",
        MessageCategory.PromiseAndWork => "Trahison de La Promesse ; Athanor, questions, épreuves et étapes du Grand Œuvre.",
        MessageCategory.Reviews => "Fin du mois, nouvelle saison, bilan de l'année. Le 1er janvier met toujours le jeu en pause sur sa fenêtre.",
        _ => "Pose d'un bâtiment sur la carte, fondation, placement annulé, refondation.",
    };

    /// <summary>Le nom d'un choix.</summary>
    public static string Name(MessageChoice choice) => choice switch
    {
        MessageChoice.NotifyAndJournal => "Notification + Journal",
        MessageChoice.JournalOnly => "Journal seulement",
        _ => "Rien",
    };
}
