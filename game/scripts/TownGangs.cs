using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// A gang of its own for every place with a stone wall round it (see <see cref="Gangs.ForTown"/>): the walled towns and
/// cities out in the world, and a hero's colony once its wall is up. Each has a hall inside the wall, a long hall like
/// Tristinwold's gang houses, with the same trap door in its floor and the same cellars under it: side rooms with more
/// of the gang in each, and at the far end the one who leads them, in one day in four and very hard to beat.
/// <para>In a town a couple of them stand about their door. In a colony they keep below, out of the settlers' way.</para>
/// </summary>
public partial class Main
{
    /// <summary>Where each place's gang hall stands, and its door's seed (another long hall next door isn't it).</summary>
    readonly Dictionary<string, (Vector3 At, int Seed)> _gangHalls = [];

    public void GangHallStands(string town, Vector3 at, int seed) => _gangHalls[town] = (at, seed);
    public void GangHallGone(string town) => _gangHalls.Remove(town);
    public IReadOnlyDictionary<string, (Vector3 At, int Seed)> GangHallsForTest => _gangHalls;

    /// <summary>The gang whose hall this door is: one of Tristinwold's three by where it stands, or a walled place's own by its door.</summary>
    Gang? GangHallAt(Vector3 at, int seed)
    {
        if (Gangs.All.FirstOrDefault(g => City.GangPlaces[g.Id].House is var h && new Vector2(h.X - at.X, h.Z - at.Z).Length() < 18) is { } capital) return capital;
        foreach (var (town, hall) in _gangHalls)
            if ((hall.Seed < 0 || hall.Seed == seed) && new Vector2(hall.At.X - at.X, hall.At.Z - at.Z).Length() < 18) return Gangs.ForTown(town);
        return null;
    }

    /// <summary>A couple of a town's gang by their own door, the way Tristinwold's stand by theirs.</summary>
    public List<Enemy> TownGangCrew(Gang gang, Vector3 hall, Vector3 towards)
    {
        var list = new List<Enemy>();
        var front = new Vector3(towards.X - hall.X, 0, towards.Z - hall.Z);
        front = front.Length() > 1 ? front.Normalized() : Vector3.Forward;
        var side = new Vector3(-front.Z, 0, front.X);
        foreach (var along in new[] { -1.6f, 1.6f })
        {
            var spot = hall + front * 8 + side * along;
            var e = Enemy.Create(Bestiary.Get(gang.Kind), spot with { Y = City.FloorAt(spot) + 0.5f });
            (e.Faction, e.Roam) = (gang.Id, 3);
            AddEnemy(e);
            e.Stats.Name = gang.Member;
            e.RefreshPlate();
            list.Add(e);
        }
        return list;
    }

    /// <summary>The name over a gang hall's door, where nothing else puts one up.</summary>
    static void GangSign(Node3D root, Vector3 at, string text) => root.AddChild(new Label3D
    {
        Text = text, Position = at, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 64, OutlineSize = 12,
        Modulate = new Color("#e8dcc4"), PixelSize = 0.02f,
    });
}

public partial class Places
{
    /// <summary>
    /// A walled town's gang hall: a long hall on the first free ground inside the wall, tried on the diagonals first
    /// (well off the gate roads) and then all round; and if the town's too full for it, hard by the wall outside. It
    /// goes up after everything else, so nothing that was there before is moved or changed by it.
    /// </summary>
    void GangHall(Node3D parent, Settlement s, string colour, Built b)
    {
        var gang = Gangs.ForTown(s.Id);
        var r = s.Radius;
        Node3D? hall = null;
        var angles = Enumerable.Range(0, 4).Select(k => Math.PI / 4 + k * Math.PI / 2)
            .Concat(Enumerable.Range(0, 24).Select(k => k * Math.PI / 12 + 0.13))
            .Where(a => !Enumerable.Range(0, 4).Any(g => Math.Abs(Mathf.Wrap((float)a - g * Mathf.Pi / 2, -Mathf.Pi, Mathf.Pi)) < 0.3f)).ToList();
        foreach (var d in new[] { r * 0.78, r * 0.66, r * 0.56, r * 0.46, r + 13 }) // (the last, outside the wall: there's always room there)
        {
            if (d < r && d > r - 10) continue; // too near the wall to stand
            foreach (var a in angles)
                if ((hall = Building(parent, s, "barracks", colour, Math.Cos(a) * d, Math.Sin(a) * d, -(float)a + Mathf.Pi / 2, 6.5f, gang.House)) is not null) break;
            if (hall is not null) break;
        }
        if (hall is null) return;
        var at = hall.Position; // (a town's buildings are set down in the world's own measure)
        main.GangHallStands(s.Id, at, hall.HasMeta("seed") ? (int)hall.GetMeta("seed") : -1);
        b.Enemies.AddRange(main.TownGangCrew(gang, at, Ground(s.X, s.Z)));
    }
}
