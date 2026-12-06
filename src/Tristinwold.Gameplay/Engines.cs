namespace Tristinwold.Gameplay;

/// <summary>
/// The steam an artificer can put into a hero's ship or wagon: a boiler that drives a ship along faster than the wind,
/// a lift that takes her up into the air, and a lifeboat made over into a little skyboat. Only an artificer fits one:
/// the hero, if they are one; an artificer friend on the same server, if the hero leaves the makings and an order; or,
/// for a ship, the engineers of Brasswake, for their marks. Each burns anything a fire takes, and goes further the
/// better its maker.
/// </summary>
public static class Engines
{
    public const string ShipSteam = "ship_steam", ShipFlight = "ship_flight", WagonSteam = "wagon_steam", Skyboat = "skyboat";
    /// <summary>A ship made over to go under the sea (a Saboteur's work, and nobody else's), and one made over to leave the sky (an Ether-Aeronaut's).</summary>
    public const string ShipDive = "ship_dive", ShipVoid = "ship_void", Orbital = "orbital";

    public static readonly IReadOnlyDictionary<string, (string Name, IReadOnlyList<(string Id, int N)> Needs, int Crowns)> Works = new Dictionary<string, (string, IReadOnlyList<(string, int)>, int)>
    {
        [ShipSteam] = ("a boiler and paddle-wheels for her", [("iron_ingot", 12), ("iron_nails", 24), ("scrap_iron", 10)], 300),
        [ShipFlight] = ("a lift and gas-bag, to take her up into the air", [("steel_ingot", 16), ("leather", 20), ("iron_nails", 60), ("linen", 24)], 4000),
        [WagonSteam] = ("a boiler for a wagon", [.. SteamWorks.Needs], 0),
        [Skyboat] = ("a lifeboat made over into a skyboat", [("steel_ingot", 3), ("leather", 4), ("iron_nails", 10)], 0),
        [ShipDive] = ("a pressure hull, ballast tanks and a brass eye, to take her under the sea", [("steel_ingot", 30), ("iron_nails", 80), ("leather", 24), ("scrap_iron", 20)], 0),
        [Orbital] = ("an orbital colony: a ring of sealed halls hung over the world", [("steel_ingot", 60), ("iron_nails", 150), ("plank", 80), ("linen", 40)], 0),
        [ShipVoid] = ("a sealed hull, an ether-engine and sails for the dark, to take her past the sky", [("steel_ingot", 40), ("iron_nails", 100), ("leather", 30), ("linen", 40)], 0),
    };

    /// <summary>What Osric asks for the lifeboat itself.</summary>
    public const int LifeboatPrice = 250;
    /// <summary>What the yard asks for a ship's gas and rigging when an artificer fits her lift themselves, for a sloop: a bigger ship takes more (see SeaBook.LiftScale). Far dearer than a skyboat.</summary>
    public const int GasBagPrice = 1500;
    /// <summary>What the yard asks for the plate, the glass and the dry dock to make a ship over for the deep; and for the ether-engine's casing and the sealing of her for the dark.</summary>
    public const int DivePrice = 12_000, VoidPrice = 20_000;
    /// <summary>What the yard asks to build the halls of an orbital colony and tow them up.</summary>
    public const int OrbitalPrice = 60_000;
    /// <summary>The level of a Brasswake engineer, as a maker.</summary>
    public const int IsleMaker = 15;
    /// <summary>How much faster a ship goes under steam, and in the air.</summary>
    public const double SteamPace = 1.8, FlightPace = 2.4;

    public static bool IsArtificer(string classId) => Classes.Get(classId).Calling == Calling.Artificer;

    /// <summary>The one kind of artificer that can do a work, if it takes one in particular: only a Saboteur knows how to sink a ship on purpose and bring her up again; only an Ether-Aeronaut can take one past the sky.</summary>
    public static string? MakerOf(string work) => work switch { ShipDive => "Saboteur", ShipVoid or Orbital => "EtherAeronaut", _ => null };

    /// <summary>Whether a hero of this class can fit a work themselves.</summary>
    public static bool CanFit(string classId, string work) => MakerOf(work) is { } maker ? classId == maker : IsArtificer(classId);

    /// <summary>The works a city has to stand behind (see <see cref="Beyond"/>).</summary>
    public static bool IsVenture(string work) => work is ShipDive or ShipVoid or Orbital;

    public static bool HasMakings(Pack pack, string work) => Works[work].Needs.All(n => pack.Count(n.Id) >= n.N);

    public static void TakeMakings(Pack pack, string work)
    {
        foreach (var (id, n) in Works[work].Needs) pack.Take(id, n);
    }

    public static string Makings(string work) => string.Join(", ", Works[work].Needs.Select(n => Items.Count(n.Id, n.N).ToLowerInvariant()));
}

/// <summary>A hero's order for an artificer: what they want fitted, the makings left with it, and what they'll pay whoever does it.</summary>
public sealed class WorkOrder
{
    public string Owner { get; set; } = "";
    public string Work { get; set; } = "";
    public int Pay { get; set; }
    public string? FittedBy { get; set; }
    /// <summary>The level of the artificer who fitted it: their work goes further the better they are.</summary>
    public int Level { get; set; }
    public string Key => $"{Owner}#{Work}";
}

public sealed partial class CityEconomy
{
    /// <summary>The orders heroes have left for an artificer, by owner and work.</summary>
    public Dictionary<string, WorkOrder> Orders { get; set; } = [];

    bool OrderAct(CityAction a)
    {
        switch (a.Kind)
        {
            case "order_post" when a.Contract is { Length: > 0 and <= 60 } owner && a.Item is { } work && Engines.Works.ContainsKey(work):
                var o = new WorkOrder { Owner = owner, Work = work, Pay = Math.Clamp(a.Crowns, 0, 5000) };
                if (Orders.ContainsKey(o.Key)) return false;
                Orders[o.Key] = o;
                return true;
            case "order_fit" when a.Contract is { } key && Orders.TryGetValue(key, out var open) && open.FittedBy is null && a.Item is { Length: > 0 and <= 60 } by && by != open.Owner:
                (open.FittedBy, open.Level) = (by, Math.Clamp(a.N, 1, 60));
                News.Add($"{by} has done {open.Owner}'s order: {Engines.Works[open.Work].Name}.");
                return true;
            case "order_done" when a.Contract is { } done: return Orders.Remove(done);
        }
        return false;
    }
}
