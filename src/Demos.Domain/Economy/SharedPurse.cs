namespace Demos.Domain.Economy;

/// <summary>
/// Deux caisses qui paient ensemble : la première d'abord, la seconde complète. Sert au Service commun voté par l'État : la
/// commune, qui ne paie plus de salaires, paie d'abord, puis le trésor (décidé le 27 décembre 2026).
/// </summary>
public sealed class SharedPurse(Treasury first, Treasury second) : Treasury
{
    public override double Balance => Math.Max(0, first.Balance) + Math.Max(0, second.Balance);

    public override void Deposit(double amount) => first.Deposit(amount);

    public override bool TrySpend(double amount)
    {
        if (amount > Balance)
            return false;
        var fromFirst = Math.Min(amount, Math.Max(0, first.Balance));
        return first.TrySpend(fromFirst) && second.TrySpend(Math.Min(amount - fromFirst, Math.Max(0, second.Balance)));
    }
}
