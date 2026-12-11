using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.Shared;

namespace Tristinwold.Game;

public partial class Enemy
{
    /// <summary>
    /// Another hero's foe, drawn here (see <see cref="Wire.FoesFeature"/>): whose game moves it, and its name there. It has
    /// no mind of its own in this game, goes where that game says it is, and takes no harm here: every blow landed on it
    /// is sent to the game that moves it (<see cref="FoeStruck"/>).
    /// </summary>
    public (string Owner, string Id)? Puppet { get; private set; }

    /// <summary>A blow landed on another hero's foe: how much, of what, and whether it was a critical.</summary>
    public static event Action<Enemy, double, DamageKind, AttackKind, bool>? FoeStruck;

    void StruckAsPuppet(double damage, DamageKind kind, AttackKind attack, bool crit)
    {
        if (State == EnemyState.Dead) return;
        FoeStruck?.Invoke(this, damage, kind, attack, crit);
        Figure.Hurt();
    }

    /// <summary>A body for another hero's foe: the creature as their game named it, as big, called the same, as hurt. Null for a kind this game doesn't know.</summary>
    public static Enemy? ForFoe(string owner, Foe f)
    {
        if (!Bestiary.All.Any(k => k.Id == f.Kind)) return null;
        var kind = Bestiary.Get(f.Kind);
        var e = Create(kind, new Vector3(f.X, f.Y, f.Z), look: f.Look.Length > 0 && f.Look != kind.Id ? f.Look : null);
        e.Puppet = (owner, f.Id);
        if (f.Size > 0.05f && Math.Abs(e.Figure.Scale.X - f.Size) > 0.01f) e.Figure.Scale = Vector3.One * f.Size;
        e.TakeWord(f);
        return e;
    }

    /// <summary>Put out of sight and out of mind (this game's own copy of a creature another hero's game is fighting), or brought back.</summary>
    public void PutAway(bool away)
    {
        (Visible, Plate.Visible) = (!away, !away);
        ProcessMode = away ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
    }

    /// <summary>What its own game last said of it: its name and what it has left.</summary>
    public void TakeWord(Foe f)
    {
        if (f.Name.Length > 0 && Stats.Name != f.Name) Stats.Name = f.Name;
        if (Math.Abs(Stats.MaxHealth - f.MaxHealth) > 0.5) { Stats.SetPools(f.MaxHealth, Stats.MaxMana, Stats.MaxStamina); Stats.Heal(f.MaxHealth); }
        var gap = Stats.Health - Math.Min(f.Health, Stats.MaxHealth);
        if (gap > 0.01) Stats.Lose(gap); else if (gap < -0.01) Stats.Heal(-gap);
        RefreshPlate();
    }
}

/// <summary>
/// The same fight for every hero who can see it (see <see cref="Wire.FoesFeature"/>). Each game still moves the creatures
/// that are after its own hero, but now says where they are along with where the hero is, and every game near enough
/// draws them there: the wolves on Blain are on Blain in Chadan's game too, and Chadan can wade in. A blow landed on
/// another hero's foe goes to the game that moves it, which takes it off the creature for everyone. A creature this game
/// has its own copy of (one of the wild's herds, a roaming deviant) is put away while another hero's game is fighting it,
/// and brought back where the fight left it. Against an older server every game's fights are its own to see, as before.
/// What's not shared yet: whom a creature goes for. It stays after the hero whose game moves it.
/// </summary>
public partial class Main
{
    bool _serverFoes;

    /// <summary>How near the hero a creature fighting them must be to be told of, and how near this hero another's foe must be to be drawn.</summary>
    const float FoeToldRange = 140, FoeDrawnRange = 360;
    /// <summary>How long another hero's word on their foes holds without another, and how long one that fell lies there.</summary>
    const double FoeWordHolds = 12, FoeLies = 4;

    sealed class FoePuppet
    {
        public required Enemy Body;
        public Vector3 Target;
        public float Yaw, Speed;
        public int Beat = -1;
        public double StruckAt = double.MinValue, DeadAt = double.MinValue;
        /// <summary>This game's own copy of the same creature, put away while this one is fought.</summary>
        public Enemy? Away;
        public uint AwayLayer, AwayMask;
    }

    readonly Dictionary<(string Owner, string Id), FoePuppet> _foePuppets = [];
    readonly Dictionary<string, double> _foesHeard = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>The foes this game told of last, so one that falls is told once more as fallen.</summary>
    readonly Dictionary<long, Foe> _foesTold = [];

    public bool SharesFoes => _serverFoes && _client is { Status: ClientStatus.Connected };

    /// <summary>A creature this game moves that's in a fight, and so worth telling the heroes near of: not a friend, a companion, a stand-in or another hero's foe.</summary>
    static bool ToldFoe(Enemy e) => IsInstanceValid(e) && e.Puppet is null && e.Hero is null && e.Bond is null && !e.Friendly && !e.Kin && !e.Sparring && !e.HeroesRival && !e.Yielded
        && e.LookId.Length > 0 && e.Figure.Visible;

    static string? FoeKey(Enemy e) => e.DeviantId is { } d ? $"dev:{d}" : e.SharedKey;

    static Foe FoeOf(Enemy e, bool dead)
    {
        var (p, v) = (e.GlobalPosition, e.Velocity);
        return new Foe(e.Id.ToString(), e.Kind.Id, e.LookId, e.Stats.Name, e.Figure.Scale.X, p.X, p.Y, p.Z, e.Figure.GlobalRotation.Y, new Vector2(v.X, v.Z).Length(),
            dead ? 0 : e.Stats.Health, Math.Max(1, e.Stats.MaxHealth), e.Figure.Recent, e.Figure.Beat, dead, FoeKey(e));
    }

    /// <summary>The creatures fighting this hero and their company, nearest first, and any that just fell (told once more, as fallen).</summary>
    List<Foe>? FoesNow()
    {
        if (!SharesFoes) { _foesTold.Clear(); return null; }
        var at = _player.GlobalPosition;
        var live = Enemies().Where(e => ToldFoe(e) && e.State == EnemyState.Fighting && e.GlobalPosition.DistanceTo(at) < FoeToldRange)
            .OrderBy(e => e.GlobalPosition.DistanceTo(at)).Take(ServerCore.MostFoes).ToList();
        var list = live.Select(e => FoeOf(e, false)).ToList();
        var ids = live.Select(e => e.Id).ToHashSet();
        foreach (var (id, was) in _foesTold.Where(kv => !ids.Contains(kv.Key)).ToList())
            if (!was.Dead && list.Count < ServerCore.MostFoes && FindEnemy(id) is { State: EnemyState.Dead } fell) list.Add(FoeOf(fell, true));
        _foesTold.Clear();
        foreach (var f in list) _foesTold[long.Parse(f.Id)] = f;
        return list.Count == 0 ? null : list;
    }

    /// <summary>The foes as told, near enough: a step, a blow or a wound is news, a twitch isn't.</summary>
    static string FoesKey(IReadOnlyList<Foe>? foes) => foes is null ? "" :
        string.Join(";", foes.Select(f => $"{f.Id}|{f.X:0.0}|{f.Z:0.0}|{f.Y:0.0}|{f.Yaw:0.0}|{f.Health:0}|{f.Beat}|{f.Dead}"));

    void SetUpSharedFoes() => Enemy.FoeStruck += StrikeFoe;
    void TearDownSharedFoes() => Enemy.FoeStruck -= StrikeFoe;

    /// <summary>This hero (or one of their company, or a guard) struck another hero's foe: the blow goes to the game that moves it.</summary>
    void StrikeFoe(Enemy puppet, double damage, DamageKind kind, AttackKind attack, bool crit)
    {
        if (puppet.Puppet is not { } whose || !IsInstanceValid(puppet) || !SharesFoes) return;
        if (_foePuppets.TryGetValue(whose, out var p)) p.StruckAt = _clock;
        _client?.Send(new StrikeFoe(whose.Owner, whose.Id, damage, kind, attack, crit));
    }

    /// <summary>Another hero struck one of the creatures this game moves: it takes the blow here, as if this hero's company had landed it.</summary>
    void FoeStruckHere(FoeStruck h)
    {
        if (!long.TryParse(h.Id, out var id) || FindEnemy(id) is not { } e || !ToldFoe(e) || e.State == EnemyState.Dead || !double.IsFinite(h.Damage) || h.Damage <= 0) return;
        e.TakeHit(Math.Min(h.Damage, ServerCore.MostBlow), h.Kind, h.Attack, h.Crit, _player);
    }

    /// <summary>Another hero's word on where they are: with it, the creatures fighting them. Those are drawn here, and the ones no longer told of go.</summary>
    void FoesSeen(string owner, Moved where)
    {
        if (!_serverFoes || owner.Equals(_player.Company, StringComparison.OrdinalIgnoreCase)) return;
        _foesHeard[owner] = _clock;
        var told = new HashSet<string>();
        var me = _player.GlobalPosition;
        foreach (var f in where.Foes ?? [])
        {
            var at = new Vector3(f.X, f.Y, f.Z);
            if (at.DistanceTo(me) > FoeDrawnRange || !told.Add(f.Id)) continue;
            var key = (owner, f.Id);
            if (!_foePuppets.TryGetValue(key, out var p))
            {
                if (f.Dead) continue; // fell before it was ever seen here
                // This game's own copy of it: if it's fighting here too it stays (each hero has their own of it, its wounds shared); otherwise it's put away.
                var own = f.Key is null ? null : Enemies().FirstOrDefault(e => e.Puppet is null && e.State != EnemyState.Dead && FoeKey(e) == f.Key);
                if (own is { State: EnemyState.Fighting }) continue;
                if (Enemy.ForFoe(owner, f) is not { } body) continue;
                AddEnemy(body);
                body.GlobalPosition = at;
                p = _foePuppets[key] = new FoePuppet { Body = body, Target = at, Beat = f.Beat };
                if (own is not null)
                {
                    (p.Away, p.AwayLayer, p.AwayMask) = (own, own.CollisionLayer, own.CollisionMask);
                    own.PutAway(true);
                    (own.CollisionLayer, own.CollisionMask) = (0, 0);
                }
            }
            if (!IsInstanceValid(p.Body)) { _foePuppets.Remove(key); continue; }
            (p.Target, p.Yaw, p.Speed) = (at, f.Yaw, f.Speed);
            if (p.DeadAt > double.MinValue) continue;
            p.Body.TakeWord(f);
            if (f.Dead)
            {
                p.DeadAt = _clock;
                // The kill is this company's too if they had a hand in it; one of the wild's shared creatures pays through its own sharing instead.
                p.Body.FallForGood(byCompany: f.Key is null && _clock - p.StruckAt < 30);
                continue;
            }
            if (f.Clip is { } clip && f.Beat != p.Beat)
            {
                if (clip.StartsWith("Attack", StringComparison.Ordinal)) p.Body.Figure.Attack(clip == "Attack!");
                else if (clip == "Cast") p.Body.Figure.Cast();
                p.Beat = f.Beat;
            }
        }
        foreach (var key in _foePuppets.Keys.Where(k => k.Owner.Equals(owner, StringComparison.OrdinalIgnoreCase) && !told.Contains(k.Id)).ToList())
            if (_foePuppets[key].DeadAt == double.MinValue) DropFoe(key);
    }

    /// <summary>Another hero's foe goes from this game, and this game's own copy of it (if it had one) comes back where the fight left it.</summary>
    void DropFoe((string Owner, string Id) key)
    {
        if (!_foePuppets.Remove(key, out var p)) return;
        var where = IsInstanceValid(p.Body) ? p.Body.GlobalPosition : p.Target;
        if (IsInstanceValid(p.Body)) p.Body.QueueFree();
        if (p.Away is { } own && IsInstanceValid(own))
        {
            own.PutAway(false);
            (own.CollisionLayer, own.CollisionMask) = (p.AwayLayer, p.AwayMask);
            if (own.State != EnemyState.Dead && p.DeadAt == double.MinValue) own.GlobalPosition = where;
        }
    }

    /// <summary>Every frame: other heroes' foes ease to where they were last said to be; the fallen are cleared away, and those not heard of in a while go.</summary>
    void TendFoePuppets(double delta)
    {
        if (_foePuppets.Count == 0) return;
        foreach (var (key, p) in _foePuppets.ToList())
        {
            if (!IsInstanceValid(p.Body)) { DropFoe(key); continue; }
            if (p.DeadAt > double.MinValue) { if (_clock - p.DeadAt > FoeLies) DropFoe(key); continue; }
            if (_clock - _foesHeard.GetValueOrDefault(key.Owner, double.MinValue) > FoeWordHolds || !SharesFoes) { DropFoe(key); continue; }
            var body = p.Body;
            var gap = p.Target - body.GlobalPosition;
            var far = gap.Length();
            var moved = 0f;
            if (far > 30) body.GlobalPosition = p.Target;
            else if (far > 0.02f)
            {
                var step = Math.Min(far, Math.Max(p.Speed, far * 3) * (float)delta);
                body.GlobalPosition += gap / far * step;
                moved = step / (float)Math.Max(delta, 1e-4);
            }
            body.Figure.GlobalRotation = new Vector3(0, Mathf.LerpAngle(body.Figure.GlobalRotation.Y, p.Yaw, (float)Math.Min(1, delta * 10)), 0);
            body.Figure.Move(far > 0.05f ? Math.Max(Math.Min(moved, Math.Max(p.Speed, 0.5f) * 1.2f), 0.6f) : 0, true, false);
        }
    }

    /// <summary>For the self-test.</summary>
    public bool ServerFoesForTest { get => _serverFoes; set => _serverFoes = value; }
    public List<Foe>? FoesNowForTest() => FoesNow();
    public void FoesSeenForTest(string owner, Moved where) => FoesSeen(owner, where);
    public void FoeStruckForTest(FoeStruck h) => FoeStruckHere(h);
    public IReadOnlyList<Enemy> FoePuppetsForTest => [.. _foePuppets.Values.Where(p => IsInstanceValid(p.Body)).Select(p => p.Body)];
}
