namespace FosolHat.Application.Money.Services;

/// <summary>A charge to a buyer's wallet: when it happened (Bangladesh date) and how much (a positive number).</summary>
public record DatedCharge(DateOnly Date, decimal Amount);

/// <summary>What a buyer owes, split by how long ago it was charged.</summary>
public record AgedAmounts(decimal Days0To7, decimal Days8To30, decimal Days31To60, decimal Over60Days)
{
    /// <summary>All four together: what they owe.</summary>
    public decimal Total => Days0To7 + Days8To30 + Days31To60 + Over60Days;
}

/// <summary>
/// Splits a buyer's debt by age. Payments pay off the oldest charges first, so what is still owed is made of the
/// newest charges: walk them from the newest back until the debt is covered, and put each in the bucket of its age.
/// </summary>
public static class DebtAging
{
    /// <param name="owed">What the buyer owes now (a positive number).</param>
    /// <param name="chargesNewestFirst">The buyer's charges, newest first.</param>
    /// <param name="today">Today in Bangladesh.</param>
    public static AgedAmounts Age(decimal owed, IReadOnlyList<DatedCharge> chargesNewestFirst, DateOnly today)
    {
        decimal days0To7 = 0;
        decimal days8To30 = 0;
        decimal days31To60 = 0;
        decimal over60Days = 0;

        var left = owed;
        foreach (var charge in chargesNewestFirst)
        {
            if (left <= 0)
            {
                break;
            }

            var part = Math.Min(left, charge.Amount);
            left -= part;

            var days = today.DayNumber - charge.Date.DayNumber;
            if (days <= 7)
            {
                days0To7 += part;
            }
            else if (days <= 30)
            {
                days8To30 += part;
            }
            else if (days <= 60)
            {
                days31To60 += part;
            }
            else
            {
                over60Days += part;
            }
        }

        // Debt older than the charges we were given (the history is read up to a limit) can only be the oldest kind.
        if (left > 0)
        {
            over60Days += left;
        }

        return new AgedAmounts(days0To7, days8To30, days31To60, over60Days);
    }
}
