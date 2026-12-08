using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Below decks in a sailing ship (--belowdecks-only). Every ship of the hero's has a hatch amidships. Down a sloop's
/// there's one long hall with her hands' beds in it, and the captain's quarters across its end. A pinnace is a longer
/// hall, more beds, and two rooms more; a galleon longer again, and two more again. Her wheel stays on her
/// quarterdeck: there's none down here. The ladder goes back up to her deck, and she's where she was left.
/// </summary>
public partial class SelfTest
{
    async Task BelowDecksTest()
    {
        var (p, sea) = (main.PlayerNode, main.Sea);
        await Frames(10);
        foreach (var c in p.Companions().ToList()) c.QueueFree();
        var lengths = new List<float>();
        foreach (var (size, called, rooms, beds) in new[] { (ShipSize.Small, "sloop", 1, 4), (ShipSize.Medium, "pinnace", 3, 8), (ShipSize.Large, "galleon", 5, 16) })
        {
            (sea.OwnShip, sea.ShipName, sea.Size, sea.Hull, sea.Voyage, sea.Steam, sea.Flies, sea.Dives, sea.Voids) = (true, "the Wren", size, 100, null, false, false, false, false);
            (sea.ShipX, sea.ShipZ) = (Main.ShipBerth.X, Main.ShipBerth.Z);
            await Teleport(new Vector3(138, 0, 0));
            await Frames(10);
            main.GoAboardForTest();
            await Frames(6);
            var ship = main.VesselNode;
            Check(ship is { Closed: false, Masted: true } && !main.AboardShip, $"a {called}: aboard her, a sailing ship with her mast and her wheel on deck");
            if (ship is null) return;
            var lay = ship.GlobalPosition;
            Check(main.VesselVerbForTest == "step ashore", $"on her deck, E is the way ashore ({main.VesselVerbForTest})");
            p.GlobalPosition = ship.BesideWheel;
            await Frames(4);
            Check(main.VesselVerbForTest == "take the wheel", $"by her wheel, E takes it ({main.VesselVerbForTest})");
            p.GlobalPosition = ship.HatchAt;
            await Frames(4);
            Check(main.VesselVerbForTest?.StartsWith("go below") == true, $"at the hatch amidships, E goes below ({main.VesselVerbForTest})");
            main.GoBelowForTest();
            await Frames(10);
            var inside = main.ShipInsideNode;
            Check(inside is { Timber: true, HasWheel: false, HasCabin: true } && main.BelowDecks && main.IndoorsNode is { Kind: Main.ShipInsideKind },
                "down the hatch: timber below decks, a room of her own, and no wheel down here");
            if (inside is null) return;
            Check(inside.Berths == beds && beds == SeaBook.HandsFor(size), $"her hands' beds are in the hall: {inside.Berths}, one for each of the {SeaBook.HandsFor(size)} a {called} sails with");
            Check(inside.RoomCount == rooms && inside.Rooms.Count(r => r.Name == "Captain's quarters") == 1 && inside.RoomCount - 1 == Main.SideRooms(size),
                $"the captain's quarters, and {Main.SideRooms(size)} more rooms off the hall ({string.Join(", ", inside.Rooms.Select(r => r.Name))})");
            Check(main.ShipInsideActionForTest(inside.WheelAt) is null && main.ShipInsideActionForTest(inside.CabinAt) is null, "nothing down here drives her: her wheel's up on the quarterdeck");
            var tallest = 1.8f * (float)Races.All.Max(r => r.Size) * Avatar.Heights.Max(h => h.Scale) / 0.74f;
            Check(ShipInside.DoorHigh > tallest + 0.1f, $"her doorways are high enough for the tallest hero there is ({ShipInside.DoorHigh:0.00} m; a tall half-giant stands {tallest:0.00})");
            Check(inside.Posts.Count > 0 && inside.Doors.All(d => inside.Posts.All(post => Mathf.Abs(post.X - d.X) > 0.5f || Mathf.Abs(post.Z - d.Z) > ShipInside.DoorWide / 2)),
                $"none of her hall's {inside.Posts.Count} frame posts stands in a doorway");
            lengths.Add(inside.Length);
            Check(inside.Holds(p.GlobalPosition) && p.GlobalPosition.DistanceTo(inside.FootOfLadder) < 1.5f, "the hero's at the foot of the ladder");
            await Frames(20);
            Check(Mathf.Abs(p.GlobalPosition.Y - inside.FootOfLadder.Y) < 0.7f, $"standing on her deck planks down here ({p.GlobalPosition.Y - inside.FootOfLadder.Y:0.0} m off them)");
            // Up the hall and in at the captain's door, on foot.
            p.GlobalPosition = inside.CabinDoor + new Vector3(0, 0, 2.2f);
            p.Rotation = Vector3.Zero;
            await Frames(5);
            Input.ActionPress("move_forward");
            await Frames(80);
            Input.ActionRelease("move_forward");
            Check(p.GlobalPosition.Z < inside.CabinDoor.Z - 0.8f && inside.Holds(p.GlobalPosition), $"walked up the hall and in at the captain's door ({inside.CabinDoor.Z - p.GlobalPosition.Z:0.0} m past it)");
            if (inside.Doors.Count > 1)
            {
                var door = inside.Doors[0];
                p.GlobalPosition = door with { X = inside.FootOfLadder.X };
                p.Rotation = Vector3.Zero;
                await Frames(5);
                Input.ActionPress(door.X < inside.FootOfLadder.X ? "move_left" : "move_right");
                await Frames(90);
                Input.ActionRelease("move_left");
                Input.ActionRelease("move_right");
                Check(Mathf.Abs(p.GlobalPosition.X - inside.FootOfLadder.X) > inside.HallWidth / 2 + 1 && inside.Holds(p.GlobalPosition),
                    $"and through a doorway off the hall into the {inside.Rooms[0].Name.ToLowerInvariant()} ({Mathf.Abs(p.GlobalPosition.X - inside.FootOfLadder.X):0.0} m off the hall's middle)");
            }
            var up = main.ShipInsideActionForTest(inside.LadderAt);
            Check(up?.Verb == "climb up through the hatch", $"the ladder goes back up ({up?.Verb})");
            up?.Act();
            await Frames(10);
            var back = main.VesselNode;
            Check(main.IndoorsNode is null && main.ShipInsideNode is null && back is { Masted: true } && back.OnDeck(p.GlobalPosition) && !main.AboardShip
                && new Vector2(back.GlobalPosition.X - lay.X, back.GlobalPosition.Z - lay.Z).Length() < 2, "up on her deck again, and she's where she was left");
            main.LeaveVesselForTest();
            await Frames(6);
        }
        Check(lengths.Count == 3 && lengths[0] < lengths[1] - 4 && lengths[1] < lengths[2] - 4, $"every size up is a longer ship below ({string.Join(", ", lengths.Select(l => $"{l:0} m"))})");
        // A hull shut for the dark keeps her own inside: the bridge, and her wheel on it.
        sea.Voids = true;
        await Teleport(new Vector3(138, 0, 0));
        await Frames(10);
        main.GoAboardForTest();
        await Frames(10);
        main.GoBelowForTest();
        await Frames(10);
        Check(main.ShipInsideNode is { Timber: false, HasWheel: true, RoomCount: 4 }, "a ship sealed for the dark still has her bridge and her four rooms below, not a sailing ship's");
        main.UpTheHatchForTest();
        await Frames(6);
        sea.Voids = false;
    }
}
