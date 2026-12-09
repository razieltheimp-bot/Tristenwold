namespace Tristinwold.World;

/// <summary>
/// The way over the real sea from one place to another: every voyage is sailed on the world's own water, round its
/// headlands and its islands, and not on a stage of its own. The sea is read as a grid of cells of open deep water
/// (deep in the middle of each and a little way to every side, so a hull has room), the shortest way through them is
/// found, and it's pulled straight wherever there's nothing in the way. A place that no water reaches is come as near
/// to as a ship can get.
/// </summary>
public sealed class SeaLanes(Func<double, double, bool> deep)
{
    /// <summary>A cell of the sea, in metres, and how many of them the charts run to either way from Tristinwold.</summary>
    public const double Cell = 60;
    public const int Half = 105;
    const int Side = Half * 2 + 1;
    /// <summary>How far to each side of a cell's middle the water has to be deep.</summary>
    const double Room = Cell * 0.45;

    readonly sbyte[] _open = new sbyte[Side * Side]; // 0 not looked at yet, 1 open water, -1 not

    static int Index(int cx, int cz) => (cz + Half) * Side + cx + Half;
    static bool Inside(int cx, int cz) => Math.Abs(cx) <= Half && Math.Abs(cz) <= Half;
    static (int X, int Z) CellOf(double x, double z) => ((int)Math.Round(x / Cell), (int)Math.Round(z / Cell));

    /// <summary>Whether a cell is open deep water with room for a hull.</summary>
    public bool Open(int cx, int cz)
    {
        if (!Inside(cx, cz)) return false;
        var i = Index(cx, cz);
        if (_open[i] == 0)
        {
            var (x, z) = (cx * Cell, cz * Cell);
            _open[i] = deep(x, z) && deep(x + Room, z) && deep(x - Room, z) && deep(x, z + Room) && deep(x, z - Room) ? (sbyte)1 : (sbyte)-1;
        }
        return _open[i] > 0;
    }

    /// <summary>Whether a point lies in open water.</summary>
    public bool OpenAt(double x, double z)
    {
        var (cx, cz) = CellOf(x, z);
        return Open(cx, cz);
    }

    /// <summary>The open cell nearest a point, looking this many cells out from it; null if there's no open water about.</summary>
    public (int X, int Z)? Nearest(double x, double z, int reach = 14)
    {
        var (cx, cz) = CellOf(x, z);
        (int X, int Z)? best = null;
        var (bestD, found) = (double.MaxValue, -1);
        for (var r = 0; r <= reach && (found < 0 || r <= found + 1); r++) // one ring more than the first that has any: a corner of it may be nearer
            for (var dz = -r; dz <= r; dz++)
                for (var dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != r || !Open(cx + dx, cz + dz)) continue;
                    var d = Sq((cx + dx) * Cell - x) + Sq((cz + dz) * Cell - z);
                    if (d >= bestD) continue;
                    (best, bestD) = ((cx + dx, cz + dz), d);
                    if (found < 0) found = r;
                }
        return best;
    }

    /// <summary>Where a ship lies off a place: the open water nearest it, or the place itself if there's none to be found.</summary>
    public (double X, double Z) Berth(double x, double z, int reach = 30) => Nearest(x, z, reach) is { } c ? (c.X * Cell, c.Z * Cell) : (x, z);

    static double Sq(double v) => v * v;

    static readonly (int X, int Z)[] Ways = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)];

    /// <summary>
    /// How keenly the search makes for where it's going rather than looking about (1 is the surest shortest way; more
    /// looks at far less of the sea, and what it finds is pulled straight afterwards anyway).
    /// </summary>
    const double Keen = 1.5;

    /// <summary>
    /// The way by water from one point to another: the first point, the turns between, and the last (or, where no water
    /// reaches it, the nearest a ship can come: then <c>Reached</c> is false). Each end may stand a little out of the
    /// open water (alongside a pier, say): the ship goes straight between it and the nearest open water.
    /// </summary>
    public (List<(double X, double Z)> Way, bool Reached) Plan((double X, double Z) from, (double X, double Z) to)
    {
        var way = new List<(double X, double Z)> { from };
        if (Nearest(from.X, from.Z) is not { } a || Nearest(to.X, to.Z) is not { } b)
        {
            way.Add(to);
            return (way, false);
        }
        var (start, goal) = (Index(a.X, a.Z), Index(b.X, b.Z));
        var came = new Dictionary<int, int>();
        var cost = new Dictionary<int, double> { [start] = 0 };
        var queue = new PriorityQueue<int, double>();
        queue.Enqueue(start, 0);
        double Left(int cx, int cz) => Math.Sqrt(Sq(cx - b.X) + Sq(cz - b.Z));
        var (near, nearLeft) = (start, Left(a.X, a.Z));
        var done = new HashSet<int>();
        while (queue.TryDequeue(out var at, out _))
        {
            if (at == goal) { near = goal; break; }
            if (!done.Add(at)) continue;
            var (cx, cz) = (at % Side - Half, at / Side - Half);
            foreach (var (dx, dz) in Ways)
            {
                var (nx, nz) = (cx + dx, cz + dz);
                if (!Open(nx, nz) || dx != 0 && dz != 0 && !(Open(cx + dx, cz) && Open(cx, cz + dz))) continue; // no cutting a corner of the land
                var next = Index(nx, nz);
                var g = cost[at] + (dx != 0 && dz != 0 ? Math.Sqrt(2) : 1);
                if (cost.TryGetValue(next, out var had) && had <= g) continue;
                cost[next] = g;
                came[next] = at;
                var left = Left(nx, nz);
                if (left < nearLeft) (near, nearLeft) = (next, left);
                queue.Enqueue(next, g + left * Keen);
            }
        }
        var cells = new List<(double X, double Z)>();
        for (var at = near; ; at = came[at])
        {
            cells.Add(((at % Side - Half) * Cell, (at / Side - Half) * Cell));
            if (at == start) break;
        }
        cells.Reverse();
        // Pulled straight: from each turn, on to the furthest one there's clear water all the way to.
        for (var i = 0; i < cells.Count;)
        {
            way.Add(cells[i]);
            if (i == cells.Count - 1) break;
            var j = cells.Count - 1;
            while (j > i + 1 && !Clear(cells[i], cells[j])) j--;
            i = j;
        }
        var reached = near == goal;
        if (reached) way.Add(to);
        return (way, reached);
    }

    /// <summary>Open water all the way from one point to another.</summary>
    public bool Clear((double X, double Z) a, (double X, double Z) b)
    {
        var d = Math.Sqrt(Sq(b.X - a.X) + Sq(b.Z - a.Z));
        var steps = Math.Max(1, (int)Math.Ceiling(d / (Cell / 3)));
        for (var s = 0; s <= steps; s++)
            if (!OpenAt(a.X + (b.X - a.X) * s / steps, a.Z + (b.Z - a.Z) * s / steps)) return false;
        return true;
    }

    // ---- where things are on the sea ---------------------------------------------------------------------------

    /// <summary>
    /// The pilot's way out of Tristinwold's cove, from the north pier to the open sea: across the cove clear of the
    /// ships at anchor, through its mouth, and round the rocks off the headland (the packet's own way out: see
    /// <see cref="Brasswake.Course"/>). Home again, the same the other way.
    /// </summary>
    public static readonly IReadOnlyList<(double X, double Z)> Pilotage =
        [(120, -37), (160, -40), (175, -115), (420, -160), (720, -260), (1240, -470), (1310, -640), (1500, -680)];

    /// <summary>The open sea off the cove's mouth, where the pilot's way ends and a ship shapes her own course.</summary>
    public static (double X, double Z) Gate => Pilotage[^1];

    /// <summary>
    /// Where the ports over the sea lie on the real ocean, as near as the charts have them: up and down the coast for
    /// the near ones, out among the islands for the next, and on the far shores for the last. A ship lies off each in
    /// the nearest open water (see <see cref="Berth"/>), so one set down on the far land is come to at its coast.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, (double X, double Z)> Sites = new Dictionary<string, (double X, double Z)>
    {
        ["port:saltmere"] = (1440, -1480),      // the next cape up the coast
        ["port:brinehollow"] = (1460, 1320),    // down the coast
        ["port:vosk"] = (3300, 900),            // across the strait
        ["port:corrow"] = (4000, 2300),         // out over open water
        ["port:ambermouth"] = (500, 5700),      // south, on the far shore
        ["port:skerrylund"] = (-4300, -900),    // the western isles
        ["port:halcyon"] = (-3000, 5700),       // a warm coast, south and west
        ["port:cinderisles"] = (4900, -1500),   // east
        ["port:pearlatoll"] = (4700, 4300),     // south and east
        ["port:verdane"] = (5900, 1500),        // the far continent, east
        ["port:ostmark"] = (-5900, 800),        // the far continent's cold shore, west
    };

    /// <summary>The hunting ground of a pirate cruise, by how far out the crew's standing takes her: out in the lanes east of the cove.</summary>
    public static (double X, double Z) HuntingGround(int leagues) => (1700 + 550 * Math.Clamp(leagues, 1, 5), 500 + 260 * Math.Clamp(leagues, 1, 5));

    /// <summary>How long a way is, in metres.</summary>
    public static double Length(IReadOnlyList<(double X, double Z)> way)
    {
        var sum = 0.0;
        for (var i = 1; i < way.Count; i++) sum += Math.Sqrt(Sq(way[i].X - way[i - 1].X) + Sq(way[i].Z - way[i - 1].Z));
        return sum;
    }

    /// <summary>
    /// Where a ship is so many metres along a way, which way she's heading there (radians, as a compass: 0 is +Z), and
    /// which of its points she makes for next.
    /// </summary>
    public static (double X, double Z, double Heading, int Next) Along(IReadOnlyList<(double X, double Z)> way, double metres)
    {
        if (way.Count == 0) return (0, 0, 0, 0);
        if (way.Count == 1) return (way[0].X, way[0].Z, 0, 1);
        metres = Math.Max(0, metres);
        for (var i = 1; i < way.Count; i++)
        {
            var leg = Math.Sqrt(Sq(way[i].X - way[i - 1].X) + Sq(way[i].Z - way[i - 1].Z));
            var heading = Math.Atan2(way[i].X - way[i - 1].X, way[i].Z - way[i - 1].Z);
            if (metres <= leg || i == way.Count - 1)
            {
                var t = leg <= 0 ? 1 : Math.Min(1, metres / leg);
                return (way[i - 1].X + (way[i].X - way[i - 1].X) * t, way[i - 1].Z + (way[i].Z - way[i - 1].Z) * t, heading, t >= 1 ? i + 1 : i);
            }
            metres -= leg;
        }
        return (way[^1].X, way[^1].Z, 0, way.Count);
    }
}
