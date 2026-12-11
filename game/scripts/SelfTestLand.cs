using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.Shared;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The land's troubles and the heroes' chests (--land-only): a band of bandits on a road out of town, with its chief,
/// and none in town; barbarians in the cold north; pirates camped on a beach, cleared for their captain's chest; the
/// chest at home and aboard, kept in the shared world; and another hero's chest broken into, alone and on a server.
/// </summary>
public partial class SelfTest
{
    async Task LandTest()
    {
        await RoadBandTest();
        await CoveTest();
        await OwnChestTest();
        await BreakInTest();
    }

    /// <summary>The first spot along the roads, out of town, that's this kind of country.</summary>
    Vector3? RoadsideSpot(Func<Biome, bool> country)
    {
        var w = main.World;
        foreach (var r in w.Highways.Roads)
            for (var i = 1; i < 80; i++)
            {
                var (x, z) = r.At(r.Length * i / 80);
                if (Brigands.Roadside(w, x, z) && country(w.BiomeAt(x, z))) return new Vector3((float)x, 0, (float)z);
            }
        return null;
    }

    async Task RoadBandTest()
    {
        var p = main.PlayerNode;
        var hud = main.HudNode;
        foreach (var c in p.Companions().ToList()) c.QueueFree();
        foreach (var (country, barbarian) in new (Func<Biome, bool> Country, bool Barbarian)[] { (b => !Brigands.Barbarian(b), false), (Brigands.Barbarian, true) })
        {
            var what = barbarian ? "barbarians" : "bandits";
            if (RoadsideSpot(country) is not { } spot) { Check(false, $"a road out of town through {what}' country"); return; }
            await Teleport(spot);
            p.Stats.Heal(1e9);
            Check(main.OnTheOpenRoadForTest(p.GlobalPosition), $"out on the road at {spot.X:0},{spot.Z:0}, away from any town");
            var band = main.SpringBandForTest();
            Check(band is { Count: >= Brigands.Fewest and <= Brigands.Most }, $"a band of {what} comes out on the road ({band?.Count})");
            var (chief, man) = Brigands.Kinds(barbarian);
            Check(band![0].Kind.Id == chief && band.Skip(1).All(e => e.Kind.Id == man), $"{band.Count} {what}, with a {Bestiary.Get(chief).Name} at their head ({string.Join(", ", band.Select(e => e.Kind.Id))})");
            Check(band.All(e => e.GlobalPosition.DistanceTo(p.GlobalPosition) > 25 && !Brigands.InTown(main.World, e.GlobalPosition.X, e.GlobalPosition.Z)),
                $"out of the trees ahead or behind, not on top of the hero ({string.Join(", ", band.Select(e => $"{e.GlobalPosition.DistanceTo(p.GlobalPosition):0} m"))})");
            Check(hud.Heard(barbarian ? "Barbarians!" : "Bandits!"), "and the hero's told");
            main.ClearBandForTest();
            await Frames(5);
        }
        // Never in town: not in Tristinwold's streets, nor in Greywater's.
        await Teleport(City.PlayerStart);
        Check(!main.OnTheOpenRoadForTest(p.GlobalPosition) && main.SpringBandForTest() is null, "no band in Tristinwold");
        var greywater = main.World.Find("city:greywater")!;
        await Teleport(new Vector3((float)greywater.X, 0, (float)greywater.Z));
        Check(!main.OnTheOpenRoadForTest(p.GlobalPosition) && main.SpringBandForTest() is null && main.BandForTest.Count == 0, "nor in Greywater");
    }

    async Task CoveTest()
    {
        var p = main.PlayerNode;
        var hud = main.HudNode;
        var camps = Coves.Camps(main.World, main.Economy.Day);
        Check(camps.Count > 0, $"pirates are ashore somewhere ({camps.Count} camps)");
        var c = camps[0];
        var sea = new Vector3((float)c.SeaX, 0, (float)c.SeaZ);
        await Teleport(new Vector3((float)c.X, 0, (float)c.Z) - sea * 30);
        p.Stats.Heal(1e9);
        main.TendLandForTest();
        await Frames(10);
        main.TendLandForTest();
        var camp = main.CoveForTest;
        Check(camp is { } found && found.Cove == c && found.Tents >= 2 && found.Ship, $"{c.Name}: tents on the sand and the ship at anchor off it ({camp?.Tents} tents)");
        Check(main.CoveFoundForTest(c) && main.CoveMarksForTest.Any(m => m.Name.StartsWith(c.Name)) && hud.Heard($"Pirates ashore at {c.Name}"), "found, and on the map");
        var crew = camp!.Value.Crew;
        Check(crew.Count == c.Crew + 1 && crew.Count(e => e.Kind.Id == "pirate_captain") == 1 && crew.Count(e => e.Kind.Id == "pirate") == c.Crew,
            $"a crew of {c.Crew} and their captain ({string.Join(", ", crew.Select(e => e.Kind.Id))})");
        await Teleport(camp.Value.Chest + sea * 1.2f);
        Check(main.LandVerbForTest == "look at the captain's chest", $"the chest's guarded while they stand ({main.LandVerbForTest})");
        foreach (var e in crew) if (IsInstanceValid(e)) e.TakeHit(1e7, DamageKind.Sun, AttackKind.Spell, false, p);
        await Frames(10);
        main.TendLandForTest();
        Check(hud.Heard("The captain's chest is yours"), "the camp's cleared");
        var (crowns, kinds) = (p.Crowns, p.Pack.Contents.Count());
        Check(main.LandVerbForTest == "open the captain's chest", $"the chest's open to the hero ({main.LandVerbForTest})");
        main.LandActForTest();
        Check(p.Crowns > crowns && p.Pack.Contents.Sum(x => x.N) > 0 && hud.Heard("The captain's chest:"), $"crowns and plunder from it ({p.Crowns - crowns} crowns)");
        Check(main.LandVerbForTest == "look in the captain's chest", "and it's had");
        // A few days on, they've sailed, and pitched camp somewhere else.
        var later = Coves.Camps(main.World, main.Economy.Day + Coves.DaysEach);
        Check(!later.Contains(c), "in a few days they've moved on");
    }

    async Task OwnChestTest()
    {
        var p = main.PlayerNode;
        var hud = main.HudNode;
        var me = p.Company;
        var link = new TestLink { Status = ClientStatus.Connected };
        main.UseLinkForTest(link);
        // At home: the house's own chest, in the shared world as the house is.
        var book = main.Pursuits;
        book.House = new House { Owned = true, Built = Housing.Stages.Count, Furniture = ["chest"], Chest = new() { ["pine_log"] = 2 } };
        main.ForgetStoreSeenForTest();
        main.TendStoresForTest();
        Check(main.Economy.ChestOf(me, HeroChests.Home)?.GetValueOrDefault("pine_log") == 2, "the chest at home is in the shared world, with what was in it (not even listed as home)");
        foreach (var id in new[] { "pearl", "iron_ingot" }) if (p.Pack.Count(id) > 0) p.Pack.Take(id, p.Pack.Count(id)); // whatever the pirates had, out of the way
        p.Pack.Add("pearl", 2);
        main.OpenChestForTest(HeroChests.Home);
        Check(hud.Choose("Put in 2 Pearl") && book.House.Chest.GetValueOrDefault("pearl") == 2 && p.Pack.Count("pearl") == 0, $"you put pearls in your chest at home ({hud.TalkText})");
        Check(main.Economy.ChestOf(me, HeroChests.Home)?.GetValueOrDefault("pearl") == 2
            && link.Sent.OfType<CityTrade>().Any(t => t.Action.Kind == "store_set" && t.Action.Store?.House.Chest.GetValueOrDefault("pearl") == 2), "and the server's told");
        Check(hud.Choose("Take out 2 Pearl") && p.Pack.Count("pearl") == 2 && main.Economy.ChestOf(me, HeroChests.Home)?.GetValueOrDefault("pearl") == 0, "and take them out again");
        hud.EndTalk();

        // Aboard: the sea chest, its own in the shared world.
        p.Pack.Add("iron_ingot", 3);
        main.OpenChestForTest(HeroChests.Ship);
        Check(hud.Choose("Put in 3 Iron") && main.Economy.ChestOf(me, HeroChests.Ship)?.GetValueOrDefault("iron_ingot") == 3 && book.Chests[HeroChests.Ship].GetValueOrDefault("iron_ingot") == 3,
            $"into the sea chest, and kept in the shared world and the save ({hud.TalkText})");
        Check(link.Sent.OfType<CityTrade>().Any(t => t.Action is { Kind: "chest_put", Town: HeroChests.Ship, Item: "iron_ingot", N: 3 } && t.Action.Contract == me), "the server's told");
        Check(hud.Choose("Take out 3 Iron") && p.Pack.Count("iron_ingot") == 3 && main.Economy.ChestOf(me, HeroChests.Ship)?.GetValueOrDefault("iron_ingot") == 0
            && link.Sent.OfType<CityTrade>().Any(t => t.Action.Kind == "chest_take"), "and out again");
        // Crowns too: kept safe from a death on the road, and never copied by a break-in.
        var purse = p.Crowns;
        p.Crowns = 2400;
        main.OpenChestForTest(HeroChests.Ship);
        Check(hud.Choose("Put in 1900 crowns, and keep 500.") && p.Crowns == 500 && main.Economy.ChestOf(me, HeroChests.Ship)?.GetValueOrDefault(HeroChests.Crowns) == 1900
            && link.Sent.OfType<CityTrade>().Any(t => t.Action is { Kind: "chest_put", Item: HeroChests.Crowns, N: 1900 }), $"crowns into the sea chest, keeping some back ({hud.TalkText})");
        Check(HeroChests.Copy(main.Economy.ChestOf(me, HeroChests.Ship)).Items.Count == 0, "a break-in copies none of a chest's crowns");
        Check(hud.Choose("Take out 1,900 crowns") && p.Crowns == 2400 && main.Economy.ChestOf(me, HeroChests.Ship)?.GetValueOrDefault(HeroChests.Crowns) == 0, "and the crowns out again");
        Check(Main.CrownLines(250_000, HeroChests.CrownRoom(null)).All(l => l.N <= HeroChests.MostEach), "never more crowns in than a chest holds");
        p.Crowns = purse;
        hud.EndTalk();

        // A wagon's strongbox the world never had (a new server): the save's copy goes up whole.
        main.TradeLog.OwnWagon = true;
        book.Chests[HeroChests.Wagon] = new() { ["bread"] = 4 };
        main.Economy.Chests.Remove(HeroChests.Key(me, HeroChests.Wagon));
        main.TendLandForTest();
        Check(main.Economy.ChestOf(me, HeroChests.Wagon)?.GetValueOrDefault("bread") == 4 && link.Sent.OfType<CityTrade>().Any(t => t.Action.Kind == "chest_set" && t.Action.Town == HeroChests.Wagon),
            "a strongbox the world never had goes up from the save");
        main.UseLinkForTest(null);
    }

    async Task BreakInTest()
    {
        var p = main.PlayerNode;
        var hud = main.HudNode;
        var city = main.Economy;
        var gear = Items.All.First(i => i.Kind == ItemKind.Gear && i.Value > 0);
        await Teleport(City.PlayerStart + new Vector3(0, 0, 8));
        main.UseLinkForTest(null);

        // Alone: Dax's house on the row, with a chest in it.
        var lot = p.GlobalPosition + new Vector3(14, 0, 0);
        main.DoCity(CityAction.StoreSet(new PlayerStore { Owner = "Dax", Name = "Dax's Shop", X = lot.X, Z = lot.Z, House = new House { Owned = true, Built = Housing.Stages.Count, Furniture = ["chest"], Chest = new() { ["pearl"] = 3, [gear.Id] = 1 } } }));
        main.TendLandForTest();
        var prop = main.ChestPropsForTest.FirstOrDefault(c => c.Owner == "Dax" && c.Place == HeroChests.Home);
        Check(prop.Owner == "Dax", $"Dax's chest stands by his house on the row ({string.Join(", ", main.ChestPropsForTest.Select(c => $"{c.Owner}:{c.Place}"))})");
        await Teleport(prop.At + new Vector3(1, 0, 0));
        Check(main.LandVerbForTest == "break into Dax's chest", $"you can break into it ({main.LandVerbForTest})");
        var (pearls, crowns, pieces) = (p.Pack.Count("pearl"), p.Crowns, p.Pack.Count(gear.Id));
        main.LandActForTest();
        Check(hud.Choose("Force the lock") && p.Pack.Count("pearl") == pearls + 3 && p.Crowns == crowns + gear.Value && p.Pack.Count(gear.Id) == pieces,
            $"a copy of what's in it, gear as its worth ({p.Pack.Count("pearl") - pearls} pearls, {p.Crowns - crowns} crowns)");
        Check(city.ChestOf("Dax", HeroChests.Home)!.GetValueOrDefault("pearl") == 3 && city.ChestOf("Dax", HeroChests.Home)!.GetValueOrDefault(gear.Id) == 1, "and Dax loses nothing");
        main.BreakInForTest("Dax", HeroChests.Home);
        Check(p.Pack.Count("pearl") == pearls + 3 && hud.Heard("too lately"), "not again within the hour");
        main.ForgetBreakInsForTest();

        // On a server that keeps chests: it's asked, and it hands over the haul.
        var link = new TestLink { Status = ClientStatus.Connected };
        main.UseLinkForTest(link);
        main.ServerChestsForTest(true);
        city.Apply(HeroChests.Put("Mira", HeroChests.Wagon, "pearl", 2));
        pearls = p.Pack.Count("pearl");
        main.BreakInForTest("Mira", HeroChests.Wagon);
        Check(link.Sent.OfType<CityTrade>().Any(t => t.Action is { Kind: "chest_break", Contract: "Mira", Town: HeroChests.Wagon } && t.Action.Item == p.Company) && p.Pack.Count("pearl") == pearls,
            "on a server, it's the server that's asked");
        main.HandleForTest(new HeroSpoils(HeroChests.SpoilsFrom("Mira", HeroChests.Wagon), [new("pearl", 2)], 0, 0, 0));
        Check(p.Pack.Count("pearl") == pearls + 2 && hud.Heard("You force the lock of Mira's strongbox") && city.ChestOf("Mira", HeroChests.Wagon)!["pearl"] == 2,
            "and its haul comes to you, Mira's chest as it was");
        main.ServerChestsForTest(false);
        main.UseLinkForTest(null);
        city.Apply(CityAction.StoreShut("Dax"));
    }
}
