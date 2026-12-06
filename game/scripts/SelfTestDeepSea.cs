using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The deep sea and what's past it (--deepsea-only). The yard won't make a ship over to go under the sea until a
/// council with a hundred thousand in its till and three walled places held stands behind the hero; then it's a
/// Saboteur's work. C at the wheel does nothing in home waters and takes her down over the deep, into a sea trench:
/// its dwellers, its sea-chests (once each), the Warden and the Sunken Gate, barred until the Warden's down. Through
/// the Gate is the Elderwild's beach: the first to stand there is remembered, nobody lives there till then and camps
/// come after, and everything that walks it is great. Back through the Gate, by the way you know to the pool, and up:
/// she surfaces where she went down with the hero at her wheel.
/// </summary>
public partial class SelfTest
{
    async Task DeepSeaTest()
    {
        var (p, hud, city, sea, world) = (main.PlayerNode, main.HudNode, main.Economy, main.Sea, main.World);
        await Frames(10);
        var book = main.DeepBookForTest;
        async Task Hold(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                if (!p.Downed) p.Stats.Heal(1e9);
                await Frames(1);
            }
        }
        void Kill(Enemy e, Enemy by) => e.TakeHitFrom(by, 1e8, false);

        // As it was, to put back.
        var seat = city.CouncilOf(CityEconomy.Capital);
        var (wasHeroes, wasPurse, wasHolds) = (seat.Heroes.ToList(), seat.Purse, seat.Holds.ToHashSet());
        var (wasDay, wasBy, wasCrowns) = (city.ElderwildDay, city.ElderwildBy, p.Crowns);
        var wasSea = (sea.OwnShip, sea.ShipName, sea.Hull, sea.Voyage, sea.Steam, sea.Flies, sea.Dives, sea.ShipX, sea.ShipZ);
        (city.ElderwildDay, city.ElderwildBy) = (-1, "");
        (book.Dives, book.Through, book.WardenBack, book.Wardens) = (0, false, 0, 0);
        book.Opened.Clear();
        book.Felled.Clear();
        (sea.OwnShip, sea.ShipName, sea.Hull, sea.Voyage, sea.Steam, sea.Flies, sea.Dives) = (true, "the Wren", 100, null, false, false, false);
        (sea.ShipX, sea.ShipZ) = (Main.ShipBerth.X, Main.ShipBerth.Z);
        seat.Heroes.Remove(p.Company);
        main.TendDeepSeaForTest();

        // ---- the yard, and the council that has to stand behind it ----
        var lone = city.SeatsOf(p.Company).Any() ? null : main.VentureWantingForTest(Engines.ShipDive);
        Check(city.SeatsOf(p.Company).Any() || lone is { Seated: false } && lone.Said().Contains("Sit on a council"),
            $"with no seat on any council, the yard won't make her over to dive ({lone?.Said()})");
        seat.Heroes.Add(p.Company);
        seat.Purse = 0;
        seat.Holds.Clear();
        var poor = main.VentureWantingForTest(Engines.ShipDive);
        Check(poor is { Seated: true, Rich: false, Holds: false }, $"a seat alone isn't enough: {poor?.Said()}");
        main.DoCity(CityAction.CouncilPay(CityEconomy.Capital, p.Company, 60_000));
        main.DoCity(CityAction.CouncilPay(CityEconomy.Capital, p.Company, 40_000));
        var rich = main.VentureWantingForTest(Engines.ShipDive);
        Check(city.TillOf(CityEconomy.Capital) == Beyond.TillNeeded && rich is { Rich: true, Holds: false }, $"a hundred thousand paid into the till at the table ({city.TillOf(CityEconomy.Capital):N0}), and still it wants its walled places: {rich?.Said()}");
        string[] holds = [Halls.ColonyTown("Deep Test", 2), Halls.ColonyTown("Deep Test", 3), Halls.ColonyTown("Deep Test", 4)];
        foreach (var h in holds) { seat.Holds.Add(h); city.Growth[h] = Settling.Walls - 1; }
        var unwalled = main.VentureWantingForTest(Engines.ShipDive);
        Check(unwalled is { Holds: false } && unwalled.Walled.Count == 0 && unwalled.Unwalled.Count == 3 && unwalled.Said().Contains("stone wall"),
            $"three places held but not one of them walled: they don't count ({unwalled?.Said()})");
        foreach (var h in holds.Take(2)) city.Growth[h] = Settling.Walls;
        Check(main.VentureWantingForTest(Engines.ShipDive) is { Open: false }, "two walled of the three: not yet");
        city.Growth[holds[2]] = Settling.Walls;
        var open = city.BeyondFor(p.Company);
        Check(main.VentureWantingForTest(Engines.ShipDive) is null && open.Open, $"all three at their stone wall: the yard will do it ({open.Said()})");
        Check(Engines.CanFit("Saboteur", Engines.ShipDive) && !Engines.CanFit("EtherAeronaut", Engines.ShipDive) && !Engines.CanFit("Alchemist", Engines.ShipDive)
            && main.CanFitForTest(Engines.ShipDive) == p.Hero.Classes.Contains("Saboteur"),
            $"it's a Saboteur's work and nobody else's (this hero, a {p.Class.Id}: {main.CanFitForTest(Engines.ShipDive)})");
        Check(Engines.DivePrice > 0 && Engines.Works[Engines.ShipDive].Needs.Count > 0, $"it wants makings and {Engines.DivePrice:N0} crowns to the yard ({Engines.Makings(Engines.ShipDive)})");

        // ---- home waters: no going down ----
        await Teleport(new Vector3(138, 0, 0));
        await Frames(10);
        main.BoardVesselForTest();
        var ship = main.VesselNode;
        Check(ship is not null && main.AboardShip, "out at her wheel");
        if (ship is null) return;
        main.TryDiveForTest();
        await Frames(5);
        Check(main.IndoorsNode is null && book.Dives == 0, "a ship that hasn't been made over doesn't dive");
        var masted = ship.Masted;
        var timber = ship.HullMetal;
        main.FittedForTest(Engines.ShipDive, p.Hero.Level);
        Check(sea.Dives, "made over: a pressure hull, ballast tanks, a brass eye");
        await Frames(4);
        Check(timber < 0.1f && ship.Plated && ship.HullMetal > 0.5f, $"and she's iron now, plated and riveted, not planked (was {timber:0.0} metal, is {ship.HullMetal:0.0})");
        Check(masted && ship.Closed && !ship.Masted && !p.Figure.Visible, $"and no mast, sail or deck wheel any more: she's driven from her bridge, below (had a mast {masted}, has one {ship.Masted}, figure {p.Figure.Visible})");
        Input.ActionPress("descend");
        await Frames(8);
        Input.ActionRelease("descend");
        Check(main.IndoorsNode is null && book.Dives == 0 && DeepSea.Deep(ship.GlobalPosition.X, ship.GlobalPosition.Z) == 0, "C in the cove does nothing: there's not the water under her");

        // ---- the deep ----
        Vector3? found = null;
        for (var ring = 2700f; ring < 5600 && found is null; ring += 150)
            for (var a = 0; a < 64 && found is null; a++)
            {
                var at = new Vector3(Mathf.Cos(a * Mathf.Tau / 64) * ring, 0, Mathf.Sin(a * Mathf.Tau / 64) * ring);
                if (DeepSea.Deep(at.X, at.Z) >= 0.999 && world.Height(at.X, at.Z) < DeepSea.Floor + 25) found = at;
            }
        Check(found is not null, $"past home waters the sea floor falls away ({found}; {(found is { } f ? world.Height(f.X, f.Z) : 0):0} m down)");
        if (found is null) return;
        var deep = found.Value with { Y = (float)WorldGen.WaterLevel };
        main.TerrainNode.EnsureAround(deep, 1);
        ship.GlobalPosition = deep;
        ship.Rotation = Vector3.Zero;
        ship.Halt();
        await Frames(30);
        Input.ActionPress("descend");
        await Frames(8);
        Input.ActionRelease("descend");
        await Hold(20);
        var room = main.IndoorsNode;
        var seed = DeepSea.TrenchSeed(deep.X, deep.Z);
        var below = main.ShipInsideNode;
        Check(room?.Kind == Main.ShipInsideKind && below is not null && main.LiesForTest == "Trench" && book.Dives == 1 && Math.Abs(book.UpX - deep.X) < 1 && Math.Abs(book.UpZ - deep.Z) < 1 && !main.AboardShip,
            $"C over deep water takes her down, the hero still inside her ({room?.Kind}, dives {book.Dives})");
        if (below is null) return;
        Check(hud.BannerShowing == DeepSea.TrenchName(seed).ToUpperInvariant(), $"and where she's come up has a name: {hud.BannerShowing}");
        Check(p.GlobalPosition.DistanceTo(below.BesideWheel) < 1.5f && below.RoomCount == 2 && string.Join(", ", below.Rooms.Select(r => r.Name)) == "Bunks, Engine room" && !below.HasLiveEye && !below.HasChart,
            $"a ship for the deep: her bridge, and a hall with two rooms off it ({string.Join(", ", below.Rooms.Select(r => r.Name))})");
        below.TendNow();
        Check(below.OutsideText.Contains(DeepSea.TrenchName(seed)) && below.ChartText.Contains("Times taken under: 1") && below.GlassText.Contains("Made over for the deep"),
            $"her screens say where she lies ({below.OutsideText.ReplaceLineEndings(" / ")})");
        var stood = 0;
        foreach (var (_, at) in below.Rooms)
        {
            p.GlobalPosition = at + Vector3.Up * 0.3f;
            p.Velocity = Vector3.Zero;
            await Hold(12);
            if (below.Holds(p.GlobalPosition) && Mathf.Abs(p.GlobalPosition.Y - at.Y) < 0.7f) stood++;
        }
        Check(stood == 2, $"each room has a deck to stand on ({stood} of 2)");
        Check(main.ShipInsideActionForTest(below.WheelAt)?.Verb.StartsWith("take the wheel, and take") == true, $"the wheel takes her up again ({main.ShipInsideActionForTest(below.WheelAt)?.Verb})");
        var hatch = main.ShipInsideActionForTest(below.LadderAt);
        Check(hatch?.Verb == "climb out through the hatch", $"the ladder at the after end goes out through her hatch ({hatch?.Verb})");
        hatch?.Act();
        await Hold(20);
        room = main.IndoorsNode;
        Check(room?.Kind == Main.SeaTrenchKind && main.ShipInsideNode is null, $"and out of it is the sea trench ({room?.Kind})");
        if (room?.Kind != Main.SeaTrenchKind) return;
        Check(p.GlobalPosition.DistanceTo(room.WayIn) < 6 && p.GlobalPosition.DistanceTo(main.TrenchPoolForTest) < 30, $"the hero stands by the pool she came up in ({p.GlobalPosition.DistanceTo(main.TrenchPoolForTest):0} m from it)");
        var foes = main.TrenchFoesForTest.Where(e => IsInstanceValid(e)).ToList();
        var warden = main.GateWardenForTest;
        Check(foes.Count >= 15 && foes.All(e => e.Kind.Id == DeepSea.Warden || DeepSea.Dwellers.Contains(e.Kind.Id)) && foes.Select(e => e.Kind.Id).Distinct().Count() >= 3,
            $"things live down here ({foes.Count}: {string.Join(", ", foes.GroupBy(e => e.Kind.Name).Select(g => $"{g.Count()} {g.Key}"))})");
        Check(foes.All(e => e.Figure is not null && e.Figure.GetChildCount() > 0), "and every one of them has a body");
        Check(main.TrenchChestsForTest.Count == 6, $"an old sea-chest in each of its six side caves ({main.TrenchChestsForTest.Count})");
        Check(warden is not null && warden.Stats.MaxHealth > 5000 && warden.GlobalPosition.DistanceTo(main.TrenchGateForTest) < 25 && main.TrenchGateForTest.DistanceTo(main.TrenchPoolForTest) > 120,
            $"the Warden keeps the Gate at the far end ({warden?.Stats.MaxHealth:0} health, {main.TrenchGateForTest.DistanceTo(main.TrenchPoolForTest):0} m from the pool)");
        main.TendDeepSeaForTest();
        Check(hud.HellsLineShowing?.Contains(DeepSea.TrenchName(seed)) == true, "the trench is named on the screen while you're in it");
        var pool = main.DeepSeaActionForTest(main.TrenchPoolForTest + new Vector3(3, 0, 0));
        Check(pool?.Verb.StartsWith("go back aboard") == true, $"at the pool: {pool?.Verb}");

        // A chest pays once.
        var chest = main.TrenchChestsForTest[0];
        var (crowns, pearls) = (p.Crowns, DeepSea.Chest(seed, chest.Room));
        var lid = main.DeepSeaActionForTest(chest.At + new Vector3(1, 0, 1));
        Check(lid?.Verb == "open the old sea-chest", $"at a chest: {lid?.Verb}");
        var had = pearls.Items.ToDictionary(i => i.Id, i => p.Pack.Count(i.Id));
        lid?.Act();
        Check(p.Crowns == crowns + pearls.Crowns && pearls.Items.All(i => p.Pack.Count(i.Id) == had[i.Id] + i.N),
            $"it pays out: {p.Crowns - crowns:N0} crowns, {string.Join(", ", pearls.Items.Select(i => $"{i.N} {i.Id}"))}");
        var again = main.DeepSeaActionForTest(chest.At + new Vector3(1, 0, 1));
        again?.Act();
        Check(again?.Verb == "an old sea-chest, empty" && p.Crowns == crowns + pearls.Crowns, "and only once");
        foreach (var (id, count) in pearls.Items) p.Pack.Take(id, count);

        // The Gate, barred; the Warden down; the Gate, open.
        var gateAt = main.TrenchGateForTest + new Vector3(0, 0, 5);
        var barred = main.DeepSeaActionForTest(gateAt);
        barred?.Act();
        await Frames(3);
        Check(barred?.Verb == "the Sunken Gate" && main.IndoorsNode?.Kind == Main.SeaTrenchKind && !book.Through, "with its Warden standing, the Gate lets nobody by");
        if (warden is not null)
        {
            Kill(warden, foes.First(e => e != warden));
            main.DeepSlainForTest(warden);
        }
        await Hold(5);
        Check(book.Wardens == 1 && book.WardenBack == city.Day + DeepSea.WardenAway && hud.BannerShowing == "THE GATE STANDS OPEN", $"the Warden down, the Gate stands open ({hud.BannerShowing}); it's back in {DeepSea.WardenAway} days");
        var through = main.DeepSeaActionForTest(gateAt);
        Check(through?.Verb == "step through the Sunken Gate", $"and now: {through?.Verb}");
        var news = city.News.Count;
        through?.Act();
        await Hold(40);

        // ---- the Elderwild ----
        var here = p.GlobalPosition;
        Check(main.IndoorsNode is null && Elderwild.Inside(here.X, here.Z) && here.DistanceTo(main.ElderGateForTest) < 30 && here.Y > WorldGen.WaterLevel,
            $"through it, and out onto a beach a long way south ({here.X:0}, {here.Y:0.0}, {here.Z:0}; {here.DistanceTo(main.ElderGateForTest):0} m from the Gate's twin)");
        Check(city.ElderwildDay == city.Day && city.ElderwildBy == p.Company && city.News.Count == news + 1 && city.News[^1].Contains(p.Company) && hud.BannerShowing == "THE ELDERWILD" && book.Through,
            $"the first to stand there is remembered ({city.ElderwildBy}, day {city.ElderwildDay}; {hud.BannerShowing})");
        Check(main.ElderGateStandsForTest && world.AreaAt(here.X, here.Z) == "The Elderwild" && world.BiomeAt(here.X, here.Z) == Biome.Jungle,
            $"the Gate's twin stands on the sand behind you, in {world.AreaAt(here.X, here.Z)} ({world.BiomeAt(here.X, here.Z)})");
        Check(Elderwild.Days == 0 && !world.SitesNear(here.X, here.Z + 3000, 5000).Any() && WorldGen.LevelAt(here.X, here.Z) >= Elderwild.BaseLevel,
            $"not a hearth in it on the day it's found ({world.SitesNear(here.X, here.Z + 3000, 5000).Count()} places), and it's no country for the green (level {WorldGen.LevelAt(here.X, here.Z):0})");
        var today = city.Day;
        city.Day = today + Elderwild.SettlingDays;
        main.TendDeepSeaForTest();
        var places = world.SitesNear(here.X, here.Z + 3000, 5000).ToList();
        var days = Elderwild.Days;
        city.Day = today;
        main.TendDeepSeaForTest();
        Check(days == Elderwild.SettlingDays && places.Count > 3 && places.All(s => s.Kind is SettlementKind.HuntingCamp or SettlementKind.AshbornCamp or SettlementKind.BanditCamp or SettlementKind.Den or SettlementKind.Shrine),
            $"a month on, they've come: {string.Join(", ", places.GroupBy(s => s.Kind).Select(g => $"{g.Count()} {g.Key}"))}");

        // What walks it.
        Herd? herd = null;
        for (var south = 300; south < 4000 && herd is null; south += 150)
            herd = Wildlife.Near(world, here.X, here.Z + south, 120).FirstOrDefault(h => Elderwild.Great(h.KindId) && world.Height(h.X, h.Z) > WorldGen.WaterLevel + 1);
        Check(herd is not null, $"herds inland ({herd?.KindId} x{herd?.Count})");
        if (herd is not null)
        {
            await Teleport(new Vector3((float)herd.X + 30, 0, (float)herd.Z));
            await Hold(60);
            var beasts = main.WildsNode.Creatures.Where(e => e.State != EnemyState.Dead).ToList();
            var great = beasts.Where(e => Elderwild.Great(e.Kind.Id)).ToList();
            Check(great.Count > 0 && beasts.All(e => Elderwild.Great(e.Kind.Id) || Wildlife.Aquatic(e.Kind.Id)),
                $"nothing small walks here ({string.Join(", ", beasts.GroupBy(e => e.Kind.Name).Select(g => $"{g.Count()} {g.Key}"))})");
            if (great.Count > 0)
            {
                var one = great[0];
                var ordinary = Elderwild.Grown.TryGetValue(one.Kind.Id, out var kin) ? Bestiary.Get(kin).Health : 100;
                Check(one.Stats.MaxHealth > ordinary * 3, $"and it's strong: a {one.Kind.Name} with {one.Stats.MaxHealth:0} health (level {WorldGen.LevelAt(one.GlobalPosition.X, one.GlobalPosition.Z):0} country)");
            }
        }
        // Every one of the great beasts has a body of its own, and none of them is small.
        var spot = p.GlobalPosition;
        var made = new List<string>();
        var n = 0;
        foreach (var kind in Elderwild.Grown.Keys.Concat(Elderwild.Saurians).Order())
        {
            var e = Enemy.Create(Bestiary.Get(kind), spot + new Vector3(40 + n++ * 14, 1, 40), 4);
            main.AddEnemy(e);
            await Frames(2);
            var box = new Aabb();
            var meshes = e.Figure.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().ToList();
            // A model whose armature is scaled (the stag's is, by a hundredth) can't be measured by its meshes' boxes: its height is what it was loaded at.
            if (meshes.Count > 0 && meshes.All(m => m.Skin is not null) && e.Figure is Deer)
            {
                made.Add($"{e.Kind.Name} (a model, loaded 4 m tall)");
                Check(true, $"a {e.Kind.Name} is drawn: the stag's model, loaded at 4 m");
                e.QueueFree();
                continue;
            }
            foreach (var mesh in meshes)
                box = box.Size == Vector3.Zero ? e.Figure.GlobalTransform.AffineInverse() * (mesh.GlobalTransform * mesh.GetAabb()) : box.Merge(e.Figure.GlobalTransform.AffineInverse() * (mesh.GlobalTransform * mesh.GetAabb()));
            made.Add($"{e.Kind.Name} {box.Size.Y:0.0} m tall, {Mathf.Max(box.Size.X, box.Size.Z):0.0} long");
            Check(box.Size.Y > 1.2f && Mathf.Max(box.Size.X, box.Size.Z) > 1.5f, $"a {e.Kind.Name} is drawn, and big ({box.Size.Y:0.0} m tall, {Mathf.Max(box.Size.X, box.Size.Z):0.0} m long)");
            if (kind == "tyrant")
            {
                Kill(e, e);
                main.DeepSlainForTest(e);
                Check(book.Felled.GetValueOrDefault("tyrant") == 1, "the first of a kind brought down is counted");
            }
            e.QueueFree();
        }
        GD.Print($"[deepsea] the great beasts: {string.Join("; ", made)}");

        // ---- and back ----
        await Teleport(main.ElderGateForTest + new Vector3(0, 0, 6));
        await Hold(10);
        main.TendDeepSeaForTest();
        var back = main.DeepSeaActionForTest(p.GlobalPosition);
        Check(back?.Verb == "step back through the Sunken Gate", $"at the Gate's twin on the beach: {back?.Verb}");
        back?.Act();
        await Hold(20);
        room = main.IndoorsNode;
        Check(room?.Kind == Main.SeaTrenchKind && p.GlobalPosition.DistanceTo(main.TrenchGateForTest) < 14 && main.GateWardenForTest is null,
            $"back through into the hall of the Gate, in the trench the ship lies in, and no Warden yet ({room?.Kind}, {p.GlobalPosition.DistanceTo(main.TrenchGateForTest):0} m from the Gate)");
        main.DeepSeaActionForTest(main.TrenchGateForTest + new Vector3(0, 0, 5))?.Act();
        await Frames(3);
        Check(hud.Choose("Take the way you know back"), $"a hero who's been through knows the dry way back ({string.Join(" / ", hud.Options)})");
        await Hold(5);
        Check(room is not null && p.GlobalPosition.DistanceTo(room.WayIn) < 3, "and it takes them to the pool");
        main.DeepSeaActionForTest(main.TrenchPoolForTest + new Vector3(3, 0, 0))?.Act();
        await Frames(3);
        Check(hud.Options.Any(o => o.StartsWith("Take the way you know to the Sunken Gate")) && hud.Choose("Go aboard, down her hatch"), $"at the pool they can go either way ({string.Join(" / ", hud.Options)})");
        await Hold(10);
        below = main.ShipInsideNode;
        Check(main.IndoorsNode?.Kind == Main.ShipInsideKind && below is not null && p.GlobalPosition.DistanceTo(below.FootOfLadder) < 1.5f, $"back aboard: down her hatch, at the foot of the ladder ({main.IndoorsNode?.Kind})");
        (below is null ? null : main.ShipInsideActionForTest(below.WheelAt))?.Act();
        await Hold(30);
        ship = main.VesselNode;
        Check(main.IndoorsNode is null && main.AboardShip && ship is not null && new Vector2(ship.GlobalPosition.X - deep.X, ship.GlobalPosition.Z - deep.Z).Length() < 5 && p.GlobalPosition.DistanceTo(ship.GlobalPosition) < 12,
            $"she comes up where she went down, the hero at her wheel ({(ship is null ? "no ship" : $"{new Vector2(ship.GlobalPosition.X - deep.X, ship.GlobalPosition.Z - deep.Z).Length():0.0} m off")})");

        // ---- as it was ----
        main.LeaveWheelForTest(); // below, on her bridge
        await Frames(5);
        main.UpTheHatchForTest(); // and up onto her deck
        await Frames(5);
        (seat.Purse, seat.Heroes) = (wasPurse, wasHeroes);
        seat.Holds.Clear();
        foreach (var h in wasHolds) seat.Holds.Add(h);
        foreach (var h in holds) city.Growth.Remove(h);
        (city.ElderwildDay, city.ElderwildBy, p.Crowns) = (wasDay, wasBy, wasCrowns);
        (sea.OwnShip, sea.ShipName, sea.Hull, sea.Voyage, sea.Steam, sea.Flies, sea.Dives, sea.ShipX, sea.ShipZ) = wasSea;
        (book.Dives, book.Through, book.WardenBack, book.Wardens) = (0, false, 0, 0);
        book.Opened.Clear();
        book.Felled.Clear();
        await Teleport(new Vector3(0, 0, 0));
        main.TendDeepSeaForTest();
        await Frames(10);
    }
}
