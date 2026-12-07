using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Deviant;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Tristinwold keeps the peace where it can. The outer ring's west and north are the gangs' (see <see cref="Gangs"/>):
/// the Watch stands by its own house, the east gate, the docks, the market and the caravan yard, two to each of the
/// inner ring's gateways (who stop anyone without leave and tell them so) and at the Crown's, and walks the inner
/// ring's streets in small patrols, two together, three patrols of them (see <see cref="Stations"/>); and a squad keeps
/// each gang house the heroes have taken for it. Its beat still goes everywhere (see <see cref="Posts"/>); when a deviant comes into town after the hero, or something
/// out of the wilds chases them through the streets, the Watch comes running. And the townsfolk don't just stand
/// there, in Tristinwold or any village: whoever works with their hands or carries steel goes at it, most throw
/// whatever's to hand, and the young and the old take cover (each of them sees to that, against any trouble in the
/// street: see <see cref="Person"/> and <see cref="TownDefence"/>); and here, the priests and healers patch the hero
/// up. A fallen watchman's post is filled again in a couple of minutes.
/// </summary>
public partial class TownWatch(Main main) : Node
{
    public static IEnumerable<Vector3> PostSpots => Posts.Select(p => p.At);

    /// <summary>Where a post is, by its name ("the east gate"), for a beat to walk (see <see cref="WatchBook.Beat"/>).</summary>
    public static Vector3? PostAt(string post) => Posts.FirstOrDefault(p => p.Post == post) is { Post: not null } x ? x.At : null;

    /// <summary>The Watch's posts about the city by name, for a beat to walk (see <see cref="WatchBook.Beat"/>): not all of them stood at now.</summary>
    static readonly (Vector3 At, string Post)[] Posts =
    [
        (new(64, 0, 48), "the Watch House"), (new(92, 0, 5), "the east gate"), (new(-92, 0, 2), "the west gate"),
        (new(25, 0, -18), "the Exchange"), (new(40, 0, 64), "the Salt Barrel"), (new(-20, 0, -72), "the Warrens"), (new(104, 0, 8), "the docks"), (Main.YardAt + new Vector3(2, 0, 4), "the caravan yard"),
    ];

    /// <summary>Where a watchman stands, or the streets they walk, by a key of its own; or whose heels they keep to, a pace aside, on a patrol.</summary>
    public sealed record Station(string Key, Vector3 At, Vector3[]? Walk = null, string? Follows = null, Vector3 Aside = default);

    /// <summary>The other side of a gateway from where its first watchman stands: the same way out from the middle, as far the other side of the road through the gap.</summary>
    static Vector3 AcrossGate(Vector3 at, float degrees)
    {
        var a = Mathf.DegToRad(degrees);
        var (u, t) = (new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)));
        return u * at.Dot(u) - t * at.Dot(t) + new Vector3(0, at.Y, 0);
    }

    /// <summary>A patrol's second, a pace behind and aside of the one they walk with.</summary>
    static readonly Vector3 Heel = new(1.3f, 0, 1.1f);

    /// <summary>The inner ring's patrols, by the key of each one's leader: two walk each.</summary>
    public static readonly string[] InnerPatrols = ["inner patrol a", "inner patrol b", "inner patrol c"];
    /// <summary>The inner ring's gateways, by the key of each one's first watchman: two stand at each.</summary>
    public static readonly string[] InnerGates = ["inner east gate", "inner west gate"];

    /// <summary>The inner ring's streets, round from the Gilded Flagon: the doorsteps of its houses of note, for a patrol to walk.</summary>
    static readonly Vector3[] InnerStreets =
    [
        City.Frontage(City.GildedFlagon), City.Frontage(City.ScholarsRest), City.Frontage(City.HarrowGoods),
        City.Frontage(new Vector3(-40, City.InnerHeight, 0)), City.Frontage(City.GiltAnvil), City.Frontage(new Vector3(30, City.InnerHeight, -30)),
    ];

    /// <summary>Where the inner ring's gates are let through, from the street below (east, and south-west), and the Crown's.</summary>
    public static readonly Vector3 InnerEastGate = new(65, 0, -7), InnerWestGate = new(-61, 0, -27), CrownGate = new(35, City.InnerHeight, -5);

    /// <summary>
    /// Where the Watch stands: on the east side (its house, the east gate, the docks, the market road, the caravan yard),
    /// where it keeps the peace; at the gates of the inner ring and the Crown, and in the Exchange; and two walking the
    /// inner ring's streets. Fewer in the outer ring than there were: the gangs run the rest of it.
    /// </summary>
    static readonly Station[] Stations =
    [
        new("house", new(64, 0, 48)), new("east gate", new(92, 0, 5)), new("docks", new(104, 0, 8)), new("market", new(74, 0, 0)),
        new("yard", Main.YardAt + new Vector3(2, 0, 4)),
        new("inner east gate", InnerEastGate), new("inner west gate", InnerWestGate), new("crown gate", CrownGate), new("exchange", new(25, City.InnerHeight, -18)),
        // Two to a gateway, one each side of the road through it.
        new("inner east gate b", AcrossGate(InnerEastGate, 0)), new("inner west gate b", AcrossGate(InnerWestGate, 200)),
        // Small patrols round the inner ring's streets: two together, one going the other way round.
        new("inner patrol a", InnerStreets[0], InnerStreets), new("inner patrol a2", InnerStreets[0] + Heel, Follows: "inner patrol a", Aside: Heel),
        new("inner patrol b", InnerStreets[2], [.. InnerStreets[2..], .. InnerStreets[..2]]), new("inner patrol b2", InnerStreets[2] + Heel, Follows: "inner patrol b", Aside: Heel),
        new("inner patrol c", InnerStreets[4], [InnerStreets[4], InnerStreets[3], InnerStreets[2], InnerStreets[1], InnerStreets[0], InnerStreets[5]]),
        new("inner patrol c2", InnerStreets[4] + Heel, Follows: "inner patrol c", Aside: Heel),
    ];

    /// <summary>The squad in a gang house the Watch has taken: two, walking the streets round it.</summary>
    static IEnumerable<Station> Barracks(CityEconomy city)
    {
        foreach (var gang in Gangs.All.Where(g => city.GangOut(g.Id)))
        {
            var house = City.GangPlaces[gang.Id].House;
            var round = Enumerable.Range(0, 4).Select(i => house + new Vector3(Mathf.Cos(i * Mathf.Pi / 2 + 0.4f), 0, Mathf.Sin(i * Mathf.Pi / 2 + 0.4f)) * 11).ToArray();
            yield return new($"barracks {gang.Id} a", round[0], round);
            yield return new($"barracks {gang.Id} b", round[2], [.. round[2..], .. round[..2]]);
        }
    }

    /// <summary>The watchmen that stand in the inner ring, or at its gates: who turns away, and catches, those without leave.</summary>
    public IEnumerable<Enemy> InnerGuards => _guards.Where(kv => kv.Key.StartsWith("inner") || kv.Key is "crown gate" or "exchange").Select(kv => kv.Value)
        .Where(g => IsInstanceValid(g) && g.State != EnemyState.Dead);

    /// <summary>The watchman at one of the inner gates, if he's standing.</summary>
    public Enemy? GateGuard(string key) => _guards.GetValueOrDefault(key) is { } g && IsInstanceValid(g) && g.State != EnemyState.Dead ? g : null;

    /// <summary>Both of the watch at one of the inner gateways, those of them standing.</summary>
    public IEnumerable<Enemy> GateGuards(string key) => new[] { GateGuard(key), GateGuard($"{key} b") }.OfType<Enemy>();

    /// <summary>One of the inner ring's patrols: its leader and whoever walks with them, those of them standing.</summary>
    public IEnumerable<Enemy> PatrolOf(string key) => new[] { GateGuard(key), GateGuard($"{key}2") }.OfType<Enemy>();

    static readonly string[] Surnames = ["Bracken", "Holt", "Tamsin", "Corrow", "Edda", "Marl", "Pike", "Wrenn", "Ashby"];

    /// <summary>How long a fallen watchman's post stands empty.</summary>
    public const double RefillSeconds = 120;

    readonly Dictionary<string, Enemy> _guards = [];
    readonly Dictionary<string, double> _refill = [];
    readonly Dictionary<string, int> _walked = [];
    readonly Dictionary<string, double> _ready = [];
    readonly Tristinwold.Deviant.Rng _rng = new((ulong)GD.Randi() << 32 | GD.Randi());
    double _tick, _clock;
    bool _alarm, _hostile;

    /// <summary>The Watch is after the hero (a price on their head): every watchman turns on them at sight, until it's paid.</summary>
    public bool Hostile
    {
        get => _hostile;
        set
        {
            _hostile = value;
            foreach (var g in Guards)
            {
                if (!value) g.LoseTrack(1);
                g.Allied = !value;
                g.RefreshPlate();
            }
        }
    }

    /// <summary>The townsfolk's blows, throws and poultices so far (for the self-test).</summary>
    public int Helped => _poultices + Person.Landed;
    int _poultices;

    public IEnumerable<Enemy> Guards => _guards.Values.Where(g => IsInstanceValid(g) && g.State != EnemyState.Dead);

    /// <summary>Inside Tristinwold's walls (or on its docks): the Watch's streets.</summary>
    public static bool InTristinwold(Vector3 at) => new Vector2(at.X, at.Z).Length() < City.OuterRadius + 40;

    /// <summary>The watchmen within <paramref name="metres"/> of a place.</summary>
    public int GuardsNear(Vector3 at, float metres) => Guards.Count(g => g.GlobalPosition.DistanceTo(at) < metres);

    public override void _Ready()
    {
        foreach (var s in Stations) Post(s);
    }

    /// <summary>Every station the Watch keeps now: its own, and a squad at each gang house taken for it.</summary>
    IEnumerable<Station> Kept => Stations.Concat(Barracks(main.Economy));

    void Post(Station station)
    {
        var spot = station.Key.EndsWith(" gate b") && IsInsideTree() ? Buildings.ClearOf(GetTree(), station.At with { Y = City.FloorAt(station.At) }) : station.At; // not in anyone's wall
        var at = spot with { Y = City.FloorAt(spot) + 0.4f };
        var g = Enemy.Create(Bestiary.Get("watchman"), at, look: main.GuardLook(CityEconomy.Capital)); // armed as Tristinwold's forges allow
        main.ArmGuard(g, CityEconomy.Capital);
        g.Allied = !_hostile;
        g.Watch = true;
        g.Roam = station.Walk is not null || station.Follows is not null ? 3 : station.Key.StartsWith("inner") && station.Key.Contains("gate") ? 2 : 7; // a gateway's watch keeps to its gateway
        g.Stats.Name = $"Watchman {Surnames[(int)(GD.Randi() % Surnames.Length)]}";
        main.AddEnemy(g);
        g.RefreshPlate();
        _guards[station.Key] = g;
        _walked[station.Key] = 0;
    }

    public override void _Process(double delta)
    {
        _clock += delta;
        if ((_tick -= delta) > 0) return;
        _tick = 0.5;
        // Fallen watchmen are replaced; a squad goes into a gang house as soon as it's taken; and a patrol walks on.
        var kept = Kept.ToList();
        foreach (var station in kept)
        {
            var g = _guards.GetValueOrDefault(station.Key);
            if (g is not null && IsInstanceValid(g) && g.State != EnemyState.Dead)
            {
                // A patrol's second keeps to the heels of the one they walk with.
                if (station.Follows is { } lead && g.Rival is null && GateGuard(lead) is { } ahead)
                {
                    var beside = ahead.Home + station.Aside;
                    if (g.Home.DistanceTo(beside) > 0.5f) g.Wander(beside with { Y = City.FloorAt(beside) });
                }
                if (station.Walk is { Length: > 0 } walk && g.Rival is null && g.GlobalPosition.DistanceTo(g.Home) < 4 && _rng.Chance(0.12))
                {
                    var next = walk[_walked[station.Key] = (_walked.GetValueOrDefault(station.Key) + 1) % walk.Length];
                    g.Wander(next with { Y = City.FloorAt(next) });
                }
                continue;
            }
            if (!_guards.ContainsKey(station.Key) && station.Key.StartsWith("barracks")) { Post(station); continue; }
            if (_refill.GetValueOrDefault(station.Key) <= 0) _refill[station.Key] = _clock + RefillSeconds;
            else if (_clock >= _refill[station.Key]) { _refill[station.Key] = 0; Post(station); }
        }

        var p = main.PlayerNode;
        var roamers = main.RoamersNode;
        var threats = roamers.Near.Select(n => n.Body).Where(b => IsInstanceValid(b) && b.State != EnemyState.Dead && roamers.InTown(b.GlobalPosition)).ToList();
        if (threats.Count == 0) { _alarm = false; return; }
        if (!_alarm)
        {
            _alarm = true;
            var here = threats[0].GlobalPosition;
            main.HudNode.Toast(InTristinwold(here)
                ? $"{threats[0].Stats.Name} is in the town! The townsfolk turn on it, and someone runs for the Watch."
                : $"{threats[0].Stats.Name} is in the village! The people turn out to drive it off.", 7);
        }
        // The Watch comes running, from anywhere in town.
        foreach (var threat in threats.Where(t => InTristinwold(t.GlobalPosition)))
            foreach (var g in Guards.Where(g => g.Rival is null && g.GlobalPosition.DistanceTo(threat.GlobalPosition) < 160))
                g.Distract(threat);
        // The townsfolk join in: those who fight or throw see to that themselves (see Person); the healers patch the
        // hero up, from wherever they are but indoors behind a shut door.
        foreach (var person in main.Locals.Concat(main.PlacesNode.People).Where(IsInstanceValid))
        {
            if (person.Role != Defender.Heals || person.Hidden) continue;
            var threat = threats.MinBy(t => t.GlobalPosition.DistanceTo(person.GlobalPosition))!;
            var apart = person.GlobalPosition.DistanceTo(threat.GlobalPosition);
            if (apart > TownDefence.JoinRange || _ready.GetValueOrDefault(person.Npc.Id) > _clock) continue;
            _ready[person.Npc.Id] = _clock + TownDefence.Every * (0.8 + 0.4 * _rng.NextDouble());
            Patch(person);
        }
        // Now and then, word of who's laying into it.
        if (_rng.Chance(0.08) && main.Locals.Concat(main.PlacesNode.People).FirstOrDefault(x => IsInstanceValid(x) && x.Foe is { } f && threats.Contains(f)) is { } brave)
            main.HudNode.Log($"{brave.Npc.Name} {(brave.Role is Defender.Fights or Defender.Guards ? "lays into" : "pelts")} {brave.Foe!.Stats.Name}{(brave.Role is Defender.Fights or Defender.Guards ? "" : " with whatever's to hand")}.");
    }

    /// <summary>A priest or a healer patches the hero up, if they're near and hurt.</summary>
    void Patch(Person person)
    {
        var p = main.PlayerNode;
        if (p.Downed || p.GlobalPosition.DistanceTo(person.GlobalPosition) >= 20 || p.Stats.Health >= p.Stats.MaxHealth * 0.9) return;
        person.Face(p.GlobalPosition);
        person.Figure.Cast();
        p.Stats.Heal(p.Stats.MaxHealth * TownDefence.Poultice);
        Effects.Rise(p, DamageKind.Sun, 0.8f);
        _poultices++;
        if (_rng.Chance(0.3)) main.HudNode.Log($"{person.Npc.Name} patches you up.");
    }
}
