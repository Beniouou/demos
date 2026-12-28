namespace Demos.Domain.Politics;

/// <summary>Ce qu'a coûté (ou rendu) une dépense de légitimité.</summary>
public enum LegitimacySpendingKind
{
    LawVote,
    VoteCancelled,
    Founding,
    Prefecture,
    Attach,
    Sale,
    Nationalization,

    /// <summary>L'usure mensuelle du stock (décidé le 23 novembre 2026).</summary>
    Erosion,

    /// <summary>Le vote du budget de l'État (décidé le 25 novembre 2026).</summary>
    BudgetVote,

    /// <summary>Un vote du budget annulé avant le 1er du mois (la légitimité est rendue).</summary>
    BudgetVoteCancelled,

    /// <summary>Un bâtiment communal passé à l'État (décidé le 8 décembre 2026).</summary>
    OwnerChange,

    /// <summary>La signature d'un accord entre communes (décidé le 8 décembre 2026).</summary>
    CommuneAccord,

    /// <summary>La création d'un organisme (décidé le 27 décembre 2026).</summary>
    Organization,

    /// <summary>La régénération d'une terre (décidé le 28 décembre 2026).</summary>
    LandRegeneration,
}

/// <summary>Une part du gain d'un jour : ce qu'un groupe a produit dans un pôle en acceptant une loi.</summary>
public readonly record struct LegitimacyGainKey(Orientation Pole, string LawId, string ClassId);

/// <summary>
/// Une dépense de légitimité : sa date, son pôle, le montant (négatif quand la légitimité est rendue, à l'annulation d'un
/// vote), son motif et ce qu'elle visait (l'identifiant d'une commune, d'un bâtiment… ; le nom d'un organisme,
/// qui peut être dissous et dont l'identifiant sert alors au suivant).
/// </summary>
public sealed record LegitimacySpending(DateOnly Date, Orientation Pole, double Amount, LegitimacySpendingKind Kind, string Subject);

/// <summary>Le gain d'un jour joué, groupe par groupe, loi par loi et pôle par pôle.</summary>
public sealed record LegitimacyDay(DateOnly Date, IReadOnlyDictionary<LegitimacyGainKey, double> Gains);

/// <summary>
/// Le relevé de la légitimité (décidé le 23 novembre 2026) : ce que chaque groupe produit chaque jour, et chaque dépense
/// avec son motif, gardés <see cref="Days"/> jours. C'est un relevé pour l'interface : il ne change aucune règle.
/// </summary>
public sealed class LegitimacyLedger
{
    /// <summary>Le nombre de jours gardés dans le détail.</summary>
    public const int Days = 30;

    private readonly List<LegitimacyDay> _days = [];
    private readonly List<LegitimacySpending> _spendings = [];
    private Dictionary<LegitimacyGainKey, double>? _current;

    /// <summary>Les jours joués gardés, du plus ancien au plus récent.</summary>
    public IReadOnlyList<LegitimacyDay> GainDays => _days;

    /// <summary>Les dépenses gardées, de la plus ancienne à la plus récente.</summary>
    public IReadOnlyList<LegitimacySpending> Spendings => _spendings;

    /// <summary>Ouvre le relevé d'un jour joué (un second appel le même jour repart de zéro) et oublie ce qui a plus de 30 jours.</summary>
    public void BeginDay(DateOnly date)
    {
        _current = [];
        if (_days.Count > 0 && _days[^1].Date == date)
            _days[^1] = new LegitimacyDay(date, _current);
        else
            _days.Add(new LegitimacyDay(date, _current));

        var limit = date.AddDays(-(Days - 1));
        _days.RemoveAll(d => d.Date < limit);
        _spendings.RemoveAll(s => s.Date < limit);
    }

    /// <summary>Note un gain dans le jour ouvert (sans jour ouvert, rien n'est noté).</summary>
    public void RecordGain(LegitimacyGainKey key, double amount)
    {
        if (_current is null || amount == 0)
            return;
        _current[key] = _current.GetValueOrDefault(key) + amount;
    }

    public void RecordSpending(LegitimacySpending spending)
    {
        if (spending.Amount != 0)
            _spendings.Add(spending);
    }
}
