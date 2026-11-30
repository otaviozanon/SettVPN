namespace SettVpn.Application.Servers;

public static class Sampling
{
    /// <summary>
    /// Port of Get-FairSample: keeps at most <paramref name="max"/> items spread across
    /// the whole list instead of truncating the tail.
    /// </summary>
    public static IReadOnlyList<T> Fair<T>(IReadOnlyList<T> items, int max)
    {
        if (max <= 0 || items.Count <= max)
        {
            return items;
        }

        var picked = new List<T>(max);
        for (var i = 0; i < max; i++)
        {
            var index = (int)Math.Floor(i * (double)items.Count / max);
            picked.Add(items[index]);
        }

        return picked;
    }

    /// <summary>
    /// Port of Get-SpreadSample: the lowest-ping servers are often CDN paths that are
    /// dead, so testing only the top would fail. Spread the sample over the list.
    /// </summary>
    public static IReadOnlyList<T> Spread<T>(IReadOnlyList<T> items, int max)
    {
        if (max <= 0 || items.Count <= max)
        {
            return items;
        }

        var step = Math.Max(1, (int)Math.Floor((double)items.Count / max));
        var picked = new List<T>(max);
        for (var i = 0; i < items.Count && picked.Count < max; i += step)
        {
            picked.Add(items[i]);
        }

        return picked;
    }
}
