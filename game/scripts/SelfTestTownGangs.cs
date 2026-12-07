using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

public partial class SelfTest
{
    /// <summary>
    /// A gang of its own in every place with a stone wall (--towngangs-only): a walled town out in the world has a gang
    /// hall with a couple of the gang at its door, a trap door in its floor, cellars of several rooms under it and a
    /// leader at the far end; and so has a colony once its wall is up, and not before.
    /// </summary>
    async Task TownGangsTest()
    {
        var (p, w, city) = (main.PlayerNode, main.World, main.Economy);
        await Frames(10);
        foreach (var c in p.Companions().ToList()) c.QueueFree();
        async Task<bool> Down(Gang gang, bool? leader)
        {
            p.Stats.Heal(1e9);
            main.GangLeaderForced = leader;
            var way = main.GangBaseActionForTest(Main.TrapDoorAt + new Vector3(0.4f, 0.4f, 0.3f));
            way?.Act();
            await Frames(10);
            return way is not null && main.IndoorsNode is { Kind: Main.GangCellarKind } && main.CellarGang == gang;
        }
        async Task Up()
        {
            p.Stats.Heal(1e9);
            main.GangBaseActionForTest(main.IndoorsNode!.WayOut + new Vector3(0, 0.3f, -0.5f))?.Act();
            await Frames(8);
        }

        var walled = w.AuthoredCities.Where(s => s.Kind is SettlementKind.City or SettlementKind.Town && s.Id is not ("city:tristinwold" or "city:hollowheart")).Take(2).ToList();
        Check(walled.Count > 0, $"walled towns to look at ({string.Join(", ", walled.Select(s => s.Name))})");
        Check(walled.Select(s => Gangs.ForTown(s.Id).Id).Distinct().Count() == walled.Count && walled.All(s => Gangs.Find(Gangs.ForTown(s.Id).Id) == Gangs.ForTown(s.Id) && Gangs.OfATown(Gangs.ForTown(s.Id))),
            "each has a gang of its own, found again by its id");
        foreach (var s in walled)
        {
            var gang = Gangs.ForTown(s.Id);
            var middle = new Vector3((float)s.X, 0, (float)s.Z);
            await Teleport(middle with { Y = City.FloorAt(middle) + 1 });
            await Frames(30);
            if (!main.GangHallsForTest.TryGetValue(s.Id, out var hall)) { Check(false, $"{s.Name} has a gang hall"); continue; }
            var off = new Vector2(hall.At.X - middle.X, hall.At.Z - middle.Z).Length();
            Check(off < s.Radius + 20, $"{s.Name}: {gang.House} stands {(off < s.Radius ? "inside the wall" : "hard by the wall")} ({off:0} m from the middle, the wall at {s.Radius:0})");
            var crew = GetTree().GetNodesInGroup("enemies").OfType<Enemy>().Where(e => e.Faction == gang.Id && e.State != EnemyState.Dead).ToList();
            Check(crew.Count == 2 && crew.All(e => e.Stats.Name == gang.Member && e.GlobalPosition.DistanceTo(hall.At with { Y = e.GlobalPosition.Y }) < 20),
                $"a couple of {gang.Name} stand about its door ({crew.Count})");
            foreach (var e in crew) e.QueueFree(); // (out of the way of what follows)
            var step = Buildings.DoorsWithin(hall.At with { Y = City.FloorAt(hall.At) }, 26).OrderBy(d => d.DistanceTo(hall.At)).FirstOrDefault();
            var door = Buildings.DoorNear(step);
            Check(door is { Kind: "longhall" } && door.Value.Seed == hall.Seed, $"it's a long hall with a door on the street ({door?.Kind ?? "no door"})");
            if (door is not { } d) continue;
            main.GoInsideForTest(d.Kind, d.Seed, d.Step);
            await Frames(8);
            Check(main.IndoorsNode is { Kind: "longhall", TrapDoorIn: not null } && main.HallGangForTest == gang, $"inside {gang.House}: a trap door in the floor");
            Check(await Down(gang, true), "down the ladder into its cellars");
            var room = main.IndoorsNode;
            if (room?.Maze is not null)
            {
                var foes = main.CellarFoesForTest.ToList();
                Check(room.SideRooms.Count == 4 && room.Maze.Rooms.Count == 6, $"cellars of several rooms: {room.Maze.Rooms.Count} ({string.Join(", ", room.Maze.Rooms.Select(r => r.Id))})");
                Check(foes.Count(e => !e.Named) is >= 10 and <= 14 && foes.Where(e => !e.Named).All(e => e.Stats.Name == gang.Member && e.Faction == gang.Id),
                    $"more of {gang.Name} down there ({foes.Count(e => !e.Named)})");
                Check(main.GangLeaderForTest is { Named: true } boss && boss.Stats.Name.Contains(gang.Leader) && boss.Stats.MaxHealth > foes.Where(e => !e.Named).Max(e => e.Stats.MaxHealth) * 5,
                    $"and {gang.Leader} at the far end, far harder than the rest ({main.GangLeaderForTest?.Stats.MaxHealth:0} health)");
                Check(room.HoardAt is not null, "with a strongbox by the leader's table");
            }
            await Up();
            Check(await Down(gang, false) && main.GangLeaderForTest is null, "on a day the leader's out, only the crew");
            await Up();
            main.GoOutsideForTest();
            await Frames(8);
            main.Pursuits.Counters.Remove(Gangs.LeaderBeatenKey(gang.Id));
        }

        // A colony: no gang till its wall is up; then a hall of the gang's own, and its barracks still only a barracks.
        Vector3? open = null;
        for (var x = 5400; x >= -5400 && open is null; x -= 600)
            for (var z = 5400; z >= -5400 && open is null; z -= 600)
                if (main.NoRoomForColonyForTest(new Vector3(x, 0, z)) is null) open = new Vector3(x, 0, z);
        if (open is not { } site) { Check(false, "open country for a colony"); return; }
        p.StandUp(site);
        await Teleport(site);
        await Frames(20);
        while (p.Hero.Level < 9) main.GainXp(Hero.XpToNext(p.Hero.Level));
        p.Crowns += 5000;
        main.FoundColonyForTest();
        var colony = city.HallOf(p.Company, HallKind.Colony);
        if (colony is null) { Check(false, "a colony to wall"); return; }
        colony.Members = 6;
        city.Growth[colony.Town] = Settling.Barracks;
        main.RedrawHallsForTest();
        await Frames(10);
        Check(!main.GangHallsForTest.ContainsKey(colony.Town), "a colony with no wall yet has no gang");
        city.Growth[colony.Town] = Settling.Walls;
        main.RedrawHallsForTest();
        await Frames(10);
        var own = Gangs.ForTown(colony.Town);
        if (!main.GangHallsForTest.TryGetValue(colony.Town, out var theirs)) { Check(false, "a walled colony has a gang hall"); return; }
        Check(true, $"its wall up, {colony.Name} has {own.Name}, and {own.House}");
        var heart = new Vector3((float)colony.X, 0, (float)colony.Z);
        // Each long hall's own door, looked for from the hall itself: the yard is on a hillside, and a door isn't on a level with its heart.
        var doors = GetTree().GetNodesInGroup(Buildings.Group).OfType<Node3D>().Where(b => Flat(b.GlobalPosition, heart) < 100)
            .SelectMany(b => Buildings.DoorsWithin(b.GlobalPosition, 22).OrderBy(at => at.DistanceTo(b.GlobalPosition)).Take(1))
            .Distinct().Select(at => (At: at, Door: Buildings.DoorNear(at))).Where(x => x.Door is { Kind: "longhall" }).ToList();
        var gangDoor = doors.Where(x => x.Door!.Value.Seed == theirs.Seed).OrderBy(x => x.At.DistanceTo(theirs.At)).FirstOrDefault();
        var barracks = doors.Where(x => x.Door!.Value.Seed != theirs.Seed).OrderBy(x => x.At.DistanceTo(theirs.At)).FirstOrDefault();
        Check(gangDoor.Door is not null && barracks.Door is not null, $"two long halls in the yard: the barracks and the gang's ({doors.Count})");
        if (barracks.Door is { } plain)
        {
            main.GoInsideForTest(plain.Kind, plain.Seed, plain.Step);
            await Frames(8);
            Check(main.IndoorsNode is { Kind: "longhall", TrapDoorIn: null } && main.HallGangForTest is null, "the colony's own barracks has no trap door");
            main.GoOutsideForTest();
            await Frames(6);
        }
        if (gangDoor.Door is { } g)
        {
            main.GoInsideForTest(g.Kind, g.Seed, g.Step);
            await Frames(8);
            Check(main.IndoorsNode is { Kind: "longhall", TrapDoorIn: not null } && main.HallGangForTest == own, "the gang's hall has one");
            Check(await Down(own, true) && main.CellarFoesForTest.Count >= 10 && main.GangLeaderForTest is not null, $"and under it, cellars full of {own.Name}, {own.Leader} among them ({main.CellarFoesForTest.Count})");
            await Up();
            main.GoOutsideForTest();
            await Frames(6);
        }
        Check(!GetTree().GetNodesInGroup("enemies").OfType<Enemy>().Any(e => e.Faction == own.Id && e.State != EnemyState.Dead), "none of them stand about the colony's yard: they keep below");
        main.GangLeaderForced = null;
    }
}
