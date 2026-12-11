namespace Tristinwold.World;

/// <summary>
/// The hero's own vessel of a kind, put by while they're in one they've taken from another hero. The hero's book has one
/// ship and one skyboat in it; a taken one sits in that place while they have her, and their own waits here, kept with
/// the save so that a game that ends in a taken vessel begins with the hero's own back where it was.
/// </summary>
public sealed class PutByHull
{
    public string Kind { get; set; } = "";
    public string Owner { get; set; } = "";
    public bool Has { get; set; }
    public string Name { get; set; } = "";
    public ShipSize Size { get; set; }
    public bool Steam { get; set; }
    public bool Flies { get; set; }
    public bool Dives { get; set; }
    public bool Voids { get; set; }
    public double Fuel { get; set; }
    public int Level { get; set; } = 1;
    public double X { get; set; }
    public double Z { get; set; }
    public double Hull { get; set; } = 100;
    public bool Belts { get; set; } = true;
    public List<string> Fittings { get; set; } = [];
}

public sealed partial class SeaBook
{
    public const string ShipKind = "ship", SkyboatKind = "skyboat";

    /// <summary>The hero's own vessel, put by while they have another hero's (see <see cref="PutByHull"/>).</summary>
    public PutByHull? PutBy { get; set; }

    /// <summary>What another game is told a ship looks like: "ship:flying:steam:large".</summary>
    public string ShipLook => ShipKind + (Flies ? ":flying" : "") + (Steam ? ":steam" : "") + (Dives ? ":dives" : "") + (Voids ? ":voids" : "") + ":" + Size.ToString().ToLowerInvariant();

    /// <summary>
    /// Another hero's vessel, taken: she goes in the hero's book where their own of that kind was, and their own is put by.
    /// False if they've one taken already, or it's no kind of vessel this book knows.
    /// </summary>
    public bool Borrow(string kind, string owner, string name, string look, double x, double z, double fuel, double hull)
    {
        if (PutBy is not null) return false;
        var parts = look.Split(':');
        if (kind == SkyboatKind)
        {
            PutBy = new PutByHull { Kind = kind, Owner = owner, Has = Skyboat, X = SkyX, Z = SkyZ, Fuel = SkyFuel, Level = SkyLevel, Hull = SkyHull, Belts = SkyBelts, Fittings = [.. SkyFittings] };
            (Skyboat, SkyX, SkyZ, SkyFuel, SkyHull, SkyBelts, SkyFittings) = (true, x, z, fuel, hull, true, []);
            return true;
        }
        if (kind != ShipKind) return false;
        PutBy = new PutByHull { Kind = kind, Owner = owner, Has = OwnShip, Name = ShipName, Size = Size, Steam = Steam, Flies = Flies, Dives = Dives, Voids = Voids, Fuel = Fuel, Level = SteamLevel, X = ShipX, Z = ShipZ, Hull = Hull };
        (OwnShip, ShipName, Steam, Flies, Dives, Voids, Fuel, ShipX, ShipZ, Hull) = (true, name, parts.Contains("steam"), parts.Contains("flying"), parts.Contains("dives"), parts.Contains("voids"), fuel, x, z, hull);
        Size = parts.Contains("large") ? ShipSize.Large : parts.Contains("medium") ? ShipSize.Medium : ShipSize.Small;
        return true;
    }

    /// <summary>The taken vessel given up, and the hero's own back in their book as it was. What was left in the taken one's firebox and of her hull, for her owner.</summary>
    public (string Kind, string Owner, double Fuel, double Hull)? GiveBack()
    {
        if (PutBy is not { } own) return null;
        PutBy = null;
        if (own.Kind == SkyboatKind)
        {
            var left = (own.Kind, own.Owner, SkyFuel, SkyHull);
            (Skyboat, SkyX, SkyZ, SkyFuel, SkyLevel, SkyHull, SkyBelts, SkyFittings) = (own.Has, own.X, own.Z, own.Fuel, own.Level, own.Hull, own.Belts, [.. own.Fittings]);
            return left;
        }
        var was = (own.Kind, own.Owner, Fuel, Hull);
        (OwnShip, ShipName, Size, Steam, Flies, Dives, Voids, Fuel, SteamLevel, ShipX, ShipZ, Hull) = (own.Has, own.Name, own.Size, own.Steam, own.Flies, own.Dives, own.Voids, own.Fuel, own.Level, own.X, own.Z, own.Hull);
        return was;
    }
}
