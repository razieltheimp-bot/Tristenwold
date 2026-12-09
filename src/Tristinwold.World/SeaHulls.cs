namespace Tristinwold.World;

/// <summary>
/// The hulls of what the hero rides: their own ship (her <see cref="SeaBook.Hull"/>), and the skyboat, which has one now
/// too. Wrecked at sea, a ship is towed home; a skyboat that loses its hull comes down where it is. Planks from the pack
/// patch either, and the shipwright mends both for crowns.
/// </summary>
public sealed partial class SeaBook
{
    /// <summary>The skyboat's hull, 0 to 100.</summary>
    public double SkyHull { get; set; } = 100;

    /// <summary>Seat belts in the skyboat: with them in, nobody leaves her but on the ground; out, the hero can jump in the air.</summary>
    public bool SkyBelts { get; set; } = true;

    /// <summary>What the yard's fitted to the skyboat, over and above the swivel gun every one of them carries.</summary>
    public HashSet<string> SkyFittings { get; set; } = [];
    public const string FlameThrower = "flame_thrower";
    public static readonly IReadOnlyDictionary<string, (string Name, int Price, string Text)> SkyFittingKinds = new Dictionary<string, (string, int, string)>
    {
        [FlameThrower] = ("a flame thrower", 900, "the right button throws fire from her bow the way you look, off her own boiler"),
    };
    public bool HasSkyFitting(string id) => Skyboat && SkyFittings.Contains(id);

    /// <summary>A fitting bought for the skyboat: the price taken, or null with no skyboat, the thing fitted already, or too few crowns.</summary>
    public int? FitSky(string id, ref int crowns)
    {
        if (!Skyboat || !SkyFittingKinds.TryGetValue(id, out var kind) || SkyFittings.Contains(id) || crowns < kind.Price) return null;
        crowns -= kind.Price;
        SkyFittings.Add(id);
        return kind.Price;
    }

    /// <summary>What a shot from her swivel gun does, and one lick of her flame thrower (four a second), by the hero's level; and the steam each lick burns.</summary>
    public static double SkyGunShot(int level) => 28 + 6.0 * level;
    public static double SkyFlameLick(int level) => 9 + 2.2 * level;
    public const double SkyFlameBurns = 0.75;

    /// <summary>What a shipwright asks to make a hull whole, by how holed it is.</summary>
    public static int MendCost(double hull) => (int)Math.Ceiling(Math.Max(0, 100 - hull) / PlankMends) * 12;

    /// <summary>The skyboat holed: by a hard landing, or a fall.</summary>
    public void KnockSky(double amount) => SkyHull = Math.Max(0, SkyHull - amount);

    /// <summary>
    /// Wrecked on the open sea: holed to the waterline. Her crew keep her afloat and the harbour's boats tow her home to
    /// her berth, what's left of her; the cargo's gone over the side. Like being taken, without anyone taking her.
    /// </summary>
    public void Wreck(double berthX, double berthZ)
    {
        Lost++;
        Hold.Clear();
        Hull = Knocks.Wrecked;
        (ShipX, ShipZ) = (berthX, berthZ);
    }

    /// <summary>A flying ship or a skyboat with no hull left: down she comes, where she is, and she's a wreck.</summary>
    public void CrashLand(bool skyboat)
    {
        if (skyboat) SkyHull = Knocks.Wrecked;
        else Hull = Knocks.Wrecked;
    }

    /// <summary>A plank from the pack nailed over a hole: the ship's hull or the skyboat's. False if it's whole already.</summary>
    public bool Patch(bool skyboat)
    {
        if (skyboat ? SkyHull >= 100 : Hull >= 100) return false;
        if (skyboat) SkyHull = Math.Min(100, SkyHull + PlankMends);
        else Hull = Math.Min(100, Hull + PlankMends);
        return true;
    }
}
