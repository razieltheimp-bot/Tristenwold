using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The gangs' bases (--gangbase-only). Each gang's house is a long hall with a trap door in its floor; down it are
/// cellars of several rooms with more of the gang in each. The one who leads the gang is at the far end one day in
/// four, and is far harder than the rest. Beaten, the leader lies low; the crew cut down are back the next day; the
/// ladder goes back up to the long hall, and the long hall's door to the street it was entered from.
/// </summary>
public partial class SelfTest
{
    async Task GangBaseTest()
    {
        var p = main.PlayerNode;
        var city = main.Economy;
        var marks = main.Pursuits.Counters;
        await Frames(10);
        foreach (var c in p.Companions().ToList()) c.QueueFree();
        bool Within(Vector3 at, Vector3 middle, Vector2 size) => Math.Abs(at.X - middle.X) <= size.X / 2 + 0.3f && Math.Abs(at.Z - middle.Z) <= size.Y / 2 + 0.3f;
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

        var share = Enumerable.Range(1, 400).Count(d => Gangs.LeaderIn(Gangs.Ravenscrew.Id, d)) / 400.0;
        Check(share is > 0.18 and < 0.32, $"a gang's leader is in about one day in four ({share:P0} of 400 days)");

        // A long hall that's nobody's base has a floor and nothing under it.
        main.GoInsideForTest("longhall", 5, new Vector3(600, 0, 600));
        await Frames(6);
        Check(main.IndoorsNode is { Kind: "longhall", TrapDoorIn: null } && main.HallGangForTest is null && main.GangBaseActionForTest(Main.TrapDoorAt) is null,
            "an ordinary long hall has no trap door in its floor");
        main.GoOutsideForTest();
        await Frames(6);

        foreach (var gang in Gangs.All)
        {
            var house = City.GangPlaces[gang.Id].House;
            await Teleport(house + new Vector3(-house.X, 0, -house.Z).Normalized() * 12);
            var step = Buildings.DoorsWithin(house with { Y = City.FloorAt(house) }, 26).OrderBy(d => d.DistanceTo(house)).FirstOrDefault();
            var door = Buildings.DoorNear(step);
            Check(door is { Kind: "longhall" }, $"{gang.House} is a long hall with a door on the street ({door?.Kind ?? "no door"}, {step.DistanceTo(house):0} m from its middle)");
            if (door is not { } d) continue;
            main.GoInsideForTest(d.Kind, d.Seed, d.Step);
            await Frames(8);
            var hall = main.IndoorsNode;
            Check(hall is { Kind: "longhall", TrapDoorIn: not null } && main.HallGangForTest == gang, $"inside {gang.House}: a trap door in the floor");
            Check(main.GangBaseActionForTest(Main.TrapDoorAt + new Vector3(0.4f, 0.4f, 0.3f))?.Verb == "climb down through the trap door"
                && main.GangBaseActionForTest(Indoors.StageAt + new Vector3(-3, 0.4f, 4)) is null, "E at the trap door goes down, and nowhere else in the hall");

            // Down, on a day the leader's out.
            Check(await Down(gang, false), $"down the ladder into the cellars under {gang.House}");
            var room = main.IndoorsNode;
            if (room?.Maze is null) continue;
            var foes = main.CellarFoesForTest.ToList();
            Check(room.SideRooms.Count == 4 && room.Maze.Rooms.Count == 6, $"cellars of several rooms: {room.Maze.Rooms.Count} ({string.Join(", ", room.Maze.Rooms.Select(r => r.Id))})");
            Check(foes.Count is >= 10 and <= 14 && foes.All(e => e.Stats.Name == gang.Member && e.Faction == gang.Id && e.Kind.Id == gang.Kind && !e.Named),
                $"more of {gang.Name} down here: {foes.Count} of them, every one a {gang.Member}");
            Check(room.SideRooms.All(m => foes.Count(e => Within(e.GlobalPosition, room.RoomSpan(m).At, room.RoomSpan(m).Size)) is 2 or 3), "two or three in every side room");
            var (end, endSize) = room.RoomSpan(room.Maze.Rooms.First(r => r.Id == "boss"));
            Check(main.GangLeaderForTest is null && foes.Count(e => Within(e.GlobalPosition, end, endSize)) == 2 && room.HoardAt is { } hoard && Within(hoard, end, endSize),
                $"{gang.Leader} isn't in today: two of the gang keep the table and the strongbox at the far end");
            await Frames(20);
            Check(Mathf.Abs(p.GlobalPosition.Y - Indoors.StageAt.Y) < 0.9f && p.GlobalPosition.DistanceTo(room.WayIn) < 3, $"the hero stands at the foot of the ladder ({p.GlobalPosition.Y - Indoors.StageAt.Y:0.0} m over the floor)");
            var member = foes[0];
            Check(main.GangBaseActionForTest(room.WayOut + new Vector3(0, 0.3f, -0.5f))?.Verb == "climb back up into the long hall", "the ladder goes back up");
            await Up();
            Check(main.IndoorsNode is { Kind: "longhall", TrapDoorIn: not null } && main.HallGangForTest == gang && main.CellarFoesForTest.Count == 0 && main.CellarGang is null
                && p.GlobalPosition.DistanceTo(Main.TrapDoorAt) < 2.5f, "up in the long hall again, by the trap door, and those below put away");

            // Down again, on a day the leader's in.
            Check(await Down(gang, true), "down again, on a day the leader's in");
            room = main.IndoorsNode;
            if (room?.Maze is null || main.GangLeaderForTest is not { } boss) { Check(false, $"{gang.Leader} is at the far end"); continue; }
            (end, endSize) = room.RoomSpan(room.Maze.Rooms.First(r => r.Id == "boss"));
            var crew = main.CellarFoesForTest.Where(e => e != boss).ToList();
            var (bossBlow, crewBlow) = (boss.Stats.DamageMult * boss.Kind.Damage, crew[0].Stats.DamageMult * crew[0].Kind.Damage);
            Check(boss.Named && boss.Stats.Name == gang.Leader && Within(boss.GlobalPosition, end, endSize) && crew.Count == foes.Count,
                $"{gang.Leader} is at the far end, with the same {crew.Count} of the gang about the cellars");
            Check(boss.Stats.MaxHealth >= 6 * crew[0].Stats.MaxHealth && bossBlow >= 3 * crewBlow,
                $"and far harder than any of them: {boss.Stats.MaxHealth:0} health to their {crew[0].Stats.MaxHealth:0}, {bossBlow:0} a blow to their {crewBlow:0}");
            var level = p.Hero.Level;
            var over = Northwood.DangerFor(Math.Max(level + Gangs.LeaderLevelsOver, Gangs.LeaderLeastLevel));
            Check(Math.Abs(boss.Stats.MaxHealth - Gangs.LeaderHealth * Math.Pow(over, 0.8)) < 2, $"a Sin's health, at {Math.Max(level + Gangs.LeaderLevelsOver, Gangs.LeaderLeastLevel)} levels to the hero's {level}");
            p.GlobalPosition = room.HoardAt!.Value + new Vector3(0, 0.3f, 0.8f);
            await Frames(3);
            var shut = p.Crowns;
            var box = main.GangBaseActionForTest(p.GlobalPosition);
            box?.Act();
            Check(box?.Verb == "open the strongbox" && p.Crowns == shut, "the strongbox won't open with them standing over it");
            p.GlobalPosition = room.WayIn;
            p.Stats.Heal(1e9);
            foreach (var e in crew) e.TakeHit(1e9, DamageKind.Sun, AttackKind.Spell, false, p);
            await Frames(3);
            main.TendGangCellarForTest();
            Check(!marks.ContainsKey(Gangs.CellarClearedKey(gang.Id, city.Day)) && !main.GangLeaderLyingLow(gang), "the crew down and the leader standing: the cellars aren't won yet");
            level = p.Hero.Level;
            var before = p.Crowns;
            boss.TakeHit(1e9, DamageKind.Sun, AttackKind.Spell, false, p);
            await Frames(3);
            main.TendGangCellarForTest();
            // The purse is by the hero's level when it's handed over, and a blow that fells a leader may well have raised it; what was in their pockets comes too.
            var gained = p.Crowns - before;
            Check(gained >= Gangs.LeaderPurse(level) && gained <= Gangs.LeaderPurse(p.Hero.Level) + 400 && main.GangLeaderLyingLow(gang) && marks.ContainsKey(Gangs.CellarClearedKey(gang.Id, city.Day)),
                $"{gang.Leader} beaten: +{gained} crowns (their purse is {Gangs.LeaderPurse(level)} at level {level}, {Gangs.LeaderPurse(p.Hero.Level)} at {p.Hero.Level}), the cellars quiet ({marks.ContainsKey(Gangs.CellarClearedKey(gang.Id, city.Day))}), and the leader lying low ({main.GangLeaderLyingLow(gang)})");
            main.GangLeaderForced = null;
            Check(!main.GangLeaderIn(gang) && Enumerable.Range(0, Gangs.LeaderLiesLow).All(n => Gangs.LyingLow(marks[Gangs.LeaderBeatenKey(gang.Id)], city.Day + n))
                && !Gangs.LyingLow(marks[Gangs.LeaderBeatenKey(gang.Id)], city.Day + Gangs.LeaderLiesLow), $"lying low for {Gangs.LeaderLiesLow} days, whatever the day would have said, and no longer");
            p.GlobalPosition = room.HoardAt!.Value + new Vector3(0, 0.3f, 0.8f);
            await Frames(3);
            (level, before) = (p.Hero.Level, p.Crowns);
            main.GangBaseActionForTest(p.GlobalPosition)?.Act();
            Check(p.Crowns == before + Gangs.StrongboxCrowns(level) && main.GangBaseActionForTest(p.GlobalPosition) is null, $"now the strongbox opens: +{Gangs.StrongboxCrowns(level)} crowns, once");
            await Up();

            // The same day they're still down; the next, the crew are back.
            Check(await Down(gang, false) && main.CellarFoesForTest.Count == 0, "back down the same day: nobody. The cellars stay quiet till tomorrow");
            await Up();
            var today = city.Day;
            city.Day++;
            Check(await Down(gang, false) && main.CellarFoesForTest.Count is >= 10 and <= 14, $"the next day there are more of {gang.Name} down there again ({main.CellarFoesForTest.Count})");
            Check(!marks.Keys.Any(k => k.EndsWith($":{today}", StringComparison.Ordinal) && k.StartsWith("gang-c", StringComparison.Ordinal)), "and yesterday's marks are swept out of the save");
            await Up();
            main.GoOutsideForTest();
            await Frames(8);
            Check(main.IndoorsNode is null && p.GlobalPosition.DistanceTo(house with { Y = p.GlobalPosition.Y }) < 26, $"out at the long hall's door, on the street it was entered from ({p.GlobalPosition.DistanceTo(house with { Y = p.GlobalPosition.Y }):0} m from {gang.House})");
            marks.Remove(Gangs.LeaderBeatenKey(gang.Id));
        }

        // A gang driven out of the city leaves its cellars bare, leader and all.
        var gone = Gangs.DrownedHand;
        city.GangsOut.Add(gone.Id);
        var lodge = City.GangPlaces[gone.Id].House;
        await Teleport(lodge + new Vector3(-lodge.X, 0, -lodge.Z).Normalized() * 12);
        var way = Buildings.DoorsWithin(lodge with { Y = City.FloorAt(lodge) }, 26).OrderBy(d => d.DistanceTo(lodge)).FirstOrDefault();
        if (Buildings.DoorNear(way) is { } back)
        {
            main.GoInsideForTest(back.Kind, back.Seed, back.Step);
            await Frames(8);
            Check(await Down(gone, true) && main.CellarFoesForTest.Count == 0 && main.GangLeaderForTest is null
                && main.GangBaseActionForTest(main.IndoorsNode!.HoardAt!.Value + new Vector3(0, 0.3f, 0.8f)) is null, $"{gone.Name} driven out of the city: their cellars are bare");
            await Up();
            main.GoOutsideForTest();
            await Frames(6);
        }
        else Check(false, "the Watch's barracks still has its door");
        city.GangsOut.Remove(gone.Id);
        main.GangLeaderForced = null;
    }
}
