using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// A hero's hall keeps its own ground (see <see cref="HallDefence"/>). Some of its people stand about the yard ready
/// to fight, each hall in its own way: a monastery's disciples with fists and staves, a spire's apprentices with fire
/// from their hands, a fight club's brawlers, a thieves' guild's knives, a lodge's bows. Anything that comes onto its
/// grounds, or comes after its founder or one of its guild near it, they go at; a fallen one is replaced in a while.
/// Its founder or its guild can ask its keeper for one of them to come along and fight at their side for a while.
/// The founder's own people posted on watch there (see WatchLife) stand either side of its gate under their own names
/// and fight with them. The hall keeps who they are (<see cref="Hall.Watch"/>), so every other player sees them there
/// too, founder on or not; and another player who comes onto its grounds ready for a fight (B), or with a feud on with
/// its founder, has them to fight: they go for that player, in that player's own game, till the fight's put away.
/// </summary>
public partial class Main
{
    /// <summary>A hall drawn near the hero, and those of its people who fight.</summary>
    sealed class Keep
    {
        public required Hall Hall;
        public required Vector3 Centre;
        public required float Yard;
        public readonly List<Enemy?> Fighters = [];
        public readonly List<Vector3> Posts = [];
        public readonly List<double> Refill = [];
        /// <summary>The founder's own people on watch here: who, where they stand, their body while they're up, and when one who's fallen is back.</summary>
        public readonly List<Sentry> Sentries = [];
        public bool Alarm;
    }

    /// <summary>One of the hero's company on watch at one of their halls.</summary>
    sealed class Sentry
    {
        public required string Bond;
        public int Slot;
        public Vector3 Post;
        public Enemy? Body;
        public double Back;
        public string Name = "";
    }

    /// <summary>The halls whose watch has turned on this hero, for coming at them armed.</summary>
    readonly HashSet<string> _watchRoused = [];

    readonly Dictionary<string, Keep> _keeps = [];
    /// <summary>A hall's fighter gone along with the hero, and till when.</summary>
    readonly List<(Enemy Body, string Hall, double Until)> _escorts = [];
    /// <summary>When each hall last sent someone along with the hero.</summary>
    readonly Dictionary<string, double> _escortSent = [];

    /// <summary>A hall's compound has just been drawn: its fighters to their places in the yard (those already out with the hero stay with them).</summary>
    void Garrison(Hall h, Vector3 centre, float yard)
    {
        if (_keeps.Remove(h.Key, out var old)) Disband(old);
        var keep = new Keep { Hall = h, Centre = centre, Yard = yard };
        var n = HallDefence.Fighters(h);
        for (var i = 0; i < n; i++)
        {
            var a = Mathf.Atan2(-centre.Z, -centre.X) + 0.9f + i * Mathf.Tau / Math.Max(3, n);
            var at = centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (h.Kind == HallKind.FightClub ? 8 : yard * 0.4f);
            keep.Posts.Add(at with { Y = City.FloorAt(at) });
            keep.Fighters.Add(null);
            keep.Refill.Add(0);
        }
        _keeps[h.Key] = keep;
        Muster(keep);
    }

    /// <summary>A hall out of sight: its fighters go in (bar any out with the hero).</summary>
    void Disband(Keep keep)
    {
        foreach (var f in keep.Fighters.OfType<Enemy>().Where(f => IsInstanceValid(f) && f.Leader is null)) f.QueueFree();
        keep.Fighters.Clear();
        foreach (var s in keep.Sentries) if (s.Body is { } b && IsInstanceValid(b)) b.QueueFree();
        keep.Sentries.Clear();
    }

    /// <summary>
    /// The hero's own people posted on watch at a hall: each to a place by its gate, up and armed while the hall's
    /// drawn. One brought back (or the hall no longer theirs) goes in; one who falls is on their feet again in a while,
    /// like the hall's own.
    /// </summary>
    void PostSentries(Keep keep)
    {
        var h = keep.Hall;
        var place = Watch.HallPlace(h);
        var mine = h.Owner == _player.Company;
        // The founder's game goes by its own company (it knows them best); everyone else's by what the hall keeps.
        var posted = mine
            ? _bonds.Where(b => b.Posted == place).Take(Watch.MostAtHall).Select(b => (Id: b.Id, b.Name, b.Level)).ToList()
            : h.Watch.Select(Halls.WatcherOf).OfType<(string Name, int Level)>().Take(Watch.MostAtHall).Select(w => (Id: $"watch|{w.Name}", w.Name, w.Level)).ToList();
        foreach (var s in keep.Sentries.Where(s => posted.All(b => b.Id != s.Bond)).ToList())
        {
            if (s.Body is { } gone && IsInstanceValid(gone)) gone.QueueFree();
            keep.Sentries.Remove(s);
        }
        var gate = Mathf.Atan2(-keep.Centre.Z, -keep.Centre.X); // the side facing home, where the fence stands open
        var style = HallDefence.Fighter(h.Kind);
        foreach (var b in posted)
        {
            var s = keep.Sentries.FirstOrDefault(x => x.Bond == b.Id);
            if (s is null)
            {
                // Either side of the gate, just inside the fence: the first two nearest it, the next two a pace further round.
                var slot = Enumerable.Range(0, Watch.MostAtHall).First(n => keep.Sentries.All(x => x.Slot != n));
                keep.Sentries.Add(s = new Sentry { Bond = b.Id, Slot = slot, Post = SentryPost(keep, gate, slot) });
            }
            s.Name = b.Name;
            if (s.Body is { } body && IsInstanceValid(body) && body.State != EnemyState.Dead) continue;
            if (s.Body is not null) // down: not dead (the watch is safe work), but out of it for a while
            {
                s.Body = null;
                s.Back = _campClock + HallDefence.Replace;
                _hud.Log(mine ? $"{b.Name} is down at {h.Name}, and will be back on the gate in a couple of minutes." : $"{b.Name}, on watch at {h.Name}, is down.");
                continue;
            }
            if (s.Back > _campClock) continue;
            var e = Enemy.Create(Bestiary.Get(style.Kind), s.Post with { Y = s.Post.Y + 0.4f }, HallDefence.WatchDanger(b.Level), look: "guard");
            e.Allied = !_watchRoused.Contains(h.Key);
            e.OnHallWatch = true;
            e.Roam = 3;
            e.Stats.Name = mine ? $"{b.Name}, on watch" : $"{b.Name}, on watch for {h.Hero}";
            AddEnemy(e);
            e.RefreshPlate();
            s.Body = e;
        }
        if (!mine) RouseWatch(keep);
    }

    /// <summary>
    /// Someone else's hall, and its founder's people on watch at it. A hero who comes onto its grounds ready to fight
    /// other players (B), or with a feud on with its founder, is who they're there for: they go at that hero, and keep
    /// at it till the hero's put the fight away or is well off the grounds. Nobody who walks in peaceably is touched.
    /// </summary>
    void RouseWatch(Keep keep)
    {
        var h = keep.Hall;
        var bodies = keep.Sentries.Select(s => s.Body).OfType<Enemy>().Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead).ToList();
        var away = Flat(_player.GlobalPosition, keep.Centre);
        var roused = _watchRoused.Contains(h.Key);
        var armed = HallDefence.WatchTurnsOn(h, _player.Company, FightingHero(h.Owner), away, keep.Yard, roused);
        if (armed && !_player.Downed && bodies.Count > 0)
        {
            if (_watchRoused.Add(h.Key))
            {
                var first = keep.Sentries.FirstOrDefault(s => s.Body is { } b && bodies.Contains(b))?.Name ?? "The watch";
                Sound.Ui("error", -6);
                _hud.Toast($"{first}, on watch for {h.Hero}, comes at you: you're on {h.Name}'s grounds ready for a fight. Put it away (hold B) or get clear, and they'll leave you be.", 8);
                _hud.Log($"{h.Name}'s watch turned on you.");
            }
            foreach (var e in bodies)
            {
                if (e.Allied) { e.Allied = false; e.RefreshPlate(); }
                if (e.Foe3D != _player) e.Provoke(_player);
            }
            return;
        }
        if (!roused) return;
        _watchRoused.Remove(h.Key);
        foreach (var e in bodies)
        {
            e.LoseTrack(1);
            e.Allied = true;
            e.StandDown();
            e.RefreshPlate();
        }
        if (bodies.Count > 0) _hud.Log($"{h.Name}'s watch lets you be.");
    }

    Vector3 SentryPost(Keep keep, float gate, int n)
    {
        var a = gate + (n % 2 == 0 ? 1 : -1) * (0.2f + 0.16f * (n / 2));
        var at = keep.Centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Mathf.Max(6, keep.Yard - 2.5f);
        return at with { Y = City.FloorAt(at) };
    }

    /// <summary>Its fighters to their places: a fallen one's place filled again in a while.</summary>
    void Muster(Keep keep)
    {
        var h = keep.Hall;
        var style = HallDefence.Fighter(h.Kind);
        for (var i = 0; i < keep.Fighters.Count; i++)
        {
            var f = keep.Fighters[i];
            if (f is not null && IsInstanceValid(f) && f.State != EnemyState.Dead) continue;
            if (f is not null) { keep.Fighters[i] = null; keep.Refill[i] = _campClock + HallDefence.Replace; continue; }
            if (keep.Refill[i] > _campClock) continue;
            var at = keep.Posts[i];
            var e = Enemy.Create(Bestiary.Get(style.Kind), at with { Y = at.Y + 0.4f }, HallDefence.Danger(h, _player.Hero.Level), look: style.Look);
            e.Allied = true;
            e.Roam = 4;
            e.Stats.Name = $"{style.Title} of {h.Name}";
            AddEnemy(e);
            e.RefreshPlate();
            keep.Fighters[i] = e;
        }
    }

    /// <summary>Every hall near the hero, a couple of times a second: its fighters at their places, and at whatever's come onto its grounds.</summary>
    void KeepHalls()
    {
        foreach (var key in _keeps.Keys.ToList())
        {
            var keep = _keeps[key];
            if (!_hallFronts.ContainsKey(key) || !_city.Halls.TryGetValue(key, out var h)) { Disband(keep); _keeps.Remove(key); continue; }
            keep.Hall = h;
            Muster(keep);
            PostSentries(keep);
            Guard(keep);
        }
        foreach (var (body, key, until) in _escorts.ToList())
        {
            if (!IsInstanceValid(body) || body.State == EnemyState.Dead) { _escorts.Remove((body, key, until)); continue; }
            if (_campClock < until) continue;
            _escorts.Remove((body, key, until));
            body.Leader = null;
            body.StandDown();
            body.RefreshPlate();
            if (_keeps.TryGetValue(key, out var home) && home.Fighters.IndexOf(body) is var slot and >= 0 && Flat(body.GlobalPosition, home.Centre) < HallsDrawnWithin)
            {
                body.Wander(home.Posts[slot]); // back to the hall, on foot
                _hud.Log($"{body.Stats.Name} heads back to the hall.");
            }
            else
            {
                _hud.Log($"{body.Stats.Name} heads back to {home?.Hall.Name ?? "the hall"}.");
                body.QueueFree();
            }
        }
    }

    /// <summary>Anything on its grounds, or after one of its own near it: its fighters go at it. Once it's over, back to their places.</summary>
    void Guard(Keep keep)
    {
        var h = keep.Hall;
        var reach = keep.Yard + (float)HallDefence.Range;
        var ours = HallDefence.OneOfUs(h, _player.Company) && Flat(_player.GlobalPosition, keep.Centre) < keep.Yard + HallDefence.BesideRange;
        var threats = GetTree().GetNodesInGroup("enemies").OfType<Enemy>()
            .Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead && !e.Friendly && !e.Sparring && !e.OnHallWatch && !e.Kind.Timid && e.Bond is null && e.Hero is null && e.Owner is null
                        && (Flat(e.GlobalPosition, keep.Centre) < reach || ours && e.FightingCompany && e.Foe3D == _player && Flat(e.GlobalPosition, keep.Centre) < keep.Yard + HallDefence.BesideRange + 15))
            .ToList();
        var fighters = keep.Fighters.OfType<Enemy>().Concat(keep.Sentries.Select(s => s.Body).OfType<Enemy>()).Where(f => IsInstanceValid(f) && f.State != EnemyState.Dead && f.Leader is null && f.Allied).ToList();
        if (threats.Count == 0)
        {
            keep.Alarm = false;
            foreach (var f in fighters.Where(f => f.Rival is { } r && (!IsInstanceValid(r) || r.State == EnemyState.Dead || Flat(r.GlobalPosition, keep.Centre) > reach * 1.6f)))
                f.StandDown(); // not chased off over the hills
            return;
        }
        if (fighters.Count == 0) return;
        if (!keep.Alarm)
        {
            keep.Alarm = true;
            var style = HallDefence.Fighter(h.Kind);
            var line = $"{threats[0].Stats.Name} has come onto {h.Name}'s grounds! Its {h.Plan.Members} turn out {style.How}.";
            if (Flat(_player.GlobalPosition, keep.Centre) < HallsDrawnWithin * 0.5f) _hud.Toast(line, 6);
            else _hud.Log(line);
        }
        foreach (var f in fighters.Where(f => f.Rival is not { } r || !IsInstanceValid(r) || r.State == EnemyState.Dead || !threats.Contains(r)))
            f.Distract(threats.MinBy(t => t.GlobalPosition.DistanceTo(f.GlobalPosition))!);
    }

    /// <summary>What a hall's keeper offers one of its own about its fighters: one of them to come along.</summary>
    IEnumerable<(string, Action)> KeepTalk(Person person, Hall h)
    {
        if (h.Kind == HallKind.Colony || !HallDefence.OneOfUs(h, _player.Company) || !_keeps.TryGetValue(h.Key, out var keep)) yield break;
        var style = HallDefence.Fighter(h.Kind);
        var standing = keep.Fighters.Count(f => f is not null && IsInstanceValid(f) && f.State != EnemyState.Dead && f.Leader is null);
        if (standing == 0) yield break;
        yield return ($"Send one of the {h.Plan.Members} with me (a {style.Title.ToLowerInvariant()}, for {HallDefence.EscortSeconds / 60:0} minutes)", () => Escort(person, keep));
    }

    /// <summary>One of a hall's fighters goes along with the hero for a while, and fights at their side.</summary>
    void Escort(Person person, Keep keep)
    {
        var h = keep.Hall;
        var standing = keep.Fighters.OfType<Enemy>().Where(f => IsInstanceValid(f) && f.State != EnemyState.Dead && f.Leader is null).ToList();
        if (!HallDefence.MayEscort(h, _player.Company, standing.Count, _campClock, _escortSent.GetValueOrDefault(h.Key, double.NegativeInfinity)))
        {
            Sound.Ui("error");
            Say(person, standing.Count < 2 ? $"There's only the one of us to keep the place. Take on more {h.Plan.Members} first." : "We've just sent someone out. Give it a few minutes.");
            return;
        }
        var f = standing.MinBy(x => x.GlobalPosition.DistanceTo(_player.GlobalPosition))!;
        f.StandDown();
        f.Leader = _player;
        f.RefreshPlate();
        _escorts.Add((f, h.Key, _campClock + HallDefence.EscortSeconds));
        _escortSent[h.Key] = _campClock;
        Sound.Ui("quest", -6);
        Say(person, $"{f.Stats.Name} will go with you, and fight at your side, for the next {HallDefence.EscortSeconds / 60:0} minutes. Then back here: we've a hall to keep.");
    }

    /// <summary>For the self-test: a hall's fighters at their places, and those gone along with the hero.</summary>
    public IReadOnlyList<Enemy> HallFightersForTest(Hall h) => _keeps.TryGetValue(h.Key, out var k) ? [.. k.Fighters.OfType<Enemy>().Where(IsInstanceValid)] : [];
    public IReadOnlyList<Enemy> HallWatchForTest(Hall h) => _keeps.TryGetValue(h.Key, out var k) ? [.. k.Sentries.Select(s => s.Body).OfType<Enemy>().Where(IsInstanceValid)] : [];
    public bool WatchRousedForTest(Hall h) => _watchRoused.Contains(h.Key);
    public void DrawOnHeroesForTest(bool drawn) { _drawn = drawn; _hud.FightReady(drawn); }
    public Enemy? HallSentryForTest(Hall h, Bond b) => _keeps.TryGetValue(h.Key, out var k) && k.Sentries.FirstOrDefault(s => s.Bond == b.Id)?.Body is { } e && IsInstanceValid(e) ? e : null;
    public IReadOnlyList<Enemy> HallEscortsForTest => [.. _escorts.Select(e => e.Body).Where(IsInstanceValid)];
    public void KeepHallsForTest() { _campClock += 0.5; KeepHalls(); }
    public void EscortHomeForTest() { for (var i = 0; i < _escorts.Count; i++) _escorts[i] = (_escorts[i].Body, _escorts[i].Hall, 0); KeepHalls(); }
}
