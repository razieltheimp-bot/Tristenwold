using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Deviant;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// A colony looks after itself (see <see cref="ColonyDefence"/>). Its settlers go about their work in the yard; when
/// something hostile comes in, they put their tools down and go at it, and the more of them there are the harder it
/// goes for whatever came. Once the colony has its barracks it can hire town guards, who stand their posts round the
/// yard and do the fighting: the woodcutters and quarrymen among the settlers go in beside them, and the rest get in
/// out of the way, into the nearest door away from it, till it's over (all of them take up arms again if every guard
/// is down). A fallen guard's post is filled again once the barracks has trained someone up. Once the colony has its
/// stone wall, its guards are the harder to beat for it, the more so with the wall at their backs (see
/// <see cref="ColonyDefence.GuardEdge"/>); the wall does nothing for the settlers or the hero.
/// </summary>
public partial class Main
{
    /// <summary>A colony drawn near the hero: its heart, its fence, and its settlers in the yard.</summary>
    sealed class Camp
    {
        public required Hall Hall;
        public required Vector3 Centre;
        public required float Yard;
        public readonly List<Body> Settlers = [];
        public readonly List<Enemy?> Guards = [];
        public readonly List<double> Refill = [];
        public readonly Dictionary<Body, double> Ready = [];
        /// <summary>Settlers who've got out of the way, and where they were standing before.</summary>
        public readonly Dictionary<Body, Vector3> Sheltering = [];
        /// <summary>The guards as they were before the wall, so its edge is given once and taken back if it's gone.</summary>
        public readonly Dictionary<Enemy, (double Health, double Damage, double Armor)> Plain = [];
        public bool Alarm;
    }

    readonly Dictionary<string, Camp> _camps = [];
    double _campTick, _campClock;

    /// <summary>A colony's compound has just been drawn: keep hold of it for its defence.</summary>
    void Encamp(Hall h, Vector3 centre, float yard, IEnumerable<Body> settlers)
    {
        if (_camps.Remove(h.Key, out var old)) Decamp(old);
        var camp = new Camp { Hall = h, Centre = centre, Yard = yard };
        camp.Settlers.AddRange(settlers);
        _camps[h.Key] = camp;
    }

    /// <summary>A colony out of sight: its guards go off duty with it.</summary>
    void Decamp(Camp camp)
    {
        foreach (var g in camp.Guards.OfType<Enemy>().Where(IsInstanceValid)) g.QueueFree();
        camp.Guards.Clear();
        camp.Refill.Clear();
    }

    void TendColonies(double delta)
    {
        _campClock += delta;
        if ((_campTick -= delta) > 0) return;
        _campTick = 0.5;
        KeepHalls(); // the other halls keep their own ground (see HallKeep)
        KeepSleepers(); // and a sleeping hero's company keeps theirs (see SleepGuards)
        foreach (var key in _camps.Keys.ToList())
        {
            var camp = _camps[key];
            if (!_hallFronts.ContainsKey(key) || !_city.Halls.ContainsKey(key)) { Decamp(camp); _camps.Remove(key); continue; }
            camp.Hall = _city.Halls[key];
            camp.Settlers.RemoveAll(b => !IsInstanceValid(b));
            Post(camp);
            Wall(camp);
            Defend(camp);
        }
    }

    /// <summary>Guards to the colony's posts, as many as it has hired; a fallen one's post filled when the barracks has someone.</summary>
    void Post(Camp camp)
    {
        var h = camp.Hall;
        var barracks = _city.GrownOf(h.Town) >= Settling.Barracks;
        var want = barracks ? h.Guards : 0;
        while (camp.Guards.Count > want)
        {
            if (camp.Guards[^1] is { } extra && IsInstanceValid(extra)) extra.QueueFree();
            camp.Guards.RemoveAt(camp.Guards.Count - 1);
            camp.Refill.RemoveAt(camp.Refill.Count - 1);
        }
        while (camp.Guards.Count < want) { camp.Guards.Add(null); camp.Refill.Add(0); }
        for (var i = 0; i < camp.Guards.Count; i++)
        {
            var g = camp.Guards[i];
            if (g is not null && IsInstanceValid(g) && g.State != EnemyState.Dead) continue;
            if (g is not null) // fallen: the barracks trains another
            {
                camp.Guards[i] = null;
                camp.Refill[i] = _campClock + ColonyDefence.Replace;
                _hud.Log($"A guard has fallen at {h.Name}. The barracks will have someone at the post again before long.");
                continue;
            }
            if (camp.Refill[i] > _campClock) continue;
            camp.Guards[i] = PostGuard(camp, i);
        }
    }

    /// <summary>
    /// The colony's stone wall, for its own guards: sounder kit and practice on the wall-walk once it's up, and the wall
    /// at their backs while they're inside it.
    /// </summary>
    void Wall(Camp camp)
    {
        var walled = _city.GrownOf(camp.Hall.Town) >= Settling.Walls;
        foreach (var g in camp.Guards.OfType<Enemy>().Where(g => IsInstanceValid(g) && g.State != EnemyState.Dead))
        {
            if (!camp.Plain.TryGetValue(g, out var plain)) camp.Plain[g] = plain = (g.Stats.MaxHealth, g.Kind.Damage * g.Stats.DamageMult, g.Stats.Armor);
            var inside = Flat(g.GlobalPosition, camp.Centre) < camp.Yard + 1.5f;
            var (health, damage, armor) = ColonyDefence.GuardEdge(walled, inside);
            var hale = g.Stats.Health / Math.Max(1, g.Stats.MaxHealth);
            if (Math.Abs(g.Stats.MaxHealth - plain.Health * health) > 0.5)
            {
                g.Tune(plain.Health * health, plain.Damage * damage);
                g.Stats.Lose(g.Stats.MaxHealth * (1 - hale)); // as hurt as they were
                g.RefreshPlate();
            }
            g.Stats.Armor = plain.Armor + armor;
        }
        foreach (var gone in camp.Plain.Keys.Where(g => !IsInstanceValid(g) || !camp.Guards.Contains(g)).ToList()) camp.Plain.Remove(gone);
    }

    Enemy PostGuard(Camp camp, int i)
    {
        var h = camp.Hall;
        var gate = Mathf.Atan2(-camp.Centre.Z, -camp.Centre.X);
        // Two at the gate, the rest spaced round the inside of the fence.
        var a = i < 2 ? gate + (i == 0 ? -0.22f : 0.22f) : gate + Mathf.Pi + (i - 2) * 1.1f - 1.6f;
        var at = camp.Centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (camp.Yard - 2.5f);
        var g = Enemy.Create(Bestiary.Get("watchman"), at with { Y = City.FloorAt(at) + 0.4f }, look: GuardLook(h.Town));
        ArmGuard(g, h.Town);
        g.Allied = true; // not the Watch: that only goes after outlaws in Tristinwold's streets, and these go after anything that comes in
        g.Roam = 6;
        g.Stats.Name = $"Guard of {h.Name}";
        AddEnemy(g);
        g.RefreshPlate();
        return g;
    }

    /// <summary>
    /// Anything hostile in or near the yard: the guards go at it, or (with none standing, or no barracks yet) the
    /// settlers do. With guards up, the settlers who fight go in beside them, and the rest get out of the way.
    /// </summary>
    void Defend(Camp camp)
    {
        var reach = camp.Yard + (float)ColonyDefence.Range;
        var threats = GetTree().GetNodesInGroup("enemies").OfType<Enemy>()
            .Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead && !e.Friendly && !e.OnHallWatch && !e.Kind.Timid && e.Bond is null && e.Hero is null
                        && new Vector2(e.GlobalPosition.X - camp.Centre.X, e.GlobalPosition.Z - camp.Centre.Z).Length() < reach)
            .ToList();
        if (threats.Count == 0) { camp.Alarm = false; ComeOut(camp); return; }
        var guards = camp.Guards.OfType<Enemy>().Where(g => IsInstanceValid(g) && g.State != EnemyState.Dead).ToList();
        var barracks = _city.GrownOf(camp.Hall.Town) >= Settling.Barracks;
        var settlersFight = ColonyDefence.SettlersFight(barracks, guards.Count);
        if (!camp.Alarm)
        {
            camp.Alarm = true;
            _hud.Toast(settlersFight
                ? $"{threats[0].Stats.Name} has come into {camp.Hall.Name}! Your settlers drop their tools and take up arms."
                : $"{threats[0].Stats.Name} has come into {camp.Hall.Name}! The town guard turns out, the woodcutters with them, and the rest get indoors.", 7);
        }
        foreach (var g in guards.Where(g => g.Rival is not { } r || !IsInstanceValid(r) || r.State == EnemyState.Dead || !threats.Contains(r)))
            g.Distract(threats.MinBy(t => t.GlobalPosition.DistanceTo(g.GlobalPosition))!);
        for (var i = 0; i < camp.Settlers.Count; i++)
        {
            var body = camp.Settlers[i];
            if (!ColonyDefence.SettlersFight(barracks, guards.Count, ColonyDefence.SettlerRole(i))) { Shelter(camp, body, threats); continue; }
            if (camp.Sheltering.ContainsKey(body)) { body.Visible = true; camp.Sheltering.Remove(body); } // every guard down: out again, and into it
            if (camp.Ready.GetValueOrDefault(body) > _campClock) continue;
            var threat = threats.MinBy(t => Flat(t.GlobalPosition, body.GlobalPosition))!;
            var apart = Flat(threat.GlobalPosition, body.GlobalPosition);
            if (apart > reach) continue;
            camp.Ready[body] = _campClock + ColonyDefence.Every * (0.8 + 0.4 * GD.Randf());
            Settle(body, threat, apart);
        }
    }

    /// <summary>One settler's go at it: up close with a tool if it's near enough to reach (they close on it), or whatever's to hand, thrown.</summary>
    void Settle(Body body, Enemy threat, float apart)
    {
        var to = threat.GlobalPosition - body.GlobalPosition;
        to.Y = 0;
        if (apart > ColonyDefence.Reach && apart < ColonyDefence.Reach * 4) // close the gap
        {
            var step = body.GlobalPosition + to.Normalized() * Mathf.Min(apart - (float)ColonyDefence.Reach + 0.5f, 2.5f);
            body.GlobalPosition = step with { Y = City.FloorAt(step) };
            apart = Flat(threat.GlobalPosition, body.GlobalPosition);
        }
        body.Rotation = new Vector3(0, Mathf.Atan2(to.X, to.Z), 0);
        var close = apart <= ColonyDefence.Reach + 0.5f;
        if (close) body.Attack();
        else
        {
            body.Cast();
            Effects.Bolt(this, body.GlobalPosition + Vector3.Up * 1.5f, threat.GlobalPosition + Vector3.Up * 1.2f, DamageKind.Physical, 0.06f);
        }
        threat.Pelted(ColonyDefence.Blow(close, threat.Named), finish: !threat.Named);
        if (threat.State == EnemyState.Dead) _hud.Log($"Your settlers have seen off the {threat.Kind.Name.ToLowerInvariant()}.");
    }

    /// <summary>A settler gets out of the way: at a run to the door of one of the colony's buildings away from it, and in.</summary>
    void Shelter(Camp camp, Body body, List<Enemy> threats)
    {
        if (camp.Sheltering.ContainsKey(body)) return;
        camp.Sheltering[body] = body.GlobalPosition;
        var here = body.GlobalPosition;
        var threat = threats.MinBy(t => Flat(t.GlobalPosition, here))!.GlobalPosition;
        var door = Buildings.DoorsWithin(camp.Centre, camp.Yard + 2).Where(d => Flat(d, threat) > 8)
            .OrderBy(d => Flat(d, here) - 0.5f * Flat(d, threat)).Cast<Vector3?>().FirstOrDefault();
        var away = (here - threat) with { Y = 0 };
        var refuge = door ?? camp.Centre + (away.LengthSquared() > 0.01f ? away.Normalized() : Vector3.Forward) * camp.Yard * 0.6f;
        refuge.Y = City.FloorAt(refuge);
        body.Rotation = new Vector3(0, Mathf.Atan2(refuge.X - here.X, refuge.Z - here.Z), 0);
        body.Move(Person.RunSpeed, true, false);
        var run = body.CreateTween();
        run.TweenProperty(body, "global_position", refuge, Math.Max(0.2, Flat(refuge, here) / Person.RunSpeed));
        run.TweenCallback(Callable.From(() =>
        {
            if (!IsInstanceValid(body)) return;
            body.Move(0, true, false);
            if (door is not null && camp.Sheltering.ContainsKey(body)) body.Visible = false; // in, and the door shut
        }));
    }

    /// <summary>It's over: the settlers who got out of the way come back out, and back to where they were.</summary>
    static void ComeOut(Camp camp)
    {
        foreach (var (body, was) in camp.Sheltering.ToList())
        {
            camp.Sheltering.Remove(body);
            if (!IsInstanceValid(body)) continue;
            body.Visible = true;
            body.Rotation = new Vector3(0, Mathf.Atan2(was.X - body.GlobalPosition.X, was.Z - body.GlobalPosition.Z), 0);
            body.Move(1.4f, true, false);
            var back = body.CreateTween();
            back.TweenProperty(body, "global_position", was, Math.Max(0.2, Flat(was, body.GlobalPosition) / 1.4f));
            back.TweenCallback(Callable.From(() => { if (IsInstanceValid(body)) body.Move(0, true, false); }));
        }
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    /// <summary>For the self-test: the colony's guards on duty, and its settlers.</summary>
    public IReadOnlyList<Enemy> ColonyGuardsForTest(Hall h) => _camps.TryGetValue(h.Key, out var c) ? [.. c.Guards.OfType<Enemy>().Where(IsInstanceValid)] : [];
    public int ColonySettlersForTest(Hall h) => _camps.TryGetValue(h.Key, out var c) ? c.Settlers.Count : 0;
    /// <summary>For the self-test: how many of a colony's settlers have got out of the way, and how many of those are in behind a door.</summary>
    public (int Sheltering, int Indoors) ColonyShelteringForTest(Hall h) => _camps.TryGetValue(h.Key, out var c) ? (c.Sheltering.Count, c.Sheltering.Keys.Count(b => IsInstanceValid(b) && !b.Visible)) : (0, 0);
    public void TendColoniesForTest() { _campTick = 0; TendColonies(0.5); }
}
