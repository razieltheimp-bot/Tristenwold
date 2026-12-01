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
