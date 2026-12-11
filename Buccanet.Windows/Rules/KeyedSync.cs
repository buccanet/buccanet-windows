namespace Buccanet.Windows.Rules;

/// <summary>
/// Brings a list shown on screen in line with a new one, keyed: rows that stay keep their place and element, new rows
/// are inserted where they belong, rows gone are removed, and a row whose content changed is replaced in place. The
/// list's virtualising control then moves only what changed, so the reader's position holds.
/// </summary>
public static class KeyedSync
{
    public static void Apply<T>(IList<T> shown, IReadOnlyList<T> wanted, Func<T, string> key)
    {
        var wantedKeys = new HashSet<string>(wanted.Select(key));
        for (var i = shown.Count - 1; i >= 0; i--)
        {
            if (!wantedKeys.Contains(key(shown[i]))) shown.RemoveAt(i);
        }
        for (var i = 0; i < wanted.Count; i++)
        {
            var item = wanted[i];
            if (i < shown.Count && key(shown[i]) == key(item))
            {
                if (!Equals(shown[i], item)) shown[i] = item;
                continue;
            }
            var found = IndexOf(shown, key(item), i + 1, key);
            if (found < 0) { shown.Insert(i, item); continue; }
            shown.RemoveAt(found);
            shown.Insert(i, item);
        }
    }

    private static int IndexOf<T>(IList<T> list, string wanted, int from, Func<T, string> key)
    {
        for (var i = from; i < list.Count; i++)
        {
            if (key(list[i]) == wanted) return i;
        }
        return -1;
    }
}
