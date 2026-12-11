using Godot;

namespace Tristinwold.Game;

/// <summary>A chamber or room on a structure's plan: where it is in the structure's own metres, how wide, and whether the hero has been in it.</summary>
public sealed record ChartRoom(string Id, string Name, Vector2 At, float Radius, bool Seen);

/// <summary>
/// The plan of the structure the hero is inside (the mine's chambers and drifts, a ship's deck), as much of it as they've
/// seen, for the map in place of the world: rooms and the ways between them, an outline where the structure has one, a few
/// marked spots, and where the hero stands and faces on it. Distances are the structure's own metres.
/// </summary>
public sealed record StructureChart(
    string Title,
    IReadOnlyList<ChartRoom> Rooms,
    IReadOnlyList<(string From, string To)> Links,
    IReadOnlyList<Vector2>? Outline,
    IReadOnlyList<(Vector2 At, string Name)> Marks,
    Vector2 Player,
    Vector2 Facing,
    float MetresPerPixel,
    IReadOnlyList<ChartBox>? Boxes = null,
    IReadOnlyList<(Vector2 A, Vector2 B)>? Walls = null,
    IReadOnlyList<ChartRing>? Rings = null,
    IReadOnlyList<ChartDot>? Dots = null,
    string? Paper = null,
    string? Ground = null,
    string? Note = null);

/// <summary>A squared piece of a plan: a hall, a room, a house, a stretch of tunnel floor. Named or not, with an edge drawn round it or not.</summary>
public sealed record ChartBox(Vector2 At, Vector2 Size, string Name = "", string Colour = "#8a7458", bool Edged = true);

/// <summary>A round thing on a plan: a town's wall, a pool, a ring of distance. Its radius is in the plan's metres.</summary>
public sealed record ChartRing(Vector2 At, float Radius, string Colour, bool Filled = false, string Name = "", float Width = 2);

/// <summary>A spot on a plan with a name: a door, a stair, a world out in the dark. Its size is in pixels, whatever the plan's scale.</summary>
public sealed record ChartDot(Vector2 At, string Name, string Colour = "#ffd27a", float Pixels = 3.5f, bool Ringed = false);
