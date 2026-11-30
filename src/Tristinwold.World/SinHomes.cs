namespace Tristinwold.World;

/// <summary>
/// Where each of the six Sins out of the Rift makes its home (see <c>Sins</c>): Wrath's forge-camp up in the Crags if
/// there are any near enough, the rest out in the wilds each in their own direction, on dry ground, clear of every
/// village, lair, and the breach where Pride keeps his vigil. The same in every world grown from the same seed.
/// </summary>
public static class SinHomes
{
    /// <summary>The six, in the order they come out: Wrath, Envy, Greed, Sloth, Gluttony, Lust.</summary>
    static readonly (double Angle, Biome? Wants)[] Ways =
    [
        (0.4, Biome.Crags), (2.6, Biome.Marsh), (4.1, null), (5.3, Biome.Marsh), (3.4, null), (1.3, null),
    ];

    public static (double X, double Z) Of(WorldGen world, int sin)
    {
        var (angle, wants) = Ways[Math.Clamp(sin, 0, Ways.Length - 1)];
        var breach = ImmortalSaga.BreachSite(world);
        (double X, double Z)? fallback = null;
        for (var i = 0; i < 160; i++)
        {
            var a = angle + (i % 8 - 3.5) * 0.09;
            var d = 640 + 40 * (i / 8);
            var (x, z) = (Math.Cos(a) * d, Math.Sin(a) * d);
            var h = world.Height(x, z);
            if (h < WorldGen.WaterLevel + 2) continue;
            if (world.SettlementsNear(x, z, 300).Any(s => s.DistanceTo(x, z) < s.Radius + 80)) continue;
            if (Raids.All.Any(r => r.DistanceTo(x, z) < 160)) continue;
            if (Math.Abs(x - breach.X) + Math.Abs(z - breach.Z) < 200) continue;
            fallback ??= (Math.Round(x), Math.Round(z));
            if (wants is null || world.BiomeAt(x, z, h) == wants) return (Math.Round(x), Math.Round(z));
        }
        return fallback ?? (Math.Cos(angle) * 700, Math.Sin(angle) * 700);
    }
}
