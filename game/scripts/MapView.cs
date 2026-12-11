using Godot;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The company's map: dark where nobody has been, drawn in as the company explores. Places
/// they have found are marked; places they have only heard of are grey. The same control is
/// the corner minimap and, larger, the full map on M (scroll to zoom, drag to pan). On the full
/// map a mark's name, and a few lines about it, show when the pointer is on it.
/// </summary>
public partial class MapView : Control
{
    public required WorldGen World { get; init; }
    public required ExploredMap Explored { get; init; }
    public required Func<Vector3> Player { get; init; }
    public required Func<Vector3> Facing { get; init; }
    public Func<IEnumerable<(double X, double Z)>> Goals { get; init; } = () => [];
    /// <summary>The lairs found, near home and out in the far country.</summary>
    public Func<IEnumerable<(double X, double Z, string Name)>> Lairs { get; init; } = () => [];
    /// <summary>The hero's own things left about the world (a colony, a ship, a wagon, a skyboat), so they're never lost: kind is "colony", "ship", "wagon" or "skyboat".</summary>
    public Func<IEnumerable<(double X, double Z, string Name, string Kind)>> Belongings { get; init; } = () => [];
    /// <summary>Every other company's colonies, with a line on whose each is: on everyone's map, been there or not.</summary>
    public Func<IEnumerable<(double X, double Z, string Name, string Whose)>> Colonies { get; set; } = () => [];
    /// <summary>The places the hero's councils have to do with: one they rule ("rule", gold), sit on ("seat", green), or hold over another ("held", red).</summary>
    public Func<IEnumerable<(double X, double Z, string Kind)>> Holdings { get; set; } = () => [];
    public bool Mini { get; init; }

    /// <summary>
    /// The sorts of marker a hero can turn off, on the map and the mini map both, and the ones they have: towns and
    /// villages, the ways down into dungeons, lairs and camps, where their quests point, their own things, and the
    /// rings round the places their councils have to do with.
    /// </summary>
    public static readonly (string Id, string Name)[] Marks = [("towns", "Towns"), ("dungeons", "Dungeons"), ("lairs", "Lairs and camps"), ("quests", "Quests"), ("mine", "Your things"), ("colonies", "Other colonies"), ("councils", "Councils")];
    public static readonly HashSet<string> Off = [];
    static bool Shows(string mark) => !Off.Contains(mark);
    /// <summary>The plan of whatever the hero is inside (the mine, a ship), drawn in place of the world while they are; null out of doors.</summary>
    public Func<StructureChart?>? Structure { get; init; }
    /// <summary>What the land on the map is called, written over it: the world is Tristinwold, as its first city is.</summary>
    public Func<string>? Title { get; set; }
    /// <summary>
    /// Whether the map shows the place the hero is in (a town's streets, a dungeon's tunnels, a Hell, a world out in the
    /// dark, the dark itself) or the world it lies in: the map's own switch, "This place".
    /// </summary>
    public static bool AreaWanted { get; set; } = true;

    /// <summary>
    /// Every name written out beside its mark, as the map used to be: only if the hero asks for it (the map's own
    /// switch). A company that had been everywhere had two hundred names on top of each other and could read none of
    /// them. Without it, the full map shows a mark's name when the pointer is on it.
    /// </summary>
    public static bool AllNames { get; set; }

    /// <summary>Where the pointer is taken to be, for a picture or a test; otherwise the mouse, or where a finger last touched.</summary>
    public Vector2? PointerForTest { get; set; }

    /// <summary>A mark on the full map that can be pointed at: where it is on screen, how big it is, its name, and the lines under the name.</summary>
    readonly record struct Pin(Vector2 At, float Reach, string Name, Color Colour, string[] Lines, bool Over = false);
    readonly List<Pin> _pins = [];

    /// <summary>How far past a mark's own edge the pointer still counts as on it (pixels): a finger is no mouse.</summary>
    internal const float PointSlack = 9;

    /// <summary>The mark the pointer is on: the nearest of those within reach, or -1.</summary>
    internal static int Pointed(IReadOnlyList<(Vector2 At, float Reach)> marks, Vector2 pointer)
    {
        var (best, nearest) = (-1, float.MaxValue);
        for (var i = 0; i < marks.Count; i++)
        {
            var d = marks[i].At.DistanceTo(pointer);
            if (d <= marks[i].Reach + PointSlack && d < nearest) (best, nearest) = (i, d);
        }
        return best;
    }

    /// <summary>"1.4 km north-east of you."</summary>
    internal static string Far(Vector2 from, Vector2 to)
    {
        var d = to - from;
        var m = d.Length();
        if (m < 25) return "You are here.";
        string[] names = ["north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west"];
        var way = names[(int)Mathf.PosMod(Mathf.Round(Mathf.RadToDeg(Mathf.Atan2(d.X, -d.Y)) / 45), 8)];
        return $"{(m < 1000 ? $"{m:0} m" : $"{m / 1000:0.0} km")} {way} of you.";
    }

    static string Country(double x, double z) => $"Level {Math.Max(1, (int)Math.Round((double)WorldGen.LevelAt(x, z)))} country.";

    /// <summary>A story cut to its first sentence or two, so the note stays a note.</summary>
    internal static string Short(string story)
    {
        story = story.Trim();
        if (story.Length <= 190) return story;
        var end = story.IndexOf(". ", 60, StringComparison.Ordinal);
        if (end > 0 && end <= 220) return story[..(end + 1)];
        var cut = story.LastIndexOf(' ', 180);
        return story[..(cut > 0 ? cut : 180)].TrimEnd(',', ';', ':') + "...";
    }

    /// <summary>What the note says under a place's name: what it is, its story in brief, a way down, what the hero's councils have to do with it, and how far.</summary>
    internal static string[] About(Settlement s, bool heard, DungeonKind? below, string? holding, Vector2 player)
    {
        var where = $"{Country(s.X, s.Z)} {Far(player, new Vector2((float)s.X, (float)s.Z))}";
        if (heard) return ["Only heard of: nobody in your company has been there yet.", where];
        var what = char.ToUpperInvariant(s.What[0]) + s.What[1..];
        var lines = new List<string> { s.Epithet.Trim().Length > 0 ? $"{what}: {s.Epithet.Trim().TrimEnd('.')}." : $"{what}." };
        if (s.Story.Trim().Length > 0) lines.Add(Short(s.Story));
        if (below is { } d) lines.Add($"A way down here: the {Dungeons.Called(d)}.");
        if (holding is not null) lines.Add(holding);
        lines.Add(where);
        return [.. lines];
    }

    /// <summary>Metres per pixel.</summary>
    public float MetresPerPixel { get; set; } = 4;
    Vector2 _pan;
    bool _dragging;

    readonly Dictionary<(int, int), Image> _images = [];
    readonly Dictionary<(int, int), ImageTexture> _textures = [];
    readonly HashSet<(int, int)> _dirty = [];
    double _sinceUpload;

    static readonly Color Fog = new("#15130f");
    static readonly Color Ink = new("#e8dcc4");

    public override void _Ready()
    {
        ClipContents = true;
        MouseFilter = Mini ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
    }

    /// <summary>Colours in cells the company has just seen.</summary>
    public void Revealed(IEnumerable<(int Cx, int Cz)> cells)
    {
        foreach (var (cx, cz) in cells)
        {
            var tile = TileOf(cx, cz);
            if (!_images.TryGetValue(tile, out var image)) continue; // painted whole when first drawn
            image.SetPixel(cx - tile.Item1 * ExploredMap.TileCells, cz - tile.Item2 * ExploredMap.TileCells, CellColour(cx, cz));
            _dirty.Add(tile);
        }
    }

    public void Recentre() => _pan = Vector2.Zero;

    public void Zoom(float by) => MetresPerPixel = Mathf.Clamp(MetresPerPixel * by, 0.5f, 64);

    public override void _Process(double delta)
    {
        _sinceUpload += delta;
        if (_sinceUpload > 0.5)
        {
            _sinceUpload = 0;
            foreach (var tile in _dirty)
                if (_textures.TryGetValue(tile, out var tex)) tex.Update(_images[tile]);
            _dirty.Clear();
        }
        if (IsVisibleInTree()) QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (Mini) return;
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true }: MetresPerPixel = Mathf.Max(0.5f, MetresPerPixel / 1.25f); break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true }: MetresPerPixel = Mathf.Min(64, MetresPerPixel * 1.25f); break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } b: _dragging = b.Pressed; break;
            case InputEventMouseMotion m when _dragging: _pan -= m.Relative * MetresPerPixel; break;
            case InputEventMagnifyGesture g: Zoom(1 / g.Factor); break; // pinch
        }
    }

    /// <summary>Inside something: its plan instead of the world. The drifts and chambers seen, a faint ring where a known drift leads on, an outline if it has one, and you on it.</summary>
    void DrawStructure(StructureChart chart)
    {
        var size = Size;
        var mpp = chart.MetresPerPixel * MetresPerPixel / (Mini ? 3 : 6); // the wheel zooms the plan as it zooms the map
        var centre = chart.Player + (Mini ? Vector2.Zero : _pan);
        Vector2 ToScreen(Vector2 p) => (p - centre) / mpp + size / 2;
        var font = ThemeDB.FallbackFont;
        var rock = new Color("#2a241c");
        var floor = new Color("#8a7458");
        var faint = new Color(0.55f, 0.5f, 0.42f, 0.55f);
        var at = chart.Rooms.ToDictionary(r => r.Id, r => r.At);
        if (chart.Paper is { } paper) DrawRect(new Rect2(Vector2.Zero, size), new Color(paper));
        var dark = chart.Paper is not null; // a dark sheet (the Hells, the dark between the worlds) is written on in a pale ink
        var ink = dark ? new Color("#e8e0d0") : Ink;
        if (chart.Outline is { Count: > 2 } hull)
        {
            var points = hull.Select(ToScreen).ToArray();
            DrawColoredPolygon(points, new Color(chart.Ground ?? "#6a5236"));
            DrawPolyline([.. points, points[0]], ink, 2);
        }
        foreach (var ring in chart.Rings ?? [])
        {
            var (p, r) = (ToScreen(ring.At), Mathf.Max(1.5f, ring.Radius / mpp));
            if (ring.Filled) DrawCircle(p, r, new Color(ring.Colour));
            else DrawArc(p, r, 0, Mathf.Tau, 72, new Color(ring.Colour), ring.Width);
            if (!Mini && ring.Name.Length > 0) DrawString(font, p + new Vector2(-r * 0.7f, -r * 0.72f - 4), ring.Name, HorizontalAlignment.Left, -1, 13, ink);
        }
        foreach (var box in chart.Boxes ?? [])
        {
            var rect = new Rect2(ToScreen(box.At - box.Size / 2), box.Size / mpp);
            DrawRect(rect, new Color(box.Colour));
            if (box.Edged) DrawRect(rect, rock, false, 1.5f);
            if (!Mini && box.Name.Length > 0) DrawString(font, rect.Position + new Vector2(3, 13), box.Name, HorizontalAlignment.Left, -1, 12, ink);
        }
        foreach (var (a, b) in chart.Walls ?? []) DrawLine(ToScreen(a), ToScreen(b), dark ? new Color("#b0a090") : rock, 2);
        foreach (var (from, to) in chart.Links)
        {
            var seen = chart.Rooms.First(r => r.Id == from).Seen && chart.Rooms.First(r => r.Id == to).Seen;
            DrawLine(ToScreen(at[from]), ToScreen(at[to]), seen ? floor : faint, Mathf.Max(3, 6 / mpp));
        }
        foreach (var r in chart.Rooms)
        {
            var p = ToScreen(r.At);
            if (r.Seen) { DrawCircle(p, r.Radius / mpp, floor); DrawArc(p, r.Radius / mpp, 0, Mathf.Tau, 40, rock, 2); }
            else DrawArc(p, r.Radius / mpp, 0, Mathf.Tau, 40, faint, 2);
            if (!Mini || (r.At - chart.Player).Length() < r.Radius + 6)
                DrawString(font, p + new Vector2(-r.Radius / mpp, r.Radius / mpp + 14), r.Seen ? r.Name : $"{r.Name}?", HorizontalAlignment.Left, -1, Mini ? 11 : 14, r.Seen ? Ink : faint);
        }
        foreach (var (spot, name) in chart.Marks)
        {
            var p = ToScreen(spot);
            DrawCircle(p, 3, new Color("#ffd27a"));
            if (!Mini) DrawString(font, p + new Vector2(6, 4), name, HorizontalAlignment.Left, -1, 12, ink);
        }
        foreach (var dot in chart.Dots ?? [])
        {
            var p = ToScreen(dot.At);
            if (p.X < -20 || p.Y < -20 || p.X > size.X + 20 || p.Y > size.Y + 20) continue;
            DrawCircle(p, dot.Pixels + 1.2f, dark ? new Color("#0a0a12") : rock);
            DrawCircle(p, dot.Pixels, new Color(dot.Colour));
            if (dot.Ringed) DrawArc(p, dot.Pixels + 4, 0, Mathf.Tau, 24, new Color("#ffe0a0"), 1.5f);
            if (!Mini && dot.Name.Length > 0)
            {
                DrawString(font, p + new Vector2(dot.Pixels + 5, 5) + Vector2.One, dot.Name, HorizontalAlignment.Left, -1, 13, dark ? new Color("#0a0a12") : new Color(1, 1, 1, 0.6f));
                DrawString(font, p + new Vector2(dot.Pixels + 5, 5), dot.Name, HorizontalAlignment.Left, -1, 13, ink);
            }
        }
        var me = ToScreen(chart.Player);
        var dir = chart.Facing.Normalized();
        if (dir == Vector2.Zero) dir = Vector2.Up;
        var side = new Vector2(-dir.Y, dir.X);
        DrawColoredPolygon([me + dir * 9, me - dir * 6 + side * 6, me - dir * 6 - side * 6], new Color("#ffd27a"));
        if (Mini) { DrawRect(new Rect2(Vector2.Zero, size), new Color(ink, 0.5f), false, 2); return; }
        DrawString(font, new Vector2(16, 30), chart.Title, HorizontalAlignment.Left, -1, 22, ink);
        DrawString(font, new Vector2(16, 52), chart.Note ?? "This place's own map. Scroll or pinch to zoom, drag to pan, M to close. Untick \"This place\" for the world it lies in.", HorizontalAlignment.Left, -1, 14, ink);
    }

    public override void _Draw()
    {
        var size = Size;
        DrawRect(new Rect2(Vector2.Zero, size), Fog);
        if (Structure?.Invoke() is { } chart) { DrawStructure(chart); return; }
        var player = Player();
        var centre = new Vector2(player.X, player.Z) + _pan;
        Vector2 ToScreen(double x, double z) => new Vector2((float)x - centre.X, (float)z - centre.Y) / MetresPerPixel + size / 2;

        // The explored land, tile by tile.
        var tileMetres = (float)(ExploredMap.TileCells * ExploredMap.Cell);
        var half = size / 2 * MetresPerPixel;
        var (tx0, tz0) = ((int)Mathf.Floor((centre.X - half.X) / tileMetres), (int)Mathf.Floor((centre.Y - half.Y) / tileMetres));
        var (tx1, tz1) = ((int)Mathf.Floor((centre.X + half.X) / tileMetres), (int)Mathf.Floor((centre.Y + half.Y) / tileMetres));
        var known = Explored.Tiles.ToHashSet();
        for (var tx = tx0; tx <= tx1; tx++)
            for (var tz = tz0; tz <= tz1; tz++)
            {
                if (!known.Contains((tx, tz))) continue;
                var tl = ToScreen(tx * tileMetres, tz * tileMetres);
                DrawTextureRect(Texture((tx, tz)), new Rect2(tl, Vector2.One * tileMetres / MetresPerPixel), false);
            }

        // The roads, as every carter knows them.
        var road = new Color("#8a6a48", 0.9f);
        var width = Mini ? 1.5f : 2f;
        foreach (var r in World.Highways.Roads) DrawPolyline([.. r.Line.Select(p => ToScreen(p.X, p.Z))], road, width);
        foreach (var line in new[] { Northwood.NorthRoad, Northwood.WestRoad }) DrawPolyline([.. line.Select(p => ToScreen(p.X, p.Z))], road, width);

        // Places found, and places only heard of.
        var font = ThemeDB.FallbackFont;
        var you = new Vector2(player.X, player.Z);
        _pins.Clear();
        var holdings = Holdings().ToList();
        foreach (var id in Explored.Discovered.Concat(Explored.Rumored.Except(Explored.Discovered)))
        {
            if (World.Find(id) is not { } s) continue;
            var p = ToScreen(s.X, s.Z);
            if (p.X < -50 || p.Y < -20 || p.X > size.X + 50 || p.Y > size.Y + 20) continue;
            var heard = !Explored.Discovered.Contains(id);
            var wayDown = heard || !Shows("dungeons") ? null : Dungeons.Of(World, s);
            if (!Shows("towns") && wayDown is null) continue; // with the towns off, only the places with a way down that's wanted
            var colour = heard ? new Color(0.7f, 0.7f, 0.7f, 0.8f) : s.Hostile ? new Color("#d05a40") : s.IsCity ? new Color("#ffd27a") : Ink;
            var r = s.IsCity ? 6f : 3.5f;
            if (s.Hostile) { DrawLine(p - new Vector2(r, r), p + new Vector2(r, r), colour, 2); DrawLine(p + new Vector2(-r, r), p + new Vector2(r, -r), colour, 2); }
            else if (s.IsCity) DrawRect(new Rect2(p - Vector2.One * r, Vector2.One * r * 2), colour);
            else DrawCircle(p, r, colour);
            // A way down that's been found: a little doorway under the mark, and what it leads to after the name.
            var below = wayDown;
            if (below is not null) DrawRect(new Rect2(p + new Vector2(-2.5f, r + 1.5f), new Vector2(5, 4)), new Color("#c8a0ff"), false, 1.5f);
            if (Mini && !s.IsCity) continue;
            var label = heard ? $"{s.Name} ?" : below is { } d ? $"{s.Name} ({Dungeons.Mark(d)})" : s.Name;
            if (Mini || AllNames) DrawString(font, p + new Vector2(r + 3, 4), label, HorizontalAlignment.Left, -1, s.IsCity ? 15 : 12, colour);
            if (Mini) continue;
            var mine = holdings.Where(h => Math.Abs(h.X - s.X) < 2 && Math.Abs(h.Z - s.Z) < 2).Select(h => h.Kind).FirstOrDefault();
            var holding = mine switch { null => null, "rule" => "You rule this place.", "seat" => "You sit on its council.", _ => "A council of yours holds it." };
            _pins.Add(new Pin(p, r, heard ? $"{s.Name} ?" : s.Name, colour, About(s, heard, below, holding, you)));
        }

        // Rings round the places the hero's councils rule, sit on, or hold.
        foreach (var (x, z, kind) in Shows("councils") ? holdings : [])
        {
            var p = ToScreen(x, z);
            if (p.X < -20 || p.Y < -20 || p.X > size.X + 20 || p.Y > size.Y + 20) continue;
            var ring = kind switch { "rule" => new Color("#ffd27a"), "seat" => new Color("#7ad87a"), _ => new Color("#e06050") };
            DrawArc(p, Mini ? 7 : 10, 0, Mathf.Tau, 28, ring, 2.5f);
            if (kind == "held" && !Mini) DrawString(font, p + new Vector2(-14, -13), "held", HorizontalAlignment.Left, -1, 10, ring);
        }

        foreach (var (x, z, name) in Shows("lairs") ? Lairs() : [])
        {
            var p = ToScreen(x, z);
            if (p.X < -50 || p.Y < -20 || p.X > size.X + 50 || p.Y > size.Y + 20) continue;
            var lair = new Color("#b070e0");
            DrawColoredPolygon([p + new Vector2(0, -6), p + new Vector2(5, 4), p + new Vector2(-5, 4)], lair);
            if (Mini) continue;
            if (AllNames) DrawString(font, p + new Vector2(7, 4), name, HorizontalAlignment.Left, -1, 11, lair);
            _pins.Add(new Pin(p, 6, name, lair, ["A lair or camp your company has found.", $"{Country(x, z)} {Far(you, new Vector2((float)x, (float)z))}"]));
        }

        // Everyone else's colonies: a house like your own, in another colour, whether you've been that way or not.
        foreach (var (x, z, name, whose) in Shows("colonies") ? Colonies() : [])
        {
            var p = ToScreen(x, z);
            if (p.X < -10 || p.Y < -10 || p.X > size.X + 10 || p.Y > size.Y + 10) continue;
            var theirs = new Color("#8fe0e0");
            DrawCircle(p, 8, new Color(0, 0, 0, 0.55f));
            DrawRect(new Rect2(p + new Vector2(-4, -1), new Vector2(8, 5)), theirs);
            DrawColoredPolygon([p + new Vector2(-5.5f, -1), p + new Vector2(0, -6), p + new Vector2(5.5f, -1)], theirs);
            if (Mini) continue;
            if (AllNames) DrawString(font, p + new Vector2(10, 4), name, HorizontalAlignment.Left, -1, 12, theirs);
            _pins.Add(new Pin(p, 8, name, theirs, [whose, $"{Country(x, z)} {Far(you, new Vector2((float)x, (float)z))}"]));
        }

        // Your own things, wherever you left them: pinned to the edge, pointing the way, when they're off the map.
        foreach (var (x, z, name, kind) in Shows("mine") ? Belongings() : [])
        {
            var at = ToScreen(x, z);
            var off = at.X < 8 || at.Y < 8 || at.X > size.X - 8 || at.Y > size.Y - 8;
            var p = new Vector2(Mathf.Clamp(at.X, 9, size.X - 9), Mathf.Clamp(at.Y, 9, size.Y - 9));
            var colour = kind switch { "colony" => new Color("#7ad87a"), "ship" => new Color("#7ab8f0"), "skyboat" => new Color("#b8a0f0"), "isle" => new Color("#e8c060"), "stolen" => new Color("#ff5a44"), "shrine" => new Color("#e8d8ff"), _ => new Color("#e0b070") };
            DrawCircle(p, 8, new Color(0, 0, 0, 0.55f));
            switch (kind)
            {
                case "colony": // a house
                    DrawRect(new Rect2(p + new Vector2(-4, -1), new Vector2(8, 5)), colour);
                    DrawColoredPolygon([p + new Vector2(-5.5f, -1), p + new Vector2(0, -6), p + new Vector2(5.5f, -1)], colour);
                    break;
                case "ship": // a hull and a sail
                    DrawColoredPolygon([p + new Vector2(-6, 2), p + new Vector2(6, 2), p + new Vector2(3.5f, 5.5f), p + new Vector2(-3.5f, 5.5f)], colour);
                    DrawColoredPolygon([p + new Vector2(0, -6), p + new Vector2(4.5f, 1), p + new Vector2(0, 1)], colour);
                    DrawLine(p + new Vector2(0, -6), p + new Vector2(0, 2), colour, 1);
                    break;
                case "skyboat": // a gas-bag over a little hull
                    DrawCircle(p + new Vector2(0, -2.5f), 4.5f, colour);
                    DrawRect(new Rect2(p + new Vector2(-3, 3), new Vector2(6, 2.5f)), colour);
                    break;
                case "shrine": // an altar under a flame
                    DrawRect(new Rect2(p + new Vector2(-5, 1), new Vector2(10, 4)), colour);
                    DrawRect(new Rect2(p + new Vector2(-2.5f, -2), new Vector2(5, 3)), colour);
                    DrawColoredPolygon([p + new Vector2(-2, -2.5f), p + new Vector2(0, -7), p + new Vector2(2, -2.5f)], colour);
                    break;
                case "stolen": // a beacon: a ring, and a mark in it
                    DrawArc(p, 7, 0, Mathf.Tau, 20, colour, 1.6f);
                    DrawColoredPolygon([p + new Vector2(0, -4.5f), p + new Vector2(4.5f, 0), p + new Vector2(0, 4.5f), p + new Vector2(-4.5f, 0)], colour);
                    break;
                case "isle": // a mountain on a hull
                    DrawColoredPolygon([p + new Vector2(-6.5f, 2), p + new Vector2(6.5f, 2), p + new Vector2(4.5f, 5.5f), p + new Vector2(-4.5f, 5.5f)], colour);
                    DrawColoredPolygon([p + new Vector2(-5, 2), p + new Vector2(0, -6), p + new Vector2(5, 2)], colour);
                    break;
                default: // a wagon: its bed and two wheels
                    DrawRect(new Rect2(p + new Vector2(-5.5f, -3.5f), new Vector2(11, 5)), colour);
                    DrawCircle(p + new Vector2(-3, 3), 2, colour);
                    DrawCircle(p + new Vector2(3, 3), 2, colour);
                    break;
            }
            if (Mini) continue;
            // Off the map it keeps its name and how far (it's there so it's never lost); on it, the name waits for the pointer like any other.
            if (AllNames || off) DrawString(font, p + new Vector2(10, 4), off ? $"{name} ({(new Vector2((float)x, (float)z) - new Vector2(player.X, player.Z)).Length():0} m)" : name, HorizontalAlignment.Left, -1, 12, colour);
            var yours = kind switch { "colony" => "Your colony.", "ship" => "Your ship, where you left her.", "skyboat" => "Your skyboat, where you left her.", "isle" => "Your island.", "shrine" => "A shrine you raised.", "stolen" => "Stolen from you: where she is now. Go and get her, or call her home at the harbour master's.", _ => "Your wagon, where you left it." };
            _pins.Add(new Pin(p, 8, name, colour, [yours, Far(you, new Vector2((float)x, (float)z))]));
        }

        foreach (var (x, z) in Shows("quests") ? Goals() : [])
        {
            var p = ToScreen(x, z);
            p = new Vector2(Mathf.Clamp(p.X, 6, size.X - 6), Mathf.Clamp(p.Y, 6, size.Y - 6)); // pinned to the edge if off the map
            DrawColoredPolygon([p + new Vector2(0, -7), p + new Vector2(6, 0), p + new Vector2(0, 7), p + new Vector2(-6, 0)], new Color("#ffcc33"));
            if (!Mini) _pins.Add(new Pin(p, 7, "A quest", new Color("#ffcc33"), ["One of your quests points here (J, the journal, says which).", Far(you, new Vector2((float)x, (float)z))], Over: true));
        }

        // You, as an arrow.
        var me = ToScreen(player.X, player.Z);
        var f = Facing();
        var dir = new Vector2(f.X, f.Z).Normalized();
        if (dir == Vector2.Zero) dir = Vector2.Up;
        var side = new Vector2(-dir.Y, dir.X);
        DrawColoredPolygon([me + dir * 9, me - dir * 6 + side * 6, me - dir * 3, me - dir * 6 - side * 6], Colors.White);

        if (Mini) { DrawRect(new Rect2(Vector2.Zero, size), new Color(Ink, 0.5f), false, 2); return; }
        if (Title?.Invoke() is { Length: > 0 } title) DrawString(font, new Vector2(16, 30), title, HorizontalAlignment.Left, -1, 22, Ink);
        DrawString(font, new Vector2(16, 52), $"North is up. {MetresPerPixel:0.#} m per pixel. Scroll or pinch to zoom, drag to pan, M to close. Point at a mark (or tap it) for its name.", HorizontalAlignment.Left, -1, 14, Ink);

        // The mark the pointer is on: ringed, and its name and a few lines about it in a note beside the pointer.
        if (_dragging && PointerForTest is null) return;
        var pointer = PointerForTest ?? GetLocalMousePosition();
        if (PointerForTest is null && pointer.Y > Size.Y - 84) return; // over the switches and buttons along the bottom, not the map
        // A quest's mark sits on top of the place it points at: the place answers first, and names the quest under it.
        var under = _pins.Where(x => !x.Over).ToList();
        var on = Pointed([.. under.Select(x => (x.At, x.Reach))], pointer);
        if (on >= 0) on = _pins.IndexOf(under[on]);
        else on = Pointed([.. _pins.Select(x => (x.At, x.Reach))], pointer);
        if (on < 0) return;
        var pin = _pins[on];
        DrawArc(pin.At, pin.Reach + 5, 0, Mathf.Tau, 28, Colors.White, 1.5f);
        // Others under the same pointer (a map zoomed far out stacks them): named, so the hero knows to zoom in.
        var also = _pins.Where((x, i) => i != on && x.At.DistanceTo(pointer) <= x.Reach + PointSlack).OrderBy(x => x.At.DistanceTo(pointer)).Select(x => x.Name).Where(n => n != pin.Name).Distinct().ToList();
        var lines = pin.Lines.ToList();
        if (also.Count > 0) lines.Add($"Also here: {string.Join(", ", also.Take(4))}{(also.Count > 4 ? $" and {also.Count - 4} more" : "")}. Zoom in to tell them apart.");
        DrawNote(font, pointer, pin.Name, pin.Colour, lines);
    }

    /// <summary>A small note beside the pointer: a name and a few wrapped lines, kept on the screen and clear of the buttons along the bottom.</summary>
    void DrawNote(Font font, Vector2 pointer, string name, Color colour, List<string> lines)
    {
        const float pad = 10, gap = 4;
        const int big = 17, small = 13;
        var wide = Mathf.Min(340, Size.X - 40);
        var title = font.GetStringSize(name, HorizontalAlignment.Left, -1, big);
        var heights = lines.Select(l => font.GetMultilineStringSize(l, HorizontalAlignment.Left, wide, small).Y).ToList();
        var box = new Vector2(Mathf.Max(wide, Mathf.Min(title.X, Size.X - 40)) + pad * 2, pad * 2 + title.Y + heights.Sum() + gap * lines.Count);
        var at = pointer + new Vector2(18, 14);
        if (at.X + box.X > Size.X - 8) at.X = pointer.X - 18 - box.X;
        if (at.Y + box.Y > Size.Y - 90) at.Y = pointer.Y - 14 - box.Y;
        at = new Vector2(Mathf.Clamp(at.X, 8, Mathf.Max(8, Size.X - 8 - box.X)), Mathf.Max(40, at.Y));
        DrawRect(new Rect2(at, box), new Color(0.07f, 0.06f, 0.05f, 0.95f));
        DrawRect(new Rect2(at, box), colour, false, 1.5f);
        DrawString(font, at + new Vector2(pad, pad + font.GetAscent(big)), name, HorizontalAlignment.Left, -1, big, colour);
        var y = at.Y + pad + title.Y + gap;
        for (var i = 0; i < lines.Count; i++)
        {
            DrawMultilineString(font, new Vector2(at.X + pad, y + font.GetAscent(small)), lines[i], HorizontalAlignment.Left, wide, small, -1, Ink);
            y += heights[i] + gap;
        }
    }

    ImageTexture Texture((int, int) tile)
    {
        if (_textures.TryGetValue(tile, out var tex)) return tex;
        var image = Image.CreateEmpty(ExploredMap.TileCells, ExploredMap.TileCells, false, Image.Format.Rgba8);
        for (var bx = 0; bx < ExploredMap.TileCells; bx++)
            for (var bz = 0; bz < ExploredMap.TileCells; bz++)
            {
                var (cx, cz) = (tile.Item1 * ExploredMap.TileCells + bx, tile.Item2 * ExploredMap.TileCells + bz);
                image.SetPixel(bx, bz, Explored.IsRevealedCell(cx, cz) ? CellColour(cx, cz) : Colors.Transparent);
            }
        _images[tile] = image;
        return _textures[tile] = ImageTexture.CreateFromImage(image);
    }

    Color CellColour(int cx, int cz) => Palette.Map(World, (cx + 0.5) * ExploredMap.Cell, (cz + 0.5) * ExploredMap.Cell);

    static (int, int) TileOf(int cx, int cz) =>
        ((int)Mathf.Floor(cx / (float)ExploredMap.TileCells), (int)Mathf.Floor(cz / (float)ExploredMap.TileCells));
}
