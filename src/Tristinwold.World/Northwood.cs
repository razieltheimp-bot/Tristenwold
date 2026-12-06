using Tristinwold.Gameplay;

namespace Tristinwold.World;

/// <summary>
/// The Northwood: the great forest north of Tristinwold, thick with giant trees. A road runs from the west gate through
/// it to the treetop village and on out of the north, and a road runs west to the Strand, the long beach under the
/// western mountains. Everything else in there is a maze of narrow paths between walls of giant trunks, and at the
/// ends of those paths are the guardians. North of the wood the Westreach mountains begin at its edge, run along behind
/// it, then swoop far to the west and down to the coast.
/// </summary>
public static class Northwood
{
    public const double CentreX = -40, CentreZ = -760, Wide = 640, Deep = 530;
    public const double VillageX = -140, VillageZ = -640, ExitX = -100, ExitZ = -1300;
    /// <summary>A maze cell's size, how far a path reaches from its line, and how far apart the trunks of a wall stand.</summary>
    public const double Cell = 44, PathHalf = 2.8, RoadHalf = 4.5, Trunks = 4.6;

    /// <summary>
    /// The road from the west gate past the village and on out of the north. It goes round Hollowheart to the west, in
    /// the open ground about it, not through it: the great trees' roots spread wide, and the middle one stands where
    /// the road would have run.
    /// </summary>
    public static readonly (double X, double Z)[] NorthRoad =
        [(-108, -4), (-180, -130), (-160, -300), (VillageX - 75, VillageZ + 40), (VillageX - 80, VillageZ - 40), (-170, -800), (-120, -1000), (-130, -1150), (ExitX, ExitZ)];
    /// <summary>Where the way to Hollowheart ends, at the foot of the village and clear of the roots: where its wagons pull up.</summary>
    public static readonly (double X, double Z) VillageGate = (VillageX - 2, VillageZ + 30);
    /// <summary>The way to the village itself: up the north road, and in to the gate.</summary>
    public static readonly (double X, double Z)[] VillageRoad = [(-108, -4), (-180, -130), (-160, -300), VillageGate];
    /// <summary>The road from the west gate to the Strand, past the wood's western edge.</summary>
    public static readonly (double X, double Z)[] WestRoad = [(-108, -4), (-400, -120), (-690, -260), (-960, -260)];

    /// <summary>The Westreach: where its crest runs, from the wood's north-west edge, far to the west and down to the sea.</summary>
    static readonly (double X, double Z)[] Ridge =
        [(-620, -1330), (-1100, -1430), (-1750, -1220), (-2350, -720), (-2620, 0), (-2460, 820), (-2200, 1500)];
    const double RidgeHigh = 175, RidgeWide = 210;
    const double BayX = -1500, BayZ = -250, BayWide = 520, BayDeep = 430;

    static double Sq(double x) => x * x;

    static double Ease(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    static double ToSegment(double x, double z, (double X, double Z) a, (double X, double Z) b)
    {
        var (dx, dz) = (b.X - a.X, b.Z - a.Z);
        var t = Math.Clamp(((x - a.X) * dx + (z - a.Z) * dz) / (dx * dx + dz * dz), 0, 1);
        return Math.Sqrt(Sq(x - (a.X + dx * t)) + Sq(z - (a.Z + dz * t)));
    }

    static double ToLine((double X, double Z)[] line, double x, double z)
    {
        var best = double.MaxValue;
        for (var i = 1; i < line.Length; i++) best = Math.Min(best, ToSegment(x, z, line[i - 1], line[i]));
        return best;
    }

    /// <summary>Whether a point is in the wood.</summary>
    public static bool Inside(double x, double z) => Sq((x - CentreX) / Wide) + Sq((z - CentreZ) / Deep) < 1;

    /// <summary>The land as this corner of the world has it: the mountains raised, and the bay of the Strand let in.</summary>
    public static double Shape(double x, double z, double h)
    {
        if (Elderwild.Region(x, z)) h = Elderwild.Shape(x, z, h);
        var sea = Sea(x, z);
        if (sea > 0) h += (-18 - h) * sea;
        // Out past home waters the floor falls away into the deep (see DeepSea).
        if (sea > 0.85 && DeepSea.Deep(x, z) is > 0 and var deep) h += (DeepSea.Floor - h) * deep;
        if (x < -300 && z > -1900)
        {
            var off = ToLine(Ridge, x, z);
            if (off < RidgeWide * 3)
            {
                var jag = 0.72 + 0.28 * Math.Sin(x * 0.0071 + z * 0.0043) * Math.Cos(z * 0.0093 - x * 0.0031);
                h += RidgeHigh * jag * Math.Exp(-Sq(off / RidgeWide));
            }
            var bay = Math.Sqrt(Sq((x - BayX) / BayWide) + Sq((z - BayZ) / BayDeep));
            if (bay < 1.25) h += (-5 - h) * (1 - Ease((bay - 0.82) / 0.43));
        }
        return h;
    }

    /// <summary>
    /// How far a point is out to sea (0 on land, 1 in deep water). The land south of the wood is a peninsula: ocean to the
    /// east, south and west, and the tip of it hooks back up to the east round a great cove. That cove is Tristinwold's
    /// harbour: a ship passing outside sees nothing but headland, which is why so few know it's there.
    /// </summary>
    public static double Sea(double x, double z)
    {
        if (x is > -1000 and < 150 && z is > -1500 and < 1500) return 0;
        if (Elderwild.Region(x, z)) return Elderwild.Strait(x, z);
        // The ocean is a great ring round the peninsula, and past it there's land again: other continents, for whoever sails that far.
        var east = Ease((x - 1180) / 120) * Ease((z + 1950) / 200) * (1 - Ease((x - OceanFar) / 300));
        var south = Ease((z - 1780) / 160) * (1 - Ease((z - OceanFar) / 300));
        var west = Ease((-2960 - x) / 140) * Ease((z + 1950) / 200) * (1 - Ease((-x - OceanFar) / 300));
        var open = Math.Min(Math.Max(east, Math.Max(south, west)), 1 - Island(x, z));
        var cove = 1 - Ease((Math.Sqrt(Sq((x - 560) / 400) + Sq((z - 150) / 460)) - 0.86) / 0.14);
        var mouth = 1 - Ease((ToSegment(x, z, (720, -240), (1240, -470)) - 62) / 26);
        var strait = 1 - Ease((ToSegment(x, z, (-1500, 120), (-1540, 1900)) - 96) / 40);
        var inlet = 1 - Ease((ToSegment(x, z, (770, -250), (800, -640)) - 40) / 24); // up from the cove's mouth to Greywater's quay
        return Math.Max(open, Math.Max(cove, Math.Max(mouth, Math.Max(strait, inlet))));
    }

    /// <summary>How far a point is out on the open ocean (the ring round the peninsula), islands and all: nothing to do with the cove, the strait or the inlets.</summary>
    public static double OpenSea(double x, double z)
    {
        if (x is > -1000 and < 150 && z is > -1500 and < 1500) return 0;
        var east = Ease((x - 1180) / 120) * Ease((z + 1950) / 200) * (1 - Ease((x - OceanFar) / 300));
        var south = Ease((z - 1780) / 160) * (1 - Ease((z - OceanFar) / 300));
        var west = Ease((-2960 - x) / 140) * Ease((z + 1950) / 200) * (1 - Ease((-x - OceanFar) / 300));
        return Math.Min(Math.Max(east, Math.Max(south, west)), 1 - Island(x, z));
    }

    public const double OceanFar = 5600;

    /// <summary>The islands scattered over the ocean: 1 on an island, and nothing near home waters.</summary>
    public static double Island(double x, double z)
    {
        if (Math.Sqrt(x * x + z * z) < 2400) return 0;
        var (cx, cz) = (Math.Floor(x / 900), Math.Floor(z / 900));
        var dice = Math.Abs(Math.Sin(cx * 12.9898 + cz * 78.233) * 43758.5453) % 1;
        if (dice > 0.34) return 0;
        var (ix, iz) = ((cx + 0.3 + dice * 1.1) * 900, (cz + 0.7 - dice) * 900);
        return 1 - Ease((Math.Sqrt(Sq(x - ix) + Sq(z - iz)) - 90 - dice * 500) / 90);
    }

    /// <summary>The peninsula behind the wood and the mountains: cut off, and with few villages but those on the roads and the coast.</summary>
    public static bool CutOff(double x, double z) => z > -1320 && x > -3000 && x < 1300;

    // ---- the roads and the maze -----------------------------------------------------------------------------------

    static readonly HashSet<(int, int, int, int)> Open = [];
    static readonly HashSet<(int, int)> Cells = [];

    static (int I, int J) CellOf(double x, double z) => ((int)Math.Floor((x - CentreX) / Cell), (int)Math.Floor((z - CentreZ) / Cell));
    static (double X, double Z) Middle(int i, int j) => (CentreX + (i + 0.5) * Cell, CentreZ + (j + 0.5) * Cell);

    /// <summary>The maze's cells: everything in the wood north of the village, carved once by a walk that never crosses itself.</summary>
    static Northwood()
    {
        for (var i = -16; i <= 16; i++)
            for (var j = -13; j <= 13; j++)
            {
                var (x, z) = Middle(i, j);
                if (Inside(x, z) && z < VillageZ - 30) Cells.Add((i, j));
            }
        var seen = new HashSet<(int, int)>();
        var stack = new Stack<(int I, int J)>();
        var start = CellOf(VillageX, VillageZ - 90);
        stack.Push(start);
        seen.Add(start);
        var state = 0x51ED27u;
        uint Next() { state ^= state << 13; state ^= state >> 17; state ^= state << 5; return state; }
        while (stack.Count > 0)
        {
            var (i, j) = stack.Peek();
            var ways = new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) }.Where(c => Cells.Contains(c) && !seen.Contains(c)).ToArray();
            if (ways.Length == 0) { stack.Pop(); continue; }
            var next = ways[Next() % ways.Length];
            Open.Add(Key((i, j), next));
            seen.Add(next);
            stack.Push(next);
        }
    }

    static (int, int, int, int) Key((int I, int J) a, (int I, int J) b) =>
        a.I < b.I || a.I == b.I && a.J < b.J ? (a.I, a.J, b.I, b.J) : (b.I, b.J, a.I, a.J);

    /// <summary>Every cell of the maze can be reached from every other: how many there are, for the tests.</summary>
    public static int MazeCells => Cells.Count;
    public static int MazePaths => Open.Count;

    /// <summary>On a road, safe from the guardians if not from everything else.</summary>
    public static bool OnRoad(double x, double z) => ToLine(NorthRoad, x, z) < RoadHalf || ToLine(WestRoad, x, z) < RoadHalf || ToLine(VillageRoad, x, z) < RoadHalf;

    /// <summary>
    /// A spot pushed out past the roots of whichever of Hollowheart's great trees it would be inside, and a step more,
    /// so nobody stands in a trunk. The roots spread to about two and a half times a tree's girth at the ground.
    /// </summary>
    public static (double X, double Z) OutOfTrunks(double x, double z)
    {
        // The trees stand close and their roots run together: pushed out of one, a spot may be in the next, so keep
        // pushing until it's clear of them all (and if it's caught between them, out from the village's middle).
        for (var pass = 0; pass < 8; pass++)
        {
            var moved = false;
            foreach (var t in Hearts)
            {
                var (dx, dz) = (x - t.X, z - t.Z);
                var d = Math.Sqrt(dx * dx + dz * dz);
                var clear = t.Radius * RootSpread + 2;
                if (d >= clear) continue;
                var (ux, uz) = d < 0.01 ? (0.0, 1.0) : (dx / d, dz / d);
                (x, z) = (t.X + ux * clear, t.Z + uz * clear);
                moved = true;
            }
            if (!moved) return (x, z);
        }
        while (InRoots(x, z))
        {
            var (dx, dz) = (x - VillageX, z - VillageZ);
            var d = Math.Max(0.01, Math.Sqrt(dx * dx + dz * dz));
            (x, z) = (x + dx / d * 2, z + dz / d * 2);
        }
        return (x, z);
    }

    /// <summary>How far from a great tree's centre anyone walking keeps (its roots, and a step more).</summary>
    public static double Clearance(HeartTree t) => t.Radius * RootSpread + 2;

    /// <summary>Whether a spot is in the roots of any of Hollowheart's great trees (within <see cref="Clearance"/>, less <paramref name="slack"/>).</summary>
    public static bool InRoots(double x, double z, double slack = 0) =>
        Hearts.Any(t => (x - t.X) * (x - t.X) + (z - t.Z) * (z - t.Z) < Math.Pow(Clearance(t) - slack, 2));

    /// <summary>Whether the straight way between two spots runs through any great tree's roots.</summary>
    public static bool Blocked(double x, double z, double gx, double gz, double slack = 0)
    {
        foreach (var t in Hearts)
        {
            var (sx, sz) = (gx - x, gz - z);
            var len2 = sx * sx + sz * sz;
            var u = len2 < 1e-9 ? 0 : Math.Clamp(((t.X - x) * sx + (t.Z - z) * sz) / len2, 0, 1);
            var (cx, cz) = (x + sx * u - t.X, z + sz * u - t.Z);
            if (cx * cx + cz * cz < Math.Pow(Clearance(t) - slack, 2)) return true;
        }
        return false;
    }

    /// <summary>
    /// Where to head next, walking from (<paramref name="x"/>, <paramref name="z"/>) to (<paramref name="gx"/>,
    /// <paramref name="gz"/>): straight there if no great tree's roots are in the way; otherwise a few metres on in the
    /// nearest direction to it that is clear, turning a little at a time, so a walker works its way round the trees, one
    /// or several, as anyone would. <paramref name="side"/> is the way they're going round (1 or -1; 0 when nothing's in
    /// the way): kept from step to step, so nobody dithers between two trees, turning one way and then the other.
    /// Someone already in the roots is sent straight out first.
    /// </summary>
    public static (double X, double Z) Around(double x, double z, double gx, double gz, ref int side, double look = 6)
    {
        if (InRoots(x, z, 0.5)) return OutOfTrunks(x, z);
        if (!Blocked(x, z, gx, gz, 0.3)) { side = 0; return (gx, gz); }
        var heading = Math.Atan2(gz - z, gx - x);
        var dist = Math.Min(look, Math.Sqrt((gx - x) * (gx - x) + (gz - z) * (gz - z)));
        int[] ways = side == 0 ? [1, -1] : [side];
        foreach (var way in ways)
            for (var k = 1; k <= 34; k++)
            {
                var a = heading + way * k * Math.PI / 18;
                var (px, pz) = (x + Math.Cos(a) * dist, z + Math.Sin(a) * dist);
                if (Blocked(x, z, px, pz, 0.3)) continue;
                if (side == 0)
                {
                    // Choosing which way round: the way that turns least, unless the other way turns no more.
                    var other = Enumerable.Range(1, k).FirstOrDefault(j => !Blocked(x, z, x + Math.Cos(heading - way * j * Math.PI / 18) * dist, z + Math.Sin(heading - way * j * Math.PI / 18) * dist, 0.3));
                    side = other > 0 && other < k ? -way : way;
                    if (side != way) { a = heading - way * other * Math.PI / 18; (px, pz) = (x + Math.Cos(a) * dist, z + Math.Sin(a) * dist); }
                }
                return (px, pz);
            }
        side = -side; // all the way round that way and still blocked: try the other way
        return OutOfTrunks(x + (x - gx) * 0.1, z + (z - gz) * 0.1);
    }

    /// <summary><see cref="Around(double, double, double, double, ref int, double)"/> for a single step, with no way round kept.</summary>
    public static (double X, double Z) Around(double x, double z, double gx, double gz)
    {
        var side = 0;
        return Around(x, z, gx, gz, ref side);
    }

    /// <summary>How far a great tree's roots spread at the ground, for its girth (its trunk swells to this at its foot).</summary>
    public const double RootSpread = 2.45;

    /// <summary>On a road or a path of the maze: kept clear of trees, and trodden to dirt.</summary>
    public static bool OnPath(double x, double z)
    {
        if (OnRoad(x, z)) return true;
        var (i, j) = CellOf(x, z);
        if (!Cells.Contains((i, j))) return false;
        var (mx, mz) = Middle(i, j);
        var (dx, dz) = (x - mx, z - mz);
        if (Math.Abs(dx) < PathHalf && Math.Abs(dz) < PathHalf) return true;
        if (dx > 0 && Math.Abs(dz) < PathHalf && Open.Contains(Key((i, j), (i + 1, j)))) return true;
        if (dx < 0 && Math.Abs(dz) < PathHalf && Open.Contains(Key((i, j), (i - 1, j)))) return true;
        if (dz > 0 && Math.Abs(dx) < PathHalf && Open.Contains(Key((i, j), (i, j + 1)))) return true;
        return dz < 0 && Math.Abs(dx) < PathHalf && Open.Contains(Key((i, j), (i, j - 1)));
    }

    /// <summary>The giant trees standing in a square of the world: the walls of the maze, trunk beside trunk, so its paths can't be cut across.</summary>
    public static IEnumerable<(double X, double Z)> GiantsIn(double x0, double z0, double size)
    {
        if (x0 + size < CentreX - Wide || x0 > CentreX + Wide || z0 + size < CentreZ - Deep || z0 > CentreZ + Deep) yield break;
        // Each cell's walls lie between its middle and the next cell's: a cross of lines at the cell corners' grid.
        var (i0, j0) = CellOf(x0, z0);
        var (i1, j1) = CellOf(x0 + size, z0 + size);
        for (var i = i0 - 1; i <= i1; i++)
            for (var j = j0 - 1; j <= j1; j++)
            {
                var (mx, mz) = Middle(i, j);
                foreach (var (x, z) in Wall((i, j), (i + 1, j), mx + Cell / 2, mz, true).Concat(Wall((i, j), (i, j + 1), mx, mz + Cell / 2, false)))
                    if (x >= x0 && x < x0 + size && z >= z0 && z < z0 + size && !OnPath(x, z)) yield return (x, z);
                // South of the maze they stand free, thick among the rest.
                if (mz >= VillageZ - 30 && Inside(mx, mz))
                    for (var k = 0; k < 3; k++)
                    {
                        var (sx, sz) = (mx + Math.Sin(i * 37.1 + j * 11.3 + k * 5.7) * Cell * 0.45, mz + Math.Cos(i * 13.7 - j * 29.9 + k * 3.1) * Cell * 0.45);
                        if (sx >= x0 && sx < x0 + size && sz >= z0 && sz < z0 + size && !OnPath(sx, sz) && !NearVillage(sx, sz)) yield return (sx, sz);
                    }
            }
    }

    /// <summary>The trunks along the side between two cells, with a gap if the maze runs through it.</summary>
    static IEnumerable<(double X, double Z)> Wall((int I, int J) a, (int I, int J) b, double x, double z, bool alongZ)
    {
        if (!Cells.Contains(a) && !Cells.Contains(b)) yield break;
        var open = Open.Contains(Key(a, b));
        for (var along = -Cell / 2; along < Cell / 2; along += Trunks)
        {
            if (open && Math.Abs(along + Trunks / 2) < PathHalf + 1.5) continue;
            var wobble = Math.Sin(x * 12.9 + z * 78.2 + along * 37.7) * 1.1;
            yield return alongZ ? (x + wobble, z + along) : (x + along, z + wobble);
        }
    }

    // ---- Hollowheart, the guardians and the dragon ---------------------------------------------------------------

    /// <summary>The great trees the village grew up through, the first the Heartwood, and how high their decks are grown.</summary>
    public sealed record HeartTree(double X, double Z, double Radius, double Height);
    public const float DeckHeight = 13;

    public static readonly IReadOnlyList<HeartTree> Hearts =
    [
        new(VillageX, VillageZ, 9, 62),
        new(VillageX - 34, VillageZ - 8, 6, 50),
        new(VillageX + 32, VillageZ - 12, 6.5f, 52),
        new(VillageX - 20, VillageZ + 36, 5, 44),
        new(VillageX + 26, VillageZ + 38, 5.5f, 46),
    ];

    /// <summary>A guardian of the wood: where it stands at the end of the small paths, and how far its ground runs.</summary>
    /// <param name="Loot">What it leaves: worth the terrible thing it is to take it.</param>
    public sealed record Guardian(string Id, string Name, string Kind, double X, double Z, double Territory, string Loot, bool Corrupted = false);

    public static readonly IReadOnlyList<Guardian> Guardians =
    [
        new("mosswarden", "Ulmoth the Mosswarden", "guardian_moss", -420, -905, 70, "mosswarden_staff"),
        new("blightroot", "Ashvael the Blighted", "guardian_blight", 318, -782, 70, "blightthorn", Corrupted: true),
        new("barkbreaker", "Korrun Barkbreaker", "guardian_bark", 142, -1124, 70, "barkbreaker_maul"),
        new("drowned", "Selmeth of the Drowned Root", "guardian_elder", -312, -1176, 70, "drowned_mantle"),
    ];

    /// <summary>Where the rot runs, round the guardian that turned.</summary>
    public const double RotRadius = 175;
    public static bool Corrupted(double x, double z)
    {
        var g = Guardians.First(g => g.Corrupted);
        return Math.Sqrt(Sq(x - g.X) + Sq(z - g.Z)) < RotRadius;
    }

    /// <summary>The cave under the western front, where the wood and the mountains overlap, and what sleeps there.</summary>
    public const double LairX = -640, LairZ = -1190;
    public const string DragonName = "Verdaxis, the Fifth Guardian";

    /// <summary>Raffkin's perch, off the road where a hero looking for trouble will find it.</summary>
    public const double RaffkinX = -262, RaffkinZ = -470;

    /// <summary>The logging camp at the wood's edge.</summary>
    public const double CampX = 40, CampZ = -222;

    // ---- what's out there ------------------------------------------------------------------------------------------

    /// <summary>How hard this part of the wood is, as the level a hero should be: 3 on the way to the village, rising to 8 at the northern exit.</summary>
    public static double Level(double x, double z) => z >= VillageZ ? 3 : 3 + 5 * Ease((VillageZ - z) / (VillageZ - ExitZ));

    /// <summary>How hard the things of the wood hit, for a level (<see cref="WorldGen.Danger"/>'s scale).</summary>
    public static double DangerFor(double level) => 1 + (level - 1) * 0.12;

    /// <summary>Turlin's den, under the same hill as the lair, and the grove at its foot where his fruit grows.</summary>
    public const double DenX = -520, DenZ = -1060, GroveX = -618, GroveZ = -1158;
    /// <summary>Where he sets up to be helpful, and where a clue he's left lies: out from the guardian, on the wood side of its ground.</summary>
    public const double TurlinX = 52, TurlinZ = -214;
    public static (double X, double Z) ClueFor(string guardian)
    {
        var g = Guardians.First(x => x.Id == guardian);
        var (dx, dz) = (VillageX - g.X, VillageZ - g.Z);
        var way = Math.Max(1, Math.Sqrt(dx * dx + dz * dz));
        return (g.X + dx / way * 70, g.Z + dz / way * 70);
    }

    public static bool NearVillage(double x, double z) => Math.Sqrt(Sq(x - VillageX) + Sq(z - VillageZ)) < 95;

    /// <summary>Kept clear of the wild trees: the village's ground, the camp's cut, the guardians' glades.</summary>
    public static bool Clearing(double x, double z) =>
        Math.Sqrt(Sq(x - VillageX) + Sq(z - VillageZ)) < 62 || Math.Sqrt(Sq(x - CampX) + Sq(z - CampZ)) < 36 ||
        Math.Sqrt(Sq(x - LairX) + Sq(z - LairZ)) < 20 || Guardians.Any(g => Math.Sqrt(Sq(x - g.X) + Sq(z - g.Z)) < 26);

    /// <summary>What grazes round Hollowheart, always: deer with their fawns and a pair of foxes, tame enough to hunt, and the only wild life the village lets near.</summary>
    public static readonly IReadOnlyList<Herd> VillageHerds =
    [
        new("northwood:village:deer", "deer", VillageX - 50, VillageZ + 22, 3, 26, Young: 2),
        new("northwood:village:deer2", "deer", VillageX + 54, VillageZ + 18, 2, 24, Young: 1),
        new("northwood:village:fox", "fox", VillageX + 4, VillageZ - 48, 2, 22, Young: 1),
        new("northwood:village:deer3", "deer", VillageX + 6, VillageZ + 64, 2, 24, Young: 1),
    ];

    /// <summary>What lives in the wood: a band in about one cell of three, harder the further north, and round the village only what grazes.</summary>
    public static IEnumerable<Herd> Near(double x, double z, double radius)
    {
        foreach (var h in VillageHerds)
            if (h.DistanceTo(x, z) <= radius) yield return h;
        const double step = Cell * 2;
        for (var cx = Math.Floor((x - radius) / step); cx * step <= x + radius; cx++)
            for (var cz = Math.Floor((z - radius) / step); cz * step <= z + radius; cz++)
            {
                var (hx, hz) = ((cx + 0.5) * step, (cz + 0.5) * step);
                if (!Inside(hx, hz) || NearVillage(hx, hz) || Math.Sqrt(Sq(hx - x) + Sq(hz - z)) > radius) continue;
                var roll = Math.Abs(((long)cx * 73856093L) ^ ((long)cz * 19349663L));
                if (roll % 3 != 0) continue;
                var level = Level(hx, hz);
                string[] kinds = level < 4.5 ? ["wolf", "boar", "bandit"] : level < 6.5 ? ["goblin", "bandit", "wolf"] : ["deathcrest_ape", "draugr", "goblin"];
                var kind = kinds[roll / 7 % kinds.Length];
                yield return new Herd($"northwood:{cx}:{cz}", kind, hx, hz, 2 + (int)(level / 3), 18,
                    Name: Corrupted(hx, hz) ? $"Corrupted {Bestiary.Get(kind).Name}" : null);
            }
    }
}
