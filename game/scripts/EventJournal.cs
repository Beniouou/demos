using System;
using System.Collections.Generic;

namespace Demos.Game;

/// <summary>
/// Le poids d'un événement (décidé le 16 décembre 2026) : les importants sont en couleur dans le journal et les
/// notifications. Depuis le 17 décembre 2026, ce qui va au journal et en notification se règle par catégorie
/// (<see cref="MessageSettings"/>).
/// </summary>
public enum EventWeight
{
    Normal,
    Important,

    /// <summary>Le résultat d'une action du joueur : une notification au style neutre.</summary>
    Action,
}

/// <summary>
/// Un événement de la partie dans le journal : sa date de jeu, son texte, son poids, et ce qu'ouvre un clic dessus (le
/// bâtiment, la commune, le bilan…), s'il mène quelque part ; sa catégorie pour le réglage des messages
/// (17 décembre 2026), et s'il a déjà été dit en notification par l'action du joueur (chantier lancé),
/// ou s'il est trop courant pour une notification (décision ordinaire d'un organisme, 27 décembre 2026).
/// </summary>
public sealed record JournalEntry(
    DateOnly Date,
    string Text,
    EventWeight Weight = EventWeight.Normal,
    Action? Open = null,
    MessageCategory Category = MessageCategory.Reviews,
    bool AlreadyShown = false,
    bool JournalOnly = false);

/// <summary>
/// Le journal des événements (décidé le 16 décembre 2026, Socle « Retour au joueur ») : tout ce que la partie a dit au
/// joueur, daté, le plus récent d'abord ; il ne dure que la partie et ne garde que les derniers événements. Aucune règle
/// du jeu ici.
/// </summary>
public sealed class EventJournal
{
    /// <summary>Le nombre d'événements gardés : au-delà, les plus anciens s'effacent.</summary>
    public const int MaxEntries = 500;

    private readonly List<JournalEntry> _entries = [];

    /// <summary>Les événements, du plus ancien au plus récent.</summary>
    public IReadOnlyList<JournalEntry> Entries => _entries;

    /// <summary>Les événements arrivés depuis la dernière ouverture du journal.</summary>
    public int Unread { get; private set; }

    public event Action? Changed;

    public void Add(JournalEntry entry)
    {
        _entries.Add(entry);
        if (_entries.Count > MaxEntries)
            _entries.RemoveRange(0, _entries.Count - MaxEntries);
        Unread = Math.Min(Unread + 1, MaxEntries);
        Changed?.Invoke();
    }

    public void MarkRead()
    {
        if (Unread == 0)
            return;
        Unread = 0;
        Changed?.Invoke();
    }
}
