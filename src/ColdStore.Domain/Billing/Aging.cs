namespace ColdStore.Domain.Billing;

public sealed record AgingBuckets(decimal Balance, decimal Current, decimal Days31To60, decimal Days61To90, decimal Over90);

/// <summary>
/// Ages what a customer owes. Payments and other credits settle the oldest debits first (balance-forward, as
/// cold stores keep accounts); whatever debit remains is bucketed by how many days old it is.
/// </summary>
public static class Aging
{
    public static AgingBuckets Compute(IEnumerable<(DateOnly On, decimal Debit, decimal Credit)> entries, DateOnly asOf)
    {
        var list = entries.ToList();
        var credit = list.Sum(e => e.Credit);
        decimal current = 0, d60 = 0, d90 = 0, over = 0;
        foreach (var (on, debit, _) in list.Where(e => e.Debit > 0).OrderBy(e => e.On))
        {
            var settled = Math.Min(debit, credit);
            credit -= settled;
            var open = debit - settled;
            if (open == 0) continue;
            var age = asOf.DayNumber - on.DayNumber;
            if (age <= 30) current += open;
            else if (age <= 60) d60 += open;
            else if (age <= 90) d90 += open;
            else over += open;
        }
        var balance = list.Sum(e => e.Debit - e.Credit);
        return new AgingBuckets(balance, current, d60, d90, over);
    }
}
