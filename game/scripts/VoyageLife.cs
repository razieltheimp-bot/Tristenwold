using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// What a voyage on somebody else's ship needs of the real sea (see <see cref="AtSea"/>): the lanes over the world's
/// own water, where each port lies on it, the piers a ship can tie up at, and getting the hero and their company on
/// and off her deck. There's no stage for it any more: a voyage is sailed where the sea is.
/// </summary>
public partial class Main
{
    SeaLanes? _lanes;

    /// <summary>
    /// The sea lanes of this world: open water deep enough for a hull, clear of the moving island. Out on the open
    /// ocean east and south of the peninsula the sea's own shape says it's deep (the bed lies at 18 m there, or far
    /// deeper); anywhere near a shore, and all down the west where the mountains run, the ground itself is sounded.
    /// </summary>
    public SeaLanes Lanes => _lanes ??= new SeaLanes((x, z) => !Brasswake.Blocks(x, z)
        && (x > -300 && Northwood.Sea(x, z) >= 0.97 || _world.Height(x, z) < WorldGen.WaterLevel - 4));

    /// <summary>Water enough under a point for a ship to sail over it.</summary>
    public bool SeaRoom(Vector3 p) => _world.Height(p.X, p.Z) < WorldGen.WaterLevel - 2.5 && !City.OnPier(p) && !Brasswake.Blocks(p.X, p.Z);

    /// <summary>The ports with a pier of their own on the real shore: where a ship lies at it, how she lies, and where the hero steps ashore.</summary>
    readonly Dictionary<string, (Vector3 Berth, float Yaw, Vector3 Landing)> _portPiers = [];

    /// <summary>A port's own pier, made known by whatever built it (see Harbours).</summary>
    public void SetPortPier(string port, Vector3 berth, float yaw, Vector3 landing) => _portPiers[port] = (berth, yaw, landing);

    /// <summary>
    /// The pier a voyage's ship ties up at in a port, if it has one on the real shore: Druitt's and Greywater's quays,
    /// and the landing of each of the hero's colonies.
    /// </summary>
    public (Vector3 Berth, float Yaw, Vector3 Landing)? PortPier(string port)
    {
        if (_portPiers.TryGetValue(port, out var pier)) return pier;
        if (_city.ColoniesOf(_player.Company).FirstOrDefault(h => $"harbour:{h.Town}" == port) is { } colony && LandingOf(colony) is { } l)
            return (l.Sea with { Y = 0 }, Mathf.Atan2(l.Seaward.X, l.Seaward.Z), l.Shore);
        return null;
    }

    /// <summary>
    /// Where a voyage's ship is bound on the real sea: alongside its port's own pier where there is one, else the open
    /// water nearest where the charts have the port (see <see cref="SeaLanes.Sites"/>), or a cruise's hunting ground.
    /// </summary>
    public (double X, double Z) PortBerth(Voyage v)
    {
        if (v.Raid)
        {
            var (hx, hz) = SeaLanes.HuntingGround(v.Leagues);
            return Lanes.Berth(hx, hz);
        }
        if (PortPier(v.Port) is { } pier) return (pier.Berth.X, pier.Berth.Z);
        if (SeaLanes.Sites.TryGetValue(v.Port, out var site)) return Lanes.Berth(site.X, site.Z);
        // A port that isn't on the charts' own list (a hometown on some other coast): out on its bearing, a league at a time.
        var (bearing, far) = (Helm.Bearing(v.Port), Seas.LeagueMetres * Math.Max(1, v.Leagues));
        return Lanes.Berth(SeaLanes.Gate.X + Math.Sin(bearing) * far, SeaLanes.Gate.Z + Math.Cos(bearing) * far, 60);
    }

    /// <summary>The hero's company put where they're told, one place each: about a deck, or round the hero ashore.</summary>
    public void CompanyTo(Func<int, Vector3> spot)
    {
        var i = 0;
        foreach (var c in _companions.Where(c => IsInstanceValid(c) && c.State != EnemyState.Dead && c != _player.Mount))
        {
            c.Carried = false;
            c.GlobalPosition = spot(i++);
            c.Velocity = Vector3.Zero;
            c.ResetPhysicsInterpolation();
        }
    }

    /// <summary>Off a ship that's tied up and onto the shore beside her, the company with the hero. She stays where she is.</summary>
    public void StepAshore(Vector3 at)
    {
        _terrain.EnsureAround(at, 1);
        _player.GlobalPosition = at with { Y = Math.Max(City.FloorAt(at), at.Y) + 0.5f }; // on a pier's planks where that's what it is, not on the sand under them
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        CrewTo(_player.GlobalPosition, null);
    }

    /// <summary>For the self-test.</summary>
    public IReadOnlyDictionary<string, (Vector3 Berth, float Yaw, Vector3 Landing)> PortPiersForTest => _portPiers;
}
