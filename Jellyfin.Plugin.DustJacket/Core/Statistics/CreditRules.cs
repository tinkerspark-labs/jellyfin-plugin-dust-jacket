namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Decides what Dust Jacket gets credit for, from the book's values before a lookup and the values it answers with.</summary>
public static class CreditRules
{
    public static IReadOnlyDictionary<BookDetail, Credit> Evaluate(
        BookSnapshot before, BookSnapshot after, IReadOnlyDictionary<BookDetail, DataSource> origins, DateTimeOffset now)
    {
        var credits = new Dictionary<BookDetail, Credit>();
        foreach (var (detail, print) in after.Prints)
        {
            if (!origins.TryGetValue(detail, out var source))
            {
                continue;
            }

            var had = before.Prints.TryGetValue(detail, out var old);
            if (!had || old != print)
            {
                credits[detail] = new Credit(source, had ? CreditKind.Updated : CreditKind.Added, print, now);
            }
        }

        return credits;
    }
}
