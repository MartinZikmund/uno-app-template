namespace AppTemplate.Core.Commands;

public static class ListUpdate
{
    /// <summary>
    /// Adds and removes only what has changed. The keyboard focus is lost when its button leaves the window, even if the
    /// same button comes back at once.
    /// </summary>
    /// <param name="sources">In the same order as last time, with some more or fewer.</param>
    public static void UpdateTo<TItem, TSource>(
        this IList<TItem> items,
        List<TSource> sources,
        Func<TItem, TSource, bool> isFor,
        Func<TSource, TItem> create)
    {
        for (var i = items.Count - 1; i >= 0; i--)
        {
            var item = items[i];
            if (!sources.Exists(source => isFor(item, source)))
            {
                items.RemoveAt(i);
            }
        }

        for (var i = 0; i < sources.Count; i++)
        {
            if (i == items.Count || !isFor(items[i], sources[i]))
            {
                items.Insert(i, create(sources[i]));
            }
        }
    }
}
