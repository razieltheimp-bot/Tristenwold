using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Crews at sea (--seacrews-only): a great ship of pirates puts out near the hero's ship on the open water, sees her,
/// comes alongside and boards, and the hull bar drops while they're on her deck; beaten, the captain's chest is the
/// hero's. The hero lays alongside another and boards her with E, and her crew are there. The hull bar shows only aboard,
/// planks and the shipwright mend her, and a hull at nothing tows her home. The skyboat has a hull, and crashes without
/// one. And the open sea, aboard or on a beach, sounds of the sea.
/// </summary>
public partial class SelfTest
{
    async Task SeaCrewsTest()
    {
        var (p, hud, sea) = (main.PlayerNode, main.HudNode, main.Sea);
        main.RoversRoam = false;
        p.Crowns += 5000;
        (sea.OwnShip, sea.ShipName, sea.Hull, sea.Voyage, sea.Steam, sea.Flies) = (true, "the Wren", 100, null, false, false);
        (sea.ShipX, sea.ShipZ) = (Main.ShipBerth.X, Main.ShipBerth.Z);
        sea.Hold.Clear();
        // Keeps the scripted hero on their feet through a long wait in a fight.
        async Task Hold(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                if (!p.Downed) p.Stats.Heal(1e9);
                await Frames(1);
            }
        }
        async Task<string> PlaceAt(Func<string, bool> wanted)
        {
            for (var i = 0; i < 240 && Sound.Current is { } s && !wanted(s.Place); i++) await Frames(1);
            return Sound.Current?.Place ?? "(no sound)";
        }

        // Inland: no hull bar, and the wilds, not the sea.
        await Teleport(new Vector3(-150, 0, -120));
        await Ticks(5);
        Check(!hud.HullShowing, "ashore there's no hull bar");
        var inland = await PlaceAt(s => s != "sea");
        Check(inland != "sea" && !main.SeaSoundsForTest(p.GlobalPosition).Afloat && !main.SeaSoundsForTest(p.GlobalPosition).Shore, $"inland it doesn't sound of the sea ({inland})");

        // Aboard her own ship: the hull bar.
        await Teleport(new Vector3(138, 0, 0));
        main.AdoptForTest("wolf");
        await Frames(20);
        main.BoardVesselForTest();
        var ship = main.VesselNode;
        Check(ship is not null && main.AboardShip, "you take your ship out");
        if (ship is null) return;
        await Ticks(5);
        Check(hud.HullShowing && hud.HullText.Contains("The Wren") && hud.HullValue > 99, $"aboard, the hull bar shows her ({hud.HullText})");

        // Out to the open sea.
        Vector3? found = null;
        var reach = City.OuterRadius + 260;
        for (var ring = 300f; ring < 4000 && found is null; ring += 150)
            for (var a = 0; a < 48 && found is null; a++)
            {
                var at = new Vector3(Mathf.Cos(a * Mathf.Tau / 48) * ring, 0, Mathf.Sin(a * Mathf.Tau / 48) * ring);
                if (at.Length() < reach || at.DistanceTo(Main.ShipBerth) < 320) continue;
                var deep = true;
                for (var k = 0; k < 16 && deep; k++)
                    foreach (var r in new[] { 0f, 60f, 130f })
                        deep &= main.World.Height(at.X + Mathf.Cos(k * Mathf.Tau / 16) * r, at.Z + Mathf.Sin(k * Mathf.Tau / 16) * r) < WorldGen.WaterLevel - 6;
                if (deep) found = at;
            }
        Check(found is not null, $"there's open sea out there ({found})");
        var open = found!.Value with { Y = (float)WorldGen.WaterLevel };
        main.TerrainNode.EnsureAround(open, 1);
        ship.GlobalPosition = open;
        ship.Rotation = Vector3.Zero;
        ship.Halt();
        await Frames(30);
        Check(main.OnOwnShipForTest && p.GlobalPosition.DistanceTo(ship.GlobalPosition) < 10, "she's out on the open sea, you at her wheel");
        var place = await PlaceAt(s => s == "sea");
        Check(Sound.Current is not null && place == "sea", $"out at sea it sounds of the sea ({place})");

        // Ships put out by themselves, about her, on deep water.
        main.RoversRoam = true;
        for (var i = 0; i < SeaRover.MostAbout; i++) main.WatchTheSeaForTest();
        main.RoversRoam = false;
        var about = main.RoversForTest;
        Check(about.Count is >= 1 and <= SeaRover.MostAbout && about.All(r => r.GlobalPosition.DistanceTo(ship.GlobalPosition) > SeaRover.SpawnNear - 5 && main.World.Height(r.GlobalPosition.X, r.GlobalPosition.Z) < WorldGen.WaterLevel - 3),
            $"crews put out about her on the deep water ({about.Count}: {string.Join(", ", about.Select(r => $"{r.Rover.Ship} ({r.Rover.Sort}, {r.GlobalPosition.DistanceTo(ship.GlobalPosition):0} m)"))})");
        Check(about.All(r => r.Rover.Hands is >= SeaRover.FewestHands and <= SeaRover.MostHands && r.Rover.Captain.Length > 0 && r.Scale.X > 1.3f),
            "each crew on one great ship, half as big again as hers, with a captain and a full crew");
        foreach (var r in about) r.QueueFree();
        await Frames(5);

        // One comes for her: the Lucky Tooth's pirates, a hundred metres off her beam.
        var crew = PirateCrew.Small[4];
        var rover = new SeaRover("rover:test", RoverKind.Pirates, crew.Name, crew.Ship, crew.Captain, 7, SeaRover.LevelFor(p.Hero.Level, open.Length()), crew.Id);
        var pirates = main.PutOutRoverForTest(open + Vector3.Right * 100, rover, Mathf.Pi / 2);
        await Frames(5);
        main.WatchTheSeaForTest();
        Check(pirates.Now == RoverShip.Doing.Chasing && hud.Heard(crew.Captain), $"her lookout sees you and she comes about for you ({pirates.Now})");
        for (var t = 0; t < 60 * 60 && main.FightForTest is null; t++) await Hold(1);
        Check(main.FightForTest == pirates && pirates.Now == RoverShip.Doing.Grappled && !main.AboardShip, $"she comes alongside and grapples, and you're off the wheel to meet them ({pirates.Now}, {pirates.GlobalPosition.DistanceTo(ship.GlobalPosition):0} m off)");
        await Hold(150);
        var boarders = main.RovingCrewForTest;
        var onDeck = boarders.Count(e => ship.OnDeck(e.GlobalPosition));
        Check(boarders.Count == rover.Hands && onDeck >= rover.Hands / 2, $"her crew come over the rail onto your deck ({onDeck} of {boarders.Count} on it; fight {main.FightForTest?.Rover.Ship ?? "none"}, she's {pirates.Now}; {string.Join(", ", boarders.Select(e => $"{e.Stats.Name} {e.GlobalPosition - ship.GlobalPosition}"))}; {hud.Recent(4)})");
        Check(boarders.Any(e => e.Stats.Name == crew.Captain && e.Kind.Id == "pirate_captain"), $"{crew.Captain} at their head");
        var wolf = main.CrewForTest.FirstOrDefault();
        Check(wolf is not null && !wolf.Carried && ship.OnDeck(wolf.GlobalPosition), "your company's loose on the deck to fight them");
        var hull = sea.Hull;
        await Hold(120);
        await Ticks(3);
        Check(sea.Hull < hull && hud.HullShowing && hud.HullValue < 100, $"while they're on her deck the hull goes down ({hull:0} to {sea.Hull:0}%, the bar at {hud.HullValue:0})");
        var crowns = p.Crowns;
        foreach (var e in main.RovingCrewForTest) e.TakeHitFrom(wolf!, 1e7, false);
        for (var t = 0; t < 300 && main.FightForTest is not null; t++) await Hold(1);
        Check(main.FightForTest is null && pirates.Beaten && p.Crowns > crowns + 100 && hud.Heard("captain's chest"), $"the captain and crew beaten, the captain's chest is yours (+{p.Crowns - crowns} crowns) and she's left drifting");
        Check(sea.IsBroken(crew, main.GuildBook.PlaySeconds), $"and {crew.Name} keep their heads down a while");

        // The hero lays alongside another and boards her.
        var raiders = new SeaRover("rover:test2", RoverKind.Barbarians, "the Wolfcoats", "the Grey Raven", "Asa the Grim", 6, rover.Level);
        var raven = main.PutOutRoverForTest(ship.GlobalPosition - ship.GlobalTransform.Basis.X.Normalized() * pirates.Side * Main.Alongside, raiders, ship.Rotation.Y); // off her other side
        raven.Now = RoverShip.Doing.Held;
        main.GoAboardForTest();
        await Hold(20);
        Check(main.ActionForTest()?.Verb == "board the Grey Raven", $"alongside her, E boards her ({main.ActionForTest()?.Verb})");
        main.ActionForTest()?.Act();
        await Hold(40);
        var theirs = main.RovingCrewForTest;
        Check(main.FightForTest == raven && raven.OnDeck(p.GlobalPosition), "you're over her rail and on her deck");
        Check(theirs.Count == raiders.Hands && theirs.Count(e => raven.OnDeck(e.GlobalPosition)) >= raiders.Hands - 1 && theirs.Any(e => e.Stats.Name == "Asa the Grim" && e.Kind.Id == "raider_chief"),
            $"and her crew are there, her captain with them ({theirs.Count(e => raven.OnDeck(e.GlobalPosition))} of {theirs.Count} on her deck)");
        Check(main.CrewForTest.Any(c => raven.OnDeck(c.GlobalPosition)), "your company came over with you");
        crowns = p.Crowns;
        foreach (var e in theirs) e.TakeHitFrom(wolf!, 1e7, false);
        for (var t = 0; t < 300 && main.FightForTest is not null; t++) await Hold(1);
        Check(raven.Beaten && p.Crowns > crowns, $"beaten, and her captain's chest is yours too (+{p.Crowns - crowns} crowns)");
        // Beaten, she's a prize: her armoury's yours, and she can be crewed as your own, or sold.
        Check(main.ActionForTest()?.Verb == "take the Grey Raven as a prize", $"on her deck, E takes her as a prize ({main.ActionForTest()?.Verb})");
        var fleetWas = sea.Fleet.Count;
        main.ActionForTest()?.Act();
        Check(hud.Talking && hud.Options.Any(c => c.StartsWith("Put a prize crew aboard")) && hud.Options.Any(c => c.StartsWith("Sell her to the prize court")) && raven.PrizeHold is { Count: > 0 },
            $"what's in her hold, and what to do with her: crew her or sell her ({string.Join(" | ", hud.Options)}; hold {raven.PrizeHold?.Values.Sum()})");
        Check(hud.Choose("Put a prize crew aboard"), "you put a prize crew aboard");
        await Hold(10);
        var prize = sea.Fleet.FirstOrDefault(f => f.Name == "The Grey Raven");
        Check(sea.Fleet.Count == fleetWas + 1 && prize is { Sailing: true, Crewed: true } && prize.Cargo.Values.Sum() > 0 && raven.Claimed && raven.Now == RoverShip.Doing.Leaving,
            $"she's in your fleet, crewed and sailing herself home with her hold ({prize?.Name}, {prize?.Whereabouts(main.PlaySecondsForTest)}, {prize?.Hands} hands, {prize?.Cargo.Values.Sum()} loads)");
        Check(ship.OnDeck(p.GlobalPosition) && main.ActionForTest()?.Verb != "take the Grey Raven as a prize", "and you're back aboard the Wren");
        // The first one's still drifting: sell her where she lies.
        crowns = p.Crowns;
        main.PrizeTalkForTest(pirates);
        Check(hud.Choose("Sell her to the prize court") && p.Crowns > crowns + 500 && pirates.Claimed, $"the Lucky Tooth sold to the prize court, her hold with her (+{p.Crowns - crowns} crowns)");
        // The prize makes harbour: her hold goes to the Exchange and the crowns to you; then she can be sold at the yard.
        crowns = p.Crowns;
        prize!.Arrives = main.PlaySecondsForTest - 1;
        main.TendFleetForTest();
        Check(!prize.Sailing && prize.At is null && prize.Cargo.Count == 0 && p.Crowns > crowns + 100, $"she's in, her hold sold at the Exchange (+{p.Crowns - crowns} crowns): {prize.Whereabouts(main.PlaySecondsForTest)}");
        crowns = p.Crowns;
        main.SellToYardForTest(prize);
        Check(!sea.Fleet.Contains(prize) && p.Crowns > crowns, $"and Osric buys her off you (+{p.Crowns - crowns} crowns)");

        // A hull at nothing: she's towed home, and you're put ashore.
        var lost = sea.Lost;
        sea.Hull = 0;
        await Hold(10);
        Check(sea.Hull == Knocks.Wrecked && sea.Lost == lost + 1 && Math.Abs(sea.ShipX - Main.ShipBerth.X) < 1 && Math.Abs(sea.ShipZ - Main.ShipBerth.Z) < 1,
            $"holed to nothing she's towed home to her berth at {sea.Hull:0}%");
        Check(p.GlobalPosition.DistanceTo(Main.HarbourPost) < 15 && !main.AboardShip && p.Seat is null, "and you're put ashore at the harbour");
        await Ticks(3);
        Check(!hud.HullShowing, "ashore, the hull bar's gone");

        // Mended: a plank from the pack aboard her, and Osric for the rest.
        await Frames(70); // she's drawn at her berth again
        main.BoardVesselForTest();
        await Ticks(3);
        p.Pack.Add("plank", 2);
        Check(main.AboardShip && hud.HullShowing && main.HullPackForTest.Any(o => o.StartsWith("Patch the Wren")), $"aboard at her berth, the pack offers to patch her ({string.Join(" | ", main.HullPackForTest)})");
        main.PatchForTest(skyboat: false);
        Check(Math.Abs(sea.Hull - (Knocks.Wrecked + SeaBook.PlankMends)) < 0.01 && p.Pack.Count("plank") == 1, $"a plank nailed over a hole ({sea.Hull:0}%)");
        main.LeaveVesselForTest();
        await Ticks(3);
        Check(!main.OnOwnShipForTest && !hud.HullShowing, "stepped ashore, no hull bar");
        Check(main.MendAtYardForTest(skyboat: false) && sea.Hull == 100, $"and Osric mends her for crowns ({sea.Hull:0}%)");

        // The skyboat has a hull too, and comes down without one.
        sea.Skyboat = true;
        sea.SkyFuel = 300;
        sea.SkyHull = 100;
        await Teleport(new Vector3((float)sea.SkyX + 3, 0, (float)sea.SkyZ));
        main.TendSkyboatForTest();
        await Frames(5);
        var boat = main.SkyboatNode;
        Check(boat is not null, "the skyboat's at the pier");
        if (boat is null) return;
        main.BoardSkyboatForTest();
        await Ticks(3);
        Check(main.AboardSkyboat && hud.HullShowing && hud.HullText.StartsWith("The skyboat"), $"at her helm, the hull bar's hers ({hud.HullText})");
        var health = p.Stats.Health;
        sea.SkyHull = 0;
        await Frames(5);
        Check(!main.AboardSkyboat && sea.SkyHull == Knocks.Wrecked && p.Stats.Health < health && p.Stats.Health >= 1, $"with no hull she comes down hard and throws you out ({health:0} to {p.Stats.Health:0} health, {sea.SkyHull:0}%)");
        Check(main.MendAtYardForTest(skyboat: true) && sea.SkyHull == 100, "and Osric mends her");

        // The beaches sound of the sea, away from the town.
        Vector3? beach = null;
        for (var ring = City.OuterRadius + 300f; ring < 4000 && beach is null; ring += 60)
            for (var a = 0; a < 72 && beach is null; a++)
            {
                var at = new Vector3(Mathf.Cos(a * Mathf.Tau / 72) * ring, 0, Mathf.Sin(a * Mathf.Tau / 72) * ring);
                var h = main.World.Height(at.X, at.Z);
                if (h < WorldGen.WaterLevel + 0.4 || h > WorldGen.WaterLevel + 2) continue;
                for (var k = 0; k < 8 && beach is null; k++)
                    if (main.World.Height(at.X + Mathf.Cos(k * Mathf.Tau / 8) * 12, at.Z + Mathf.Sin(k * Mathf.Tau / 8) * 12) < WorldGen.WaterLevel - 2) beach = at;
            }
        Check(beach is not null, $"there's a beach ({beach})");
        await Teleport(beach!.Value);
        place = await PlaceAt(s => s == "sea");
        Check(main.SeaSoundsForTest(p.GlobalPosition).Shore && place == "sea", $"down on the beach it's the surf you hear ({place}, area {main.Area})");
    }
}
