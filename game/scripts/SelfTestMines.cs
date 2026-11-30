using Godot;
using Tristinwold.World;

namespace Tristinwold.Game;

public partial class SelfTest
{
    /// <summary>
    /// The mines' new look: Greyhollow's old face is a gallery you can walk down, with a heavy door at its end that's
    /// barred till Dagna's work is done and then opens with E onto the drift down to the deep; and the mines are lit by
    /// lanterns hung from their roofs, not torches on their walls.
    /// </summary>
    async Task MinesTest()
    {
        var p = main.PlayerNode;
        var book = main.MineLog;
        var was = book.Stage;
        var hall = Greyhollow.Room("old_face");
        var (fx, fz, _) = Greyhollow.Face;
        var space = main.GetWorld3D().DirectSpaceState;

        // Down Greyhollow, newly taken on by Dagna.
        book.Stage = MineStage.Hired;
        await Teleport(Main.MineDoor + new Vector3(0, 0, 2.5f));
        main.EnterMineForTest();
        await Until(() => main.InMine, 5);
        Check(main.CaveNode is not null, "down the Greyhollow mine");
        var cave = main.CaveNode!;
        await Frames(20);
        foreach (var e in cave.Dens.Where(IsInstanceValid)) e.QueueFree(); // the rats aren't being tested: nothing wanders into the way
        await Frames(2);

        // The gallery, walked: from the Silver Cut's end of it all the way up to the door, nothing in the way (on the
        // left of the rails: the tub's on them).
        await Teleport(Cave.At(hall.X - 1.1, hall.Z + hall.Length / 2 - 0.8));
        Check(City.AreaAt(p.GlobalPosition) == "The Old Face", $"the old face is a gallery to walk into ({City.AreaAt(p.GlobalPosition)})");
        var floor = Cave.At(hall.X, hall.Z).Y;
        Check(Mathf.Abs(p.GlobalPosition.Y - floor) < 0.6f, $"and its floor holds you ({p.GlobalPosition.Y - floor:0.00} m off it)");
        var start = p.GlobalTransform with { Origin = p.GlobalPosition with { Y = floor + 0.2f } };
        var run = (float)(hall.Z + hall.Length / 2 - 0.8 - (fz + 1.2));
        var hit = new KinematicCollision3D();
        var blocked = p.TestMove(start, Vector3.Forward * run, hit, maxCollisions: 4);
        Check(!blocked, $"down the gallery's length, {run:0} m, nothing stops you ({(blocked ? (hit.GetCollider() as Node)?.Name : "clear")} at {(blocked ? hit.GetPosition().Z - Cave.Stage.Z : 0):0.0})");
        var lanterns = Hanging(cave);
        Check(lanterns.Count(l => Mathf.Abs(l.GlobalPosition.X - (float)hall.X - Cave.Stage.X) < 1 && Greyhollow.RoomAt(l.GlobalPosition.X - Cave.Stage.X, l.GlobalPosition.Z - Cave.Stage.Z)?.Id == "old_face") >= 2,
            "lanterns hang down the middle of it");

        // The door at its end: shut, barred, and nobody getting by it.
        await Teleport(Cave.FaceAt + new Vector3(0, 0, 1.6f));
        Check(cave.WallStands && !cave.DoorOpen && cave.Door is not null, "at the end of the gallery, a heavy door in a stone frame, barred");
        start = p.GlobalTransform with { Origin = p.GlobalPosition + Vector3.Up * 0.2f };
        blocked = p.TestMove(start, Vector3.Forward * 4, hit, maxCollisions: 4);
        Check(blocked && hit.GetCollider() == cave.Door, $"it stops you dead ({(hit.GetCollider() as Node)?.Name ?? "nothing"})");
        var act = main.NearestForTest();
        Check(act?.Verb == "try the old door", $"E at it: {act?.Verb ?? "nothing"}");
        act?.Act();
        Check(main.HudNode.Heard("Barred on this side") && cave.WallStands, "it's barred, and that's Dagna's to say");
        book.Stage = MineStage.AtTheFace;
        Check(main.NearestForTest()?.Verb == "break through the old face", $"once Dagna sends you, E breaks it in ({main.NearestForTest()?.Verb})");

        // Once the deep's been held: just a door, opened with E, and down through it.
        book.Stage = MineStage.Held;
        await main.LeaveMineForTest();
        await Frames(5);
        await Teleport(Main.MineDoor + new Vector3(0, 0, 2.5f));
        main.EnterMineForTest();
        await Until(() => main.InMine, 5);
        cave = main.CaveNode!;
        await Frames(20);
        foreach (var e in cave.Dens.Where(IsInstanceValid)) e.QueueFree(); // and the dead of the deep keep to themselves
        await Frames(2);
        await Teleport(Cave.FaceAt + new Vector3(0, 0, 1.6f));
        Check(!cave.WallStands && !cave.DoorOpen, "with the deep held, the bars are gone and the door's shut");
        act = main.NearestForTest();
        Check(act?.Verb == "open the old door, down to the deep", $"E at it: {act?.Verb ?? "nothing"}");
        act?.Act();
        await Until(() => cave.Door!.Rotation.Y > 1.5f, 3);
        Check(cave.DoorOpen && cave.Door!.Rotation.Y > 1.5f, $"and it swings open, away into the drift ({Mathf.RadToDeg(cave.Door!.Rotation.Y):0}°)");
        await Frames(5);
        start = p.GlobalTransform with { Origin = Cave.FaceAt + new Vector3(0, 0.2f, 1.6f) };
        var through = (float)Greyhollow.FaceThick + 3.6f;
        blocked = p.TestMove(start, Vector3.Forward * through, hit, maxCollisions: 4);
        Check(!blocked, $"through the doorway, nothing stops you ({(blocked ? (hit.GetCollider() as Node)?.Name : "clear")})");
        await Teleport(Cave.At(fx, fz - Greyhollow.FaceThick - 5));
        Check(p.GlobalPosition.Y < floor - 1 && City.AreaAt(p.GlobalPosition) is "The Old Face" or "The Breach",
            $"and the drift beyond goes down: {floor - p.GlobalPosition.Y:0.0} m below the gallery, towards the Breach");
        await Teleport(Cave.FaceAt + new Vector3(0, 0, 1.6f));
        Check(main.NearestForTest()?.Verb == "shut the old door", "E again shuts it");
        await Teleport(Cave.DeepDoorAt + new Vector3(0, 0, 1.8f));
        Check(main.NearestForTest()?.Verb == "open the dwarf door down to the Deep Trenches", $"and at the very bottom of the deep, the dwarves' door goes on down ({main.NearestForTest()?.Verb})");

        // Greyhollow's lights: every one a lantern under the roof.
        lanterns = Hanging(cave);
        Check(lanterns.Count >= Greyhollow.Rooms.Count * 2 && NoTorches(cave), $"Greyhollow is lit by {lanterns.Count} hanging lanterns, and no torches");
        var (lit, under) = (lanterns.Count(l => l.GetNodeOrNull<OmniLight3D>("Light") is not null), new List<string>());
        foreach (var l in lanterns)
        {
            var glass = Lantern.GlassOf(l);
            var ray = PhysicsRayQueryParameters3D.Create(glass, glass + Vector3.Up * 6);
            ray.Exclude = [p.GetRid()];
            var up = space.IntersectRay(ray);
            var roofGap = up.Count == 0 ? 99 : up["position"].AsVector3().Y - glass.Y;
            var low = glass.Y - City.FloorAt(glass);
            if (roofGap > 3.3f || low < 2.2f) under.Add($"{l.GlobalPosition - Cave.Stage:0} ({roofGap:0.0} m under the roof, {low:0.0} m up)");
        }
        Check(under.Count == 0, $"each hung from the roof, over your head ({string.Join("; ", under.Take(4))})");
        Check(lit >= Greyhollow.Rooms.Count, $"{lit} of them lit");
        await main.LeaveMineForTest();
        await Frames(10);
        book.Stage = was;

        // A country mine: lanterns from its low roof, no torches.
        var mine = main.World.SettlementsNear(0, 0, 6000).First(s => s.Kind == SettlementKind.Mine);
        main.Shafts[777003] = mine;
        main.GoInsideForTest("mineshaft", 777003, p.GlobalPosition);
        await Frames(40);
        var room = main.IndoorsNode!;
        lanterns = Hanging(room);
        Check(lanterns.Count >= 4 && NoTorches(room), $"{mine.Name} is lit by {lanterns.Count} hanging lanterns, and no torches");
        under.Clear();
        foreach (var l in lanterns)
        {
            var glass = Lantern.GlassOf(l);
            var ray = PhysicsRayQueryParameters3D.Create(glass, glass + Vector3.Up * 6);
            ray.Exclude = [p.GetRid()];
            var up = space.IntersectRay(ray);
            var roofAt = up.Count == 0 ? float.NaN : up["position"].AsVector3().Y;
            var low = glass.Y - Indoors.StageAt.Y;
            if (float.IsNaN(roofAt) || Mathf.Abs(roofAt - l.GlobalPosition.Y) > 0.3f || roofAt - glass.Y > 2.7f || low < 2.2f)
                under.Add($"{l.GlobalPosition - Indoors.StageAt:0.0}: roof {roofAt - Indoors.StageAt.Y:0.0}, glass {low:0.0}");
        }
        Check(under.Count == 0, $"each hung on its chain from the roof, over your head ({string.Join("; ", under.Take(4))})");
        Check(lanterns.Count(l => l.GetNodeOrNull<OmniLight3D>("Light") is not null) >= 2 && lanterns.All(l => l.GetNodeOrNull("Chain") is not null),
            "on chains, with lights in some of them");
        main.GoOutsideForTest();
        await Frames(20);
    }

    /// <summary>The lanterns hung in a place.</summary>
    List<Node3D> Hanging(Node place) =>
        GetTree().GetNodesInGroup(Lantern.Group).OfType<Node3D>().Where(n => IsInstanceValid(n) && n.IsInsideTree() && place.IsAncestorOf(n)).ToList();

    /// <summary>Nothing in a place is a torch.</summary>
    static bool NoTorches(Node place) =>
        !place.FindChildren("*", "Node3D", true, false).Any(n => n.HasMeta("prop") && n.GetMeta("prop").AsString().Contains("torch"));
}
