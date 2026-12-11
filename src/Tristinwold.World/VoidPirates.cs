using Tristinwold.Deviant;

namespace Tristinwold.World;

/// <summary>
/// Space pirates. The reavers' hulks lie where they lie and leave a ship alone; these don't. A handful of raiders hunt
/// the dark between the worlds, and now and then one comes up on a ship under way out there, well clear of home, and
/// puts her fighters out. It's the same fight as with a hulk (see <see cref="Reaving"/>): the ship's own fighters meet
/// them (or a sloop fights for herself), nobody's ship is lost to it, she can be left astern, and beaten she's stripped
/// of what she's taken. A raider beaten stays beaten as long as a hulk does, so the dark's quiet for a while after.
/// </summary>
public static class VoidPirates
{
    public const string Prefix = "raider:";
    public static bool IsRaider(Hulk h) => h.Id.StartsWith(Prefix, StringComparison.Ordinal);

    public static readonly IReadOnlyList<string> Names = ["the Null Tithe", "the Star Gibbet", "the Vacant Crown", "the Ember Wake", "the Quiet Knife", "the Long Dark's Due"];

    /// <summary>How far from home a ship must be before they'll try her; the chance one shows, each half second she's out there; and how long they leave her be after a fight.</summary>
    public const double KeepOff = 2600, Odds = 1.0 / 360, Rest = 240;
    /// <summary>How far off a raider comes out of the dark: well inside what a ship has to cover to leave her astern.</summary>
    public const double ComesUpAt = 380;

    public static bool HuntedAt(double x, double y, double z) => Math.Sqrt(x * x + y * y + z * z) > TheVoid.HomeRadius + KeepOff;

    /// <summary>
    /// A raider come up on a ship at this place: one of the handful that isn't lying beaten, a little harder than the
    /// dark she's found in, off in a direction of her own choosing. Null if they're all beaten, or it's too near home.
    /// </summary>
    public static Hulk? ComeUp(Rng rng, double x, double y, double z, Func<string, bool> beaten)
    {
        if (!HuntedAt(x, y, z)) return null;
        var free = Enumerable.Range(0, Names.Count).Where(i => !beaten(Prefix + i)).ToList();
        if (free.Count == 0) return null;
        var i = free[rng.Next(free.Count)];
        var (a, b) = (rng.NextDouble() * Math.Tau, (rng.NextDouble() - 0.5) * 0.8);
        return new Hulk(Prefix + i, Names[i], x + Math.Cos(a) * Math.Cos(b) * ComesUpAt, y + Math.Sin(b) * ComesUpAt, z + Math.Sin(a) * Math.Cos(b) * ComesUpAt, TheVoid.LevelAt(x, y, z) + 2);
    }
}
