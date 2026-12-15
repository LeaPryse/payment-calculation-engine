using PaymentEngine.Domain;

namespace PaymentEngine.Engine;

public static class MonthSplitter
{
    /// <summary>Calendar-month slices of [start, end] (inclusive). Precondition: start &lt;= end.</summary>
    public static IReadOnlyList<MonthSlice> Split(DateOnly start, DateOnly end)
    {
        if (start > end)
        {
            throw new ArgumentException("start must not be after end.", nameof(start));
        }

        var slices = new List<MonthSlice>();
        var cursor = start;
        while (cursor <= end)
        {
            var monthEnd = new DateOnly(cursor.Year, cursor.Month, DateTime.DaysInMonth(cursor.Year, cursor.Month));
            var to = monthEnd < end ? monthEnd : end;
            slices.Add(new MonthSlice(cursor, to));
            if (to == DateOnly.MaxValue)
            {
                break;
            }

            cursor = to.AddDays(1);
        }

        return slices;
    }
}
