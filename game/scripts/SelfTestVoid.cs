using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The dark between the worlds (--void-only). The yard won't seal a ship for it without a council behind the hero, and
/// it's an Ether-Aeronaut's work. A sealed ship held at the top of the sky goes out of it; the first to do it is
/// remembered. Out there the home world and its four neighbours hang with their names beside them, she flies where
/// she's steered, and a world in the way stops her. C by a world sets her down on it: a barren one has caches and can
/// be colonised for its price; its strongbox fills by the day. An empire's seat takes a tariff and buys what comes out
/// of the dark, and nobody there lifts a hand until the hero asks for the seat; then the Legate has to fall, and the
/// world is theirs. A living world's elder and a port's factor sell land their own ways. An orbital colony hangs by
/// home, and its steward counts every colony's takings. C by home brings her back down into the sky she left.
/// </summary>
public partial class SelfTest
{
    async Task VoidTest()
    {
        var (p, hud, city, sea) = (main.PlayerNode, main.HudNode, main.Economy, main.Sea);
        main.VoidPiratesRoam = false; // nobody comes up on her out there but what the test puts there
        await Frames(10);
        var book = main.VoidBookForTest;
        async Task Hold(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                if (!p.Downed) p.Stats.Heal(1e9);
                await Frames(1);
            }
        }
        void Kill(Enemy e, Enemy by) => e.TakeHitFrom(by, 1e8, false);
        void Beside(StarWorld w) // put her in the dark just over a world
        {
            (book.X, book.Y, book.Z) = (w.X, w.Y + w.Radius + 120, w.Z);
            main.TendVoidForTest();
        }
        async Task Up() // back aboard from a world's ground, and up
        {
            main.VoidActionForTest(main.StarShipForTest + new Vector3(8, 0, 0))?.Act();
            await Hold(15);
        }
        var (cinder, verdance, halcyon, lumen) = (TheVoid.Neighbours[0], TheVoid.Neighbours[1], TheVoid.Neighbours[2], TheVoid.Neighbours[3]);

        // As it was, to put back.
        var seat = city.CouncilOf(CityEconomy.Capital);
        var (wasHeroes, wasPurse, wasHolds) = (seat.Heroes.ToList(), seat.Purse, seat.Holds.ToHashSet());
        var (wasDay, wasBy, wasCrowns, wasToday) = (city.VoidDay, city.VoidBy, p.Crowns, city.Day);
        var wasSea = (sea.OwnShip, sea.ShipName, sea.Hull, sea.Voyage, sea.Steam, sea.Flies, sea.Voids, sea.Fuel, sea.ShipX, sea.ShipZ);
        var (wasClaims, wasOrbitals) = (city.VoidClaims.ToDictionary(), city.Orbitals.ToDictionary());
        (city.VoidDay, city.VoidBy) = (-1, "");
        city.VoidClaims.Clear();
        city.Orbitals.Clear();
        (book.Flights, book.Orbital) = (0, false);
        book.Landed.Clear();
        book.Opened.Clear();
        book.Welcome.Clear();
        book.Seats.Clear();
        book.Colonies.Clear();
        (sea.OwnShip, sea.ShipName, sea.Hull, sea.Voyage, sea.Steam, sea.Flies, sea.Voids, sea.Fuel) = (true, "the Wren", 100, null, true, true, false, 5000);
        (sea.ShipX, sea.ShipZ) = (Main.ShipBerth.X, Main.ShipBerth.Z);
        seat.Heroes.Remove(p.Company);

        // ---- the yard ----
        var lone = city.SeatsOf(p.Company).Any() ? null : main.VentureWantingForTest(Engines.ShipVoid);
        Check(city.SeatsOf(p.Company).Any() || lone is { Seated: false }, $"with no council behind them, the yard won't seal her for the dark ({lone?.Said()})");
        seat.Heroes.Add(p.Company);
        seat.Purse = Beyond.TillNeeded;
        string[] holds = [Halls.ColonyTown("Void Test", 2), Halls.ColonyTown("Void Test", 3), Halls.ColonyTown("Void Test", 4)];
        foreach (var h in holds) { seat.Holds.Add(h); city.Growth[h] = Settling.Walls; }
        Check(main.VentureWantingForTest(Engines.ShipVoid) is null && main.VentureWantingForTest(Engines.Orbital) is null, "with the till and three walled places, it will: the same as for the deep");
        Check(Engines.CanFit("EtherAeronaut", Engines.ShipVoid) && !Engines.CanFit("Saboteur", Engines.ShipVoid) && main.CanFitForTest(Engines.ShipVoid) == p.Hero.Classes.Contains("EtherAeronaut"),
            $"and it's an Ether-Aeronaut's work ({Engines.Makings(Engines.ShipVoid)}, and {Engines.VoidPrice:N0} crowns)");

        // ---- up, and out ----
        await Teleport(new Vector3(138, 0, 0));
        await Frames(10);
        main.BoardVesselForTest();
        var ship = main.VesselNode;
        Check(ship is not null && main.AboardShip, "at her wheel");
        if (ship is null) return;
        var top = OwnVessel.Floor(ship.GlobalPosition) + Skyboat.MostHeight;
        ship.GlobalPosition = ship.GlobalPosition with { Y = top };
        Input.ActionPress("jump");
        await Hold(150);
        Check(!main.InVoid && ship.GlobalPosition.Y > top - 2, $"a ship that only flies stops at the top of the sky ({ship.GlobalPosition.Y:0} m)");
        var masted = ship.Masted;
        var timber = ship.HullMetal;
        main.FittedForTest(Engines.ShipVoid, p.Hero.Level);
        await Frames(4);
        Check(timber < 0.1f && ship.Plated && ship.HullMetal > 0.5f, $"and she's steel now, plated and riveted, not planked (was {timber:0.0} metal, is {ship.HullMetal:0.0})");
        Check(masted && ship.Closed && !ship.Masted && !ship.SailSet, $"the yard done with her, her mast, sail and rigging are gone: a closed hull, with a hatch (had a mast {masted}, has one {ship.Masted})");
        Check(!p.Figure.Visible || !main.AboardShip, "and nobody's seen standing out on her at the wheel: it's below, on her bridge");
        var left = ship.GlobalPosition;
        var news = city.News.Count;
        await Hold(150);
        Input.ActionRelease("jump");
        Check(sea.Voids && main.InVoid && main.AboardShip && book.Flights == 1, $"sealed for the dark, and held there with Space still down, she goes out of it ({main.IndoorsNode?.Kind})");
        if (!main.InVoid) return;
        ship = main.VesselNode!;
        Check(ship.HasRockets && !ship.Masted && ship.RocketFire > 0, $"out there she's no mast or sail, and her rockets are lit (rockets {ship.HasRockets}, mast {ship.Masted}, fire {ship.RocketFire:0.0})");
        {
            var was = (book.X, book.Y, book.Z);
            ship.Halt();
            await Hold(20);
            var idle = ship.RocketFire;
            Input.ActionPress("move_forward");
            await Hold(150);
            Input.ActionRelease("move_forward");
            Check(idle > 0 && ship.RocketFire > idle * 1.6f, $"given her head, the fire out of them is long ({idle:0.0} to {ship.RocketFire:0.0} m)");
            ship.Halt();
            (book.X, book.Y, book.Z) = was;
        }
        Check(city.VoidDay == city.Day && city.VoidBy == p.Company && city.News.Count == news + 1 && hud.BannerShowing == "THE DARK BETWEEN THE WORLDS",
            $"the first ship out is remembered ({city.VoidBy}, day {city.VoidDay}; {hud.BannerShowing})");
        Check(ship.GlobalPosition.DistanceTo(Indoors.StageAt) < 1 && p.GlobalPosition.DistanceTo(ship.GlobalPosition) < 12 && Math.Abs(book.UpX - left.X) < 15 && Math.Abs(book.UpZ - left.Z) < 15,
            $"the hero's at her wheel, and where she left the sky is written down (ship {ship.GlobalPosition.DistanceTo(Indoors.StageAt):0.0} m off the middle, hero {p.GlobalPosition.DistanceTo(ship.GlobalPosition):0.0} m from her, left at {left.X:0},{left.Z:0}, written {book.UpX:0},{book.UpZ:0})");
        main.TendVoidForTest();
        Check(TheVoid.Neighbours.All(n => main.VoidWorldsForTest.Contains(n.Id)), $"the four near worlds hang in sight ({string.Join(", ", TheVoid.Neighbours.Select(n => $"{n.Name}, {n.What}"))})");
        Check(main.VoidNearForTest == "home" && main.VoidHelmActionForTest()?.Verb == "take her back down into the sky" && hud.HellsLineShowing?.Contains("back down into the sky") == true,
            $"just out of it, home's right under her ({main.VoidHelmActionForTest()?.Verb})");

        // She flies where she's steered: on, round, up.
        await Hold(90); // she stops rising once Space is let go
        var from = new Vector3((float)book.X, (float)book.Y, (float)book.Z);
        var drawn = main.VoidWorldDrawnForTest(cinder.Id);
        Input.ActionPress("move_forward");
        await Hold(120);
        Input.ActionRelease("move_forward");
        var flown = new Vector3((float)book.X, (float)book.Y, (float)book.Z);
        Check(flown.DistanceTo(from) > 80 && Mathf.Abs(flown.Y - from.Y) < 5 && ship.GlobalPosition.DistanceTo(Indoors.StageAt) < 1 && main.VoidWorldDrawnForTest(cinder.Id) != drawn,
            $"W takes her on through the dark ({flown.DistanceTo(from):0} in two seconds, {flown.Y - from.Y:0.0} up), and the worlds go by her ({drawn} to {main.VoidWorldDrawnForTest(cinder.Id)})");
        Input.ActionPress("jump");
        await Hold(60);
        Input.ActionRelease("jump");
        Check(book.Y > flown.Y + 20, $"Space takes her up ({book.Y - flown.Y:0})");
        var heading = ship.Rotation.Y;
        Input.ActionPress("move_left");
        await Hold(40);
        Input.ActionRelease("move_left");
        Check(Mathf.Abs(Mathf.AngleDifference(heading, ship.Rotation.Y)) > 0.2f, "and A brings her round");
        await Hold(90); // she loses way
        // ---- below decks: her hall, four rooms and her bridge ----
        Check(main.ShipInsideNode is { Shown: false }, "at the wheel, below decks isn't drawn: nothing outside sees it");
        main.LeaveWheelForTest();
        await Hold(20);
        var inside = main.ShipInsideNode;
        Check(main.InVoid && main.VesselNode == ship && !main.AboardShip && p.Seat is null && main.BelowDecks && inside is not null && inside.Holds(p.GlobalPosition) && p.GlobalPosition.DistanceTo(inside.BesideWheel) < 1.5f,
            $"the wheel let go out here: the hero's on their feet on her bridge, below decks ({(inside is null ? "no inside" : $"{p.GlobalPosition.DistanceTo(inside.BesideWheel):0.0} m from the wheel")}, at the wheel {main.AboardShip})");
        Check((p.Camera.CullMask & Main.FarNames) == 0, "below decks the worlds' names don't hang in the air through her plating: they're on her screen");
        if (inside is not null)
        {
            Check(inside.Shown && inside.RoomCount == 4 && string.Join(", ", inside.Rooms.Select(r => r.Name)) is var named && named.Contains("Bunks") && named.Contains("Galley") && named.Contains("Hold") && named.Contains("Engine room"),
                $"a long hall with four rooms off it, two a side ({string.Join(", ", inside.Rooms.Select(r => r.Name))})");
            inside.TendNow();
            Check(inside.HasLiveEye && inside.HasChart && inside.ScreensLive && inside.ChartMarks >= 5 && inside.GlassText.Contains("Sealed for the dark"),
                $"on her bridge: a screen off her brass eye, a chart of the worlds ({inside.ChartMarks} on it) and her glass ({inside.GlassText.Replace("\n", "; ")})");
            // Every room has a floor to stand on, and its doorway's open: walked through, not put there.
            var stood = 0;
            foreach (var (_, at) in inside.Rooms)
            {
                p.GlobalPosition = at + Vector3.Up * 0.3f;
                p.Velocity = Vector3.Zero;
                await Hold(12);
                if (inside.Holds(p.GlobalPosition) && Mathf.Abs(p.GlobalPosition.Y - at.Y) < 0.7f) stood++;
            }
            Check(stood == 4, $"each room has a deck to stand on ({stood} of 4)");
            var door = inside.Doors[0];
            p.GlobalPosition = new Vector3(inside.FootOfLadder.X, door.Y, door.Z);
            p.Rotation = Vector3.Zero;
            p.Velocity = Vector3.Zero;
            await Hold(5);
            var hallX = p.GlobalPosition.X;
            Input.ActionPress(door.X < hallX ? "move_left" : "move_right");
            await Hold(70);
            Input.ActionRelease("move_left");
            Input.ActionRelease("move_right");
            Check(Mathf.Abs(p.GlobalPosition.X - hallX) > ShipInside.HallWide / 2 + 1.5f && inside.Holds(p.GlobalPosition), $"walked out of the hall through a doorway into a room ({Mathf.Abs(p.GlobalPosition.X - hallX):0.0} m off the hall's middle)");
            Check(main.ShipInsideActionForTest(inside.LadderAt)?.Verb == "try the hatch", $"her hatch stays dogged down out here ({main.ShipInsideActionForTest(inside.LadderAt)?.Verb})");
            p.GlobalPosition = ship.DeckSpot;
            for (var i = 0; i < 90 && !inside.Holds(p.GlobalPosition); i++) await Hold(1); // the next tick of the dark puts them back, whenever it comes
            Check(inside.Holds(p.GlobalPosition) && !ship.OnDeck(p.GlobalPosition), $"and nobody's out on her deck in the dark: they're back on her bridge (talking {main.HudNode.Talking})");
            p.GlobalPosition = inside.BesideWheel;
            await Hold(6);
            var wheel = main.ShipInsideActionForTest(p.GlobalPosition);
            Check(wheel?.Verb == "take the wheel", $"the wheel on her bridge is hers to take ({wheel?.Verb})");
            wheel?.Act();
            await Hold(10);
        }
        Check(main.AboardShip && p.Seat is not null && !p.Figure.Visible && main.ShipInsideNode is { Shown: false }, $"and the wheel again: she's driven from in there, nobody seen out on her (figure {p.Figure.Visible})");
        Check((p.Camera.CullMask & Main.FarNames) != 0, "at the wheel the worlds' names hang beside them again");

        // ---- a barren world ----
        Beside(cinder);
        Check(main.VoidNearForTest == cinder.Id && main.VoidHelmActionForTest()?.Verb == "set her down on Cinder", $"close by a world she can be set down on it ({main.VoidHelmActionForTest()?.Verb})");
        Check(!main.VoidMove(new Vector3(0, -95, 0)) && main.VoidMove(new Vector3(0, 40, 0)) && main.VoidMove(new Vector3(0, -40, 0)), "a world in her way stops her; away from it she's free");
        var over = (book.X, book.Y, book.Z);
        Input.ActionPress("descend");
        await Hold(6);
        Input.ActionRelease("descend");
        await Hold(20);
        Check(main.IndoorsNode?.Kind == Main.FarWorldKind && main.StarWorldForTest == cinder && !main.AboardShip && hud.BannerShowing == "CINDER" && book.Landed.Contains(cinder.Id),
            $"C sets her down on it ({main.IndoorsNode?.Kind}; {hud.BannerShowing})");
        if (main.IndoorsNode?.Kind != Main.FarWorldKind) return;
        Check(p.GlobalPosition.DistanceTo(main.StarShipForTest) < 16 && p.GlobalPosition.Y > Indoors.StageAt.Y - 1, $"the hero stands on its ground beside her ({p.GlobalPosition.DistanceTo(main.StarShipForTest):0} m)");
        await Hold(30);
        Check(p.GlobalPosition.Y > Indoors.StageAt.Y - 1 && p.GlobalPosition.Y < Indoors.StageAt.Y + 3, $"and the ground holds ({p.GlobalPosition.Y - Indoors.StageAt.Y:0.0} m)");
        var foes = main.StarFoesForTest.Where(e => IsInstanceValid(e)).ToList();
        Check(foes.Count >= 3 && foes.All(e => e.Kind.Id == "dust_crawler" && e.Figure.GetChildCount() > 0 && e.GlobalPosition.DistanceTo(main.StarShipForTest) > 60), $"nothing lives here but what crawls in the dust, well away from the ship ({foes.Count})");
        main.TendVoidForTest();
        Check(hud.HellsLineShowing?.Contains("Cinder") == true && hud.HellsLineShowing.Contains("barren"), $"the world's named on the screen ({hud.HellsLineShowing?.Replace('\n', ' ')})");
        Check(main.StarCachesForTest.Count == 3, "three old caches on it");
        var cache = main.StarCachesForTest[0];
        var (crowns, find) = (p.Crowns, TheVoid.Cache(cinder, cache.N));
        var had = find.Items.ToDictionary(i => i.Id, i => p.Pack.Count(i.Id));
        var lid = main.VoidActionForTest(cache.At + new Vector3(1, 0, 1));
        lid?.Act();
        main.VoidActionForTest(cache.At + new Vector3(1, 0, 1))?.Act();
        Check(lid?.Verb == "open the old cache" && p.Crowns == crowns + find.Crowns && find.Items.All(i => p.Pack.Count(i.Id) == had[i.Id] + i.N),
            $"a cache pays once: {find.Crowns:N0} crowns, {string.Join(", ", find.Items.Select(i => $"{i.N} {i.Id}"))}");
        foreach (var (id, count) in find.Items) p.Pack.Take(id, count);

        // A colony on it.
        p.Crowns = 100;
        var cairn = main.VoidActionForTest(main.StarHeartForTest + new Vector3(2, 0, 2));
        cairn?.Act();
        await Frames(3);
        Check(cairn?.Verb == "the cairn" && hud.Choose("Plant a colony") && !book.Colonies.ContainsKey(cinder.Id), $"nobody's world can be colonised, for its price; not without it ({string.Join(" / ", hud.Options)})");
        p.Crowns = TheVoid.ColonyCost(cinder.Kind) + 250;
        news = city.News.Count;
        main.VoidActionForTest(main.StarHeartForTest + new Vector3(2, 0, 2))?.Act();
        await Frames(3);
        Check(hud.Choose("Plant a colony") && book.Colonies.ContainsKey(cinder.Id) && p.Crowns == 250 && city.VoidClaims.GetValueOrDefault(cinder.Id) == p.Company && city.News.Count == news + 1 && hud.BannerShowing == "A COLONY ON CINDER",
            $"paid for, the banner goes up and the world hears of it ({hud.BannerShowing}; {city.News[^1]})");
        city.Day = wasToday + 10;
        var box = main.VoidActionForTest(main.ColonyBoxForTest);
        box?.Act();
        await Frames(3);
        Check(box?.Verb == "your colony's strongbox" && hud.Choose("Take the takings") && p.Crowns == 250 + TheVoid.Income(cinder.Kind) * 10, $"ten days on there are ten days' takings in its strongbox ({p.Crowns - 250:N0} crowns)");
        main.VoidActionForTest(main.ColonyBoxForTest)?.Act();
        await Frames(3);
        Check(hud.Options.Any(o => o.StartsWith("Leave it to fill")), "and then it's empty");
        // One of the company left to crew it, and the colony's stores fill the ship's fire.
        hud.EndTalk();
        var settler = new Bond { Name = "Kessa", KindId = "apprentice", Role = BondRole.Apprentice, Trains = p.Class.Id, Level = 2 };
        main.AddBondForTest(settler);
        Check(main.CrewPostsForTest().Contains(TheVoid.ColonyPost(cinder.Id)) && main.PostToCrew(settler, TheVoid.ColonyPost(cinder.Id)) && book.Colonies[cinder.Id].Crew == 1
            && main.StarCrewForTest(settler) is { } standing && standing.GlobalPosition.DistanceTo(main.ColonyBoxForTest) < 9,
            $"one of the company can be left to crew the colony, and stands by its strongbox (posted {settler.Posted})");
        Check(TheVoid.Takings(book.Colonies[cinder.Id], city.Day + 10) == (int)Math.Round(TheVoid.Income(cinder.Kind) * 10 * (1 + TheVoid.CrewShare)), "and it takes more by the day for it");
        sea.Fuel = 5;
        main.VoidActionForTest(main.ColonyBoxForTest)?.Act();
        await Frames(3);
        Check(hud.Choose("Have them fill") && sea.Fuel == SteamWorks.MostFuel, $"the colony fills the ship's fire from its stores ({sea.Fuel:0} seconds of steam)");
        main.BringFromWatch(settler);
        Check(settler.Posted is null && book.Colonies[cinder.Id].Crew == 0 && main.StarCrewForTest(settler) is null, "sent for, they come away and it's as it was");
        main.ForgetForTest(settler);
        await Frames(2);
        hud.Choose("Not yet");
        var ownShip = main.VoidActionForTest(main.StarShipForTest + new Vector3(8, 0, 0));
        Check(ownShip?.Verb.StartsWith("go aboard") == true, $"at the ship: {ownShip?.Verb}");
        await Up();
        var off = new Vector3((float)(book.X - over.X), (float)(book.Y - over.Y), (float)(book.Z - over.Z)).Length();
        Check(main.InVoid && main.AboardShip && off < 60, $"back aboard and up, she's in the dark where she came down out of it ({main.IndoorsNode?.Kind}, aboard {main.AboardShip}, {off:0} off)");
        var chart = main.AreaChartForTest();
        Check(chart is { Title: "The dark between the worlds" } && chart.Dots!.Any(d => d.Name.StartsWith("Home")) && chart.Dots!.Any(d => d.Name.StartsWith("Cinder")) && chart.Rings is { Count: 3 },
            $"out there the map is the chart of the dark: home, the worlds found and those in sight ({chart?.Dots?.Count} on it)");
        main.TendVoidForTest();

        // ---- an empire's seat ----
        Beside(lumen);
        Check(main.VoidSetDown(), "down onto the Lumen Seat");
        await Hold(20);
        Check(main.StarWorldForTest == lumen && main.StarFoesForTest.Count == 0 && main.LegateForTest is null, "soldiers drawn up in ranks, and not one of them lifts a hand");
        Check(Main.StarFolkUnder(main.IndoorsNode!, StarPeoples.Of(lumen).Name) >= 10, $"the ranks, the Legate and the herald are all of the world's own people ({Main.StarFolkUnder(main.IndoorsNode!, StarPeoples.Of(lumen).Name)} of {StarPeoples.Of(lumen).Name})");
        p.Crowns = 1000;
        p.Pack.Add("star_metal", 1);
        var herald = main.VoidActionForTest(main.StarHeartForTest + new Vector3(2, 0, 2));
        herald?.Act();
        await Frames(3);
        Check(herald?.Verb == "speak to the herald" && hud.Options.Any(o => o.StartsWith("\"I've come for the seat")) && hud.Choose("Pay the landing tariff") && p.Crowns == 1000 - TheVoid.Tariff && book.Welcome.Contains(lumen.Id),
            $"the herald takes a tariff ({string.Join(" / ", hud.Options)})");
        await Frames(3);
        var metal = Items.Get("star_metal")!.Value;
        Check(hud.Choose("Sell what you've brought") && p.Crowns == 1000 - TheVoid.Tariff + metal * 2 && p.Pack.Count("star_metal") == 0, $"and the Throne's factors pay double for what comes out of the dark ({metal * 2:N0} for one star-metal)");
        main.VoidActionForTest(main.StarHeartForTest + new Vector3(2, 0, 2))?.Act();
        await Frames(3);
        Check(hud.Choose("\"I've come for the seat") && main.StarFoesForTest.Count == 9 && main.LegateForTest is { } l0 && l0.Stats.MaxHealth > 10_000 && hud.BannerShowing == "THE SEAT",
            $"ask for the seat, and the legions close and the Legate stands up ({main.StarFoesForTest.Count} of them, {main.LegateForTest?.Stats.MaxHealth:0} health)");
        Check(main.StarFoesForTest.All(e => e.Figure.GetChildCount() > 0), "every one of them has a body");
        var lumenFolk = StarPeoples.Of(lumen).Name;
        Check(main.StarFoesForTest.All(e => e.Figure.HasMeta("people") && e.Figure.GetMeta("people").AsString() == lumenFolk),
            $"and every one, the Legate with them, is of the people the Empire rules here ({lumenFolk}), not Tristinwold's");
        await Up();
        Check(main.IndoorsNode?.Kind == Main.FarWorldKind, "there's no running for the ship while he stands");
        news = city.News.Count;
        if (main.LegateForTest is { } legate)
        {
            Kill(legate, main.StarFoesForTest.First(e => e != legate));
            main.VoidSlainForTest(legate);
        }
        await Hold(5);
        Check(book.Seats.Contains(lumen.Id) && book.Colonies.TryGetValue(lumen.Id, out var taken) && taken.Kind == StarWorldKind.Imperial && city.VoidClaims.GetValueOrDefault(lumen.Id) == p.Company
            && city.News.Count == news + 1 && city.News[^1].Contains("imperial seat") && main.StarFoesForTest.Count == 0,
            $"the Legate down, the seat is the hero's and the legions are gone ({city.News[^1]})");
        await Up();
        Check(main.InVoid, "and now the ship's free to go");

        // ---- a living world, and another power's port ----
        Beside(verdance);
        main.VoidSetDown();
        await Hold(20);
        var beasts = main.StarFoesForTest.Where(e => IsInstanceValid(e)).ToList();
        var elder = main.VoidActionForTest(main.StarHeartForTest + new Vector3(2, 0, 2));
        elder?.Act();
        await Frames(3);
        Check(main.StarWorldForTest == verdance && beasts.Count >= 5 && beasts.Any(e => e.Kind.Id == "void_stalker") && elder?.Verb == "speak to the elder" && hud.Options.Any(o => o.StartsWith("Give the gift")),
            $"a living world has beasts ({string.Join(", ", beasts.GroupBy(e => e.Kind.Name).Select(g => $"{g.Count()} {g.Key}"))}) and people of its own, who'll take a gift for land ({string.Join(" / ", hud.Options)})");
        var folk = StarPeoples.Of(verdance);
        var vmap = main.AreaChartForTest();
        Check(vmap is { } vm && vm.Title.StartsWith("Verdance") && vm.Dots!.Any(d => d.Name.Contains("elder")) && vm.Dots!.Any(d => d.Name == sea.ShipName) && main.MapSpot().Y < Indoors.Threshold,
            $"another world has a map of its own: its ground, the ship and its people's elder ({vmap?.Title})");
        Check(Main.StarFolkUnder(main.IndoorsNode!, folk.Name) >= 7, $"its people are its own, not Tristinwold's: {folk.Name}, with a {folk.Beast}'s head and a hide of #{folk.Hide} ({Main.StarFolkUnder(main.IndoorsNode!, folk.Name)} of them)");
        hud.Choose("Not yet");
        await Up();
        Beside(halcyon);
        main.VoidSetDown();
        await Hold(20);
        var factor = main.VoidActionForTest(main.StarHeartForTest + new Vector3(2, 0, 2));
        factor?.Act();
        await Frames(3);
        Check(main.StarWorldForTest == halcyon && main.StarFoesForTest.Count == 0 && factor?.Verb == "speak to the factor" && hud.Options.Any(o => o.StartsWith("Buy a charter")) && hud.Options.Any(o => o.StartsWith("Sell what")),
            $"a port somebody else got to first: its factor buys, and its governor sells charters ({string.Join(" / ", hud.Options)})");
        var portFolk = StarPeoples.Of(halcyon);
        Check(Main.StarFolkUnder(main.IndoorsNode!, portFolk.Name) >= 8 && portFolk != folk && portFolk.Name != folk.Name,
            $"and the port's people are another people again: {portFolk.Name}, with a {portFolk.Beast}'s head and a hide of #{portFolk.Hide} ({Main.StarFolkUnder(main.IndoorsNode!, portFolk.Name)} of them)");
        hud.Choose("Not yet");
        await Up();

        // ---- the orbital colony ----
        Check(!main.VoidStationDrawnForTest(p.Company), "no orbital colony yet");
        main.FittedForTest(Engines.Orbital, p.Hero.Level);
        Check(book.Orbital && city.Orbitals.ContainsKey(p.Company) && city.News[^1].Contains("orbital colony"), $"an Ether-Aeronaut raises one, and it's a new star over Tristinwold ({city.News[^1]})");
        var ring = Main.OrbitalAtForTest(p.Company);
        (book.X, book.Y, book.Z) = (ring.X, ring.Y + 60, ring.Z);
        main.TendVoidForTest();
        Check(main.VoidStationDrawnForTest(p.Company) && main.VoidNearForTest == "orbital" && ring.Length() > TheVoid.HomeRadius + 300, $"it hangs close by the home world ({ring.Length() - TheVoid.HomeRadius:0} off it)");
        main.VoidSetDown();
        await Hold(20);
        Check(main.IndoorsNode?.Kind == Main.OrbitalKind && p.GlobalPosition.Y > Indoors.StageAt.Y - 1, "she puts in at it, and the hero's aboard the ring");
        city.Day = wasToday + 15;
        var due = TheVoid.OrbitalTakings(book, city.Day) + book.Colonies.Values.Sum(c => TheVoid.Takings(c, city.Day));
        crowns = p.Crowns;
        main.VoidActionForTest(main.OrbitalDeskForTest + new Vector3(0, 0, 2))?.Act();
        await Frames(3);
        Check(due > TheVoid.OrbitalIncome * 5 && hud.Choose("Take all of it") && p.Crowns == crowns + due && book.Colonies.Values.All(c => TheVoid.Takings(c, city.Day) == 0),
            $"its steward counts out the ring's takings and every colony's ({due:N0} crowns)");
        // The ring's inside: bigger than any ship, with rooms off its walk; its boiler fills the ship's fire; the company crews it.
        var (ringWide, ringDeep, _) = main.IndoorsNode!.Size;
        Check(ringWide >= 16 * 2 && ringDeep >= 30 * 2 && main.OrbitalRoomsForTest.Count >= 7,
            $"the ring's a good deal bigger inside than any ship, with rooms off its walk ({ringWide:0} by {ringDeep:0} m; {string.Join(", ", main.OrbitalRoomsForTest.Select(r => r.Name))})");
        var ringMap = main.AreaChartForTest();
        Check(ringMap is { Title: "Your colony above the world" } && ringMap.Boxes!.Any(r => r.Name == "The charging hall") && ringMap.Dots!.Any(m => m.Name == "The ether-boiler"), "and its map shows them");
        sea.Fuel = 40;
        var charge = main.VoidActionForTest(main.OrbitalChargeForTest);
        charge?.Act();
        Check(charge?.Verb.Contains("ether-boiler") == true && sea.Fuel == SteamWorks.MostFuel, $"its ether-boiler fills the ship's fire ({sea.Fuel:0} seconds of steam)");
        var hand = new Bond { Name = "Orla", KindId = "apprentice", Role = BondRole.Apprentice, Trains = p.Class.Id, Level = 3 };
        main.AddBondForTest(hand);
        Check(main.CrewPostsForTest().Contains(TheVoid.OrbitalPost) && main.PostToCrew(hand, TheVoid.OrbitalPost) && hand.Posted == TheVoid.OrbitalPost && !hand.Following && book.OrbitalCrew == 1,
            "one of the company can be left to crew the ring");
        Check(main.StarCrewForTest(hand) is { } atPost && atPost.GlobalPosition.Y > Indoors.StageAt.Y - 1, "and stands at a station aboard it");
        var tenDays = TheVoid.OrbitalTakings(book, city.Day + 10);
        Check(tenDays == (int)Math.Round(TheVoid.OrbitalIncome * 10 * (1 + TheVoid.CrewShare)), $"with them aboard it takes more by the day ({tenDays:N0} crowns in ten days)");
        main.VoidActionForTest(main.OrbitalDeskForTest + new Vector3(0, 0, 2))?.Act();
        await Frames(3);
        Check(hud.Choose("Send Orla back to my side") && hand.Posted is null && book.OrbitalCrew == 0 && main.StarCrewForTest(hand) is null, $"the steward sends them back to the hero's side ({string.Join(" / ", hud.Options)})");
        main.ForgetForTest(hand);
        await Frames(2);
        var theLock = main.VoidActionForTest(main.IndoorsNode!.WayOut + new Vector3(0, 0, -1));
        theLock?.Act();
        await Hold(15);
        Check(theLock?.Verb.Contains("cast off") == true && main.InVoid && main.AboardShip, "through the lock, and out into the dark again");

        // ---- home ----
        (book.X, book.Y, book.Z) = (0, TheVoid.HomeRadius + 150, 0);
        main.TendVoidForTest();
        Check(main.VoidNearForTest == "home", "over home");
        Input.ActionPress("descend");
        await Hold(6);
        Input.ActionRelease("descend");
        await Hold(30);
        ship = main.VesselNode;
        Check(main.IndoorsNode is null && main.AboardShip && ship is not null && new Vector2(ship.GlobalPosition.X - left.X, ship.GlobalPosition.Z - left.Z).Length() < 30 && ship.GlobalPosition.Y > OwnVessel.Floor(ship.GlobalPosition) + 60,
            $"C by home brings her down into the sky she left, the hero at her wheel ({(ship is null ? "no ship" : $"{ship.GlobalPosition.Y - OwnVessel.Floor(ship.GlobalPosition):0} m up")})");

        Check(ship is not null && ship.HasRockets && !ship.Masted && main.ShipInsideNode is null, $"home again she's still a closed hull with no mast: her rockets are what move her (mast {ship?.Masted})");

        // ---- at home her wheel's below too: down her hatch, and up again ----
        if (ship is not null) ship.GlobalPosition = ship.GlobalPosition with { Y = OwnVessel.Floor(ship.GlobalPosition) };
        await Frames(5);
        var lay = ship?.GlobalPosition ?? Vector3.Zero;
        main.LeaveWheelForTest();
        await Hold(10);
        inside = main.ShipInsideNode;
        Check(!main.AboardShip && main.IndoorsNode?.Kind == Main.ShipInsideKind && main.BelowDecks && inside is not null && !inside.HasLiveEye && inside.RoomCount == 4 && p.GlobalPosition.DistanceTo(inside.BesideWheel) < 1.5f,
            $"the wheel let go at home: left standing on her bridge, below ({main.IndoorsNode?.Kind})");
        if (inside is not null)
        {
            inside.TendNow();
            Check(inside.OutsideText.Contains("Take the wheel"), $"with no outside to show, her screen says where she lies ({inside.OutsideText.Replace("\n", " / ")})");
            var up = main.ShipInsideActionForTest(inside.LadderAt);
            Check(up?.Verb == "climb up through the hatch", $"the ladder at the after end goes up through her hatch ({up?.Verb})");
            up?.Act();
            await Hold(10);
            ship = main.VesselNode;
            Check(main.IndoorsNode is null && ship is not null && ship.OnDeck(p.GlobalPosition) && Flat(ship.GlobalPosition, lay) < 2, $"and out onto her deck, the ship where she was left ({(ship is null ? "no ship" : $"{Flat(ship.GlobalPosition, lay):0.0} m off")})");
            if (ship is not null)
            {
                p.GlobalPosition = ship.HatchAt + Vector3.Up * 0.4f;
                await Hold(6);
                Check(main.VesselVerbForTest?.StartsWith("go below") == true, $"E at her hatch goes below ({main.VesselVerbForTest})");
                p.GlobalPosition = ship.DeckSpot;
                await Hold(6);
                Check(main.VesselVerbForTest == "step ashore", $"anywhere else on her deck it's the way ashore: there's no wheel up here ({main.VesselVerbForTest})");
                main.GoBelowForTest();
                await Hold(10);
                inside = main.ShipInsideNode;
                var wheel = inside is null ? null : main.ShipInsideActionForTest(inside.WheelAt);
                Check(wheel?.Verb == "take the wheel", $"down her hatch, and the wheel on her bridge ({wheel?.Verb})");
                wheel?.Act();
                await Hold(10);
                Check(main.AboardShip && main.IndoorsNode is null && !p.Figure.Visible && main.VesselNode is { } back && Flat(back.GlobalPosition, lay) < 2, "takes her: driven from below, the ship seen from outside");
                main.LeaveWheelForTest();
                await Hold(6);
                main.UpTheHatchForTest();
                await Hold(6);
            }
        }
        (seat.Purse, seat.Heroes) = (wasPurse, wasHeroes);
        seat.Holds.Clear();
        foreach (var h in wasHolds) seat.Holds.Add(h);
        foreach (var h in holds) city.Growth.Remove(h);
        (city.VoidDay, city.VoidBy, p.Crowns, city.Day) = (wasDay, wasBy, wasCrowns, wasToday);
        city.VoidClaims.Clear();
        foreach (var (k, v) in wasClaims) city.VoidClaims[k] = v;
        city.Orbitals.Clear();
        foreach (var (k, v) in wasOrbitals) city.Orbitals[k] = v;
        (sea.OwnShip, sea.ShipName, sea.Hull, sea.Voyage, sea.Steam, sea.Flies, sea.Voids, sea.Fuel, sea.ShipX, sea.ShipZ) = wasSea;
        (book.Flights, book.Orbital) = (0, false);
        book.Landed.Clear();
        book.Opened.Clear();
        book.Welcome.Clear();
        book.Seats.Clear();
        book.Colonies.Clear();
        if (p.Pack.Count("imperial_seal") > 0) p.Pack.Take("imperial_seal", p.Pack.Count("imperial_seal"));
        await Teleport(new Vector3(0, 0, 0));
        await Frames(10);
    }
}
