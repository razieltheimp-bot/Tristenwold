using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Every place has a map of its own (--areamaps-only). Inside Tristinwold's walls the map is the city's, with its three
/// rings and the places in it; the "This place" switch turns back to the world's map, which is called Tristinwold too.
/// Out past the walls there's no place map, only the world's. Down a dungeon the map is its tunnels, and it grows as
/// they're walked; asked for the world instead, the hero's marked at the door they came in by, not at the room high
/// over the land. A Hell has its own map, with the way up, the way down and its pools. (The dark between the worlds and
/// another world's ground are checked where a ship is out there: --void-only.)
/// </summary>
public partial class SelfTest
{
    async Task AreaMapsTest()
    {
        var (p, hud) = (main.PlayerNode, main.HudNode);
        await Frames(10);
        MapView.AreaWanted = true;
        p.GlobalPosition = City.PlayerStart with { Y = City.FloorAt(City.PlayerStart) + 0.6f };
        await Frames(5);
        var town = main.AreaChartForTest();
        Check(town is { Title: "Tristinwold, the city" } && town.Rings is { Count: 3 } && town.Dots!.Any(d => d.Name == "The Gallows Perch") && town.Dots!.Any(d => d.Name == "East gate"),
            $"inside the walls the map is the city's own: its three rings, its gates and the places in it ({town?.Title}; {town?.Dots?.Count} named)");
        Check(main.MapTitle() == "Tristinwold", "and the world's map is called Tristinwold, as its first city is");
        hud.SetAreaMap(false);
        Check(main.AreaChartForTest() is null, "the map's own switch turns back to the world");
        hud.SetAreaMap(true);
        var out_ = new Vector3(0, 0, City.OuterRadius + 260);
        p.GlobalPosition = out_ with { Y = City.FloorAt(out_) + 0.6f };
        await Frames(5);
        Check(main.AreaChartForTest() is null, "out past the walls there's only the world's map");

        // Down a dungeon: its own map, growing as it's walked.
        var door = p.GlobalPosition;
        main.GoInsideForTest("catacombs", 4242, door);
        await Frames(20);
        var room = main.IndoorsNode!;
        var first = main.AreaChartForTest();
        Check(first is { Boxes.Count: > 0 } && first.Title.Length > 0 && first.Dots!.Any(d => d.Name == "The way out"),
            $"down a dungeon the map is the dungeon's: the chamber by the door, and nothing yet of the rest ({first?.Title}; {first?.Boxes?.Count} cells)");
        Check(main.MapSpot().Y < Indoors.Threshold && main.MapSpot().DistanceTo(door) < 5, "asked for the world instead, the hero's marked at the door they came in by");
        var maze = room.Maze!;
        for (var r = maze.Rows - 2; r >= 0; r -= 2)
        {
            p.GlobalPosition = room.CellMiddle(maze.Cols / 2, r) + Vector3.Up * 0.6f;
            p.Velocity = Vector3.Zero;
            await Frames(16);
        }
        var walked = main.AreaChartForTest();
        Check(walked is { Boxes: { } cells } && cells.Count > first!.Boxes!.Count && walked.Walls is { Count: > 0 },
            $"and it grows as the tunnels are walked ({first?.Boxes?.Count} cells, then {walked?.Boxes?.Count}; {walked?.Walls?.Count} walls drawn)");
        main.GoOutsideForTest();
        await Frames(10);

        // A Hell has its own map.
        main.GoHellsForTest(1);
        await Frames(20);
        var hell = main.AreaChartForTest();
        Check(hell is { } h && h.Title.Contains("Hell 1 of") && h.Dots!.Any(d => d.Name.StartsWith("Down to")) && h.Dots!.Any(d => d.Name.StartsWith("The way up")) && h.Outline is { Count: 4 },
            $"a Hell has its own map: the way up, the way down, its pools and whoever holds ground in it ({hell?.Title}; {hell?.Rings?.Count} pools, {hell?.Dots?.Count} marks)");
        main.GoOutsideForTest();
        await Frames(10);
    }
}
