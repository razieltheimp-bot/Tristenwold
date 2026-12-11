namespace Tristinwold.Shared;

/// <summary>
/// When Vann's court takes on another character by itself: once every one of them, Vann included, is above level 15,
/// he raises one more, and so on until the court is full (the launcher's most_pcs). His brain could always ask for an
/// agent; nothing made him.
/// </summary>
public static class VannCourtGrowth
{
    /// <summary>Every one of the court has to be above this level before another is raised.</summary>
    public const int GrownAbove = 15;

    /// <summary>
    /// Another is due: there's room (fewer than <paramref name="most"/> in all), and every one of the court is known to
    /// be above <see cref="GrownAbove"/>. One whose level isn't known (never played yet, nothing heard) isn't grown.
    /// </summary>
    public static bool RaiseAnother(IEnumerable<int?> levels, int most)
    {
        var all = levels.ToList();
        return all.Count > 0 && all.Count < most && all.All(l => l > GrownAbove);
    }

    /// <summary>
    /// The class for the next one: one the court hasn't got, the Scribe first (takes on as many apprentices as they
    /// like, as the three lieutenants' classes do), then the rest in the game's own order. Every class taken: the one
    /// the court has fewest of.
    /// </summary>
    public static string NextClass(IEnumerable<string> have, IReadOnlyList<string> all)
    {
        var held = have.ToList();
        bool Has(string c) => held.Contains(c, StringComparer.OrdinalIgnoreCase);
        if (all.Contains("Scribe") && !Has("Scribe")) return "Scribe";
        return all.FirstOrDefault(c => !Has(c))
            ?? all.OrderBy(c => held.Count(h => h.Equals(c, StringComparison.OrdinalIgnoreCase))).First();
    }
}
