using Godot;
using Tristinwold.Shared;

namespace Tristinwold.Game;

/// <summary>
/// The other players on the shared server, walking about this game's world. Each is drawn as their own hero
/// (class look and character page choices) from what the server last said of them, eased toward where they
/// were, playing the moves they made; a name floats over them. Nothing here blocks: they're company, not
/// obstacles. Each has an unseen stand-in (<see cref="Enemy.ForHero"/>) where they're drawn, for this hero's blows
/// to land on when the two are fighting; their name goes red then. A player not heard of for a while, or gone from
/// the roster, fades out.
///
/// Players who've gone are here too, asleep where they left (see <see cref="Sleepers"/>): standing about, shifting a
/// few steps this way and that the way townsfolk do, "(asleep)" by their name. Anyone ready to fight (B) can go for
/// them; the server counts the blows. One cut down lies where they fell until their player comes back.
/// </summary>
public partial class Visitors : Node3D
{
    const double Stale = 40;
    /// <summary>Another hero this near keeps the game syncing quickly (a mounted one covers ~100 m between slow syncs).</summary>
    public const float BusyRange = 250;
    readonly Dictionary<string, Visitor> _here = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Visitor> _asleep = new(StringComparer.OrdinalIgnoreCase);
    double _clock;

    /// <summary>How far a sleeper wanders from where they were left: a few feet each way.</summary>
    public const float SleeperStray = 1.3f;

    public int AsleepCount => _asleep.Count;

    public int Count => _here.Count;

    /// <summary>Where a player was last seen, if they're about.</summary>
    /// <summary>Another hero within this far (for how often the game syncs).</summary>
    public bool AnyWithin(Vector3 at, float range) =>
        _here.Values.Any(v => !v.IsQueuedForDeletion() && new Vector2(v.Target.X - at.X, v.Target.Z - at.Z).LengthSquared() < range * range);

    public Vector3? Where(string player) => _here.TryGetValue(player, out var v) ? v.Target : null;

    /// <summary>What another player's hero is riding, as this game draws it, and what kind (for the self-test).</summary>
    public (Node3D? Vehicle, string Kind) RideOfForTest(string player) => _here.TryGetValue(player, out var v) ? (v.Vehicle, v.RideKind) : (null, "");
    public Vector3? FigureAtForTest(string player) => _here.TryGetValue(player, out var v) ? v.GlobalPosition : null;

    /// <summary>Another player's company, as this game draws it (for the self-test).</summary>
    public IReadOnlyList<Tagalong> CompanyOf(string player) => _here.TryGetValue(player, out var v) ? v.Tagalongs : [];

    /// <summary>Whether a player's hero is about and in the shadows (for the self-test).</summary>
    /// <summary>A hero's drawn body here (the self-test looks at what they have on).</summary>
    public Body? BodyOfForTest(string player) => _here.TryGetValue(player, out var v) ? v.GetChildren().OfType<Body>().FirstOrDefault() : null;
    public bool HiddenForTest(string player) => _here.TryGetValue(player, out var v) && v.Hidden && v.GetChildren().OfType<Body>().All(b => !b.Visible);

    /// <summary>The stand-in for a player's hero, if they're about, or asleep about and there to be struck.</summary>
    public Enemy? StandIn(string player) =>
        _here.TryGetValue(player, out var v) && IsInstanceValid(v.Stand) ? v.Stand
        : _asleep.TryGetValue(player, out var s) && s.Strikable && IsInstanceValid(s.Stand) ? s.Stand : null;

    /// <summary>Every player about, and every sleeper there to be struck, as stand-ins.</summary>
    public IEnumerable<Enemy> StandIns => _here.Values.Where(v => !v.Hidden).Concat(_asleep.Values.Where(v => v.Strikable)).Select(v => v.Stand).Where(IsInstanceValid); // a hero in the shadows can't be picked out to strike

    /// <summary>What a player's hero is called, if they're about (awake or asleep).</summary>
    public string? NameOf(string player) =>
        StandIn(player)?.Stats.Name ?? (_asleep.TryGetValue(player, out var s) && IsInstanceValid(s.Stand) ? s.Stand.Stats.Name : null);

    /// <summary>Which players this hero is fighting: their names show red.</summary>
    public Func<string, bool>? Fighting { get; set; }

    /// <summary>A player's hero takes a blow from this one: they flinch (their own game decides the rest, or the server for a sleeper).</summary>
    public void Flinch(string player) { if (_here.TryGetValue(player, out var v) || _asleep.TryGetValue(player, out v)) v.Flinch(); }

    /// <summary>Where a sleeper stands now, if there's one by that name (for the self-test).</summary>
    public Vector3? SleeperAt(string player) => _asleep.TryGetValue(player, out var v) ? v.Position : null;

    /// <summary>What's written over a sleeper (for the self-test).</summary>
    public string? SleeperPlate(string player) => _asleep.TryGetValue(player, out var v) ? v.PlateText : null;

    /// <summary>
    /// The server's word on who's asleep where: new ones are left standing there, ones gone (back in the game) go, and
    /// the rest take any change (a blow, a fall). <paramref name="self"/> is never drawn: this hero's awake.
    /// </summary>
    public void Sleepers(IReadOnlyList<SleeperView> all, string? self = null)
    {
        var now = all.Where(s => !s.Player.Equals(self, StringComparison.OrdinalIgnoreCase)).ToList();
        var keep = now.Select(s => s.Player).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (player, v) in _asleep.ToList())
            if (!keep.Contains(player)) { _asleep.Remove(player); v.QueueFree(); }
        foreach (var s in now)
        {
            if (!_asleep.TryGetValue(s.Player, out var v))
            {
                v = new Visitor { Name = $"Sleeper_{s.Player}", Player = s.Player, Asleep = true };
                _asleep[s.Player] = v;
                AddChild(v);
                v.Position = new Vector3(s.X, s.Y, s.Z);
                v.Rotation = new Vector3(0, s.Yaw, 0);
            }
            v.Sleep(s, _clock);
        }
    }

    /// <summary>
    /// A player who's struck this hero, though this game hasn't heard where they are (they've only just come near, or
    /// word of them went stale): a stand-in for them here, unseen until their next word, so the blow still counts and
    /// this hero can hit back. The server only passes on blows between players who are both on.
    /// </summary>
    public Enemy Ensure(string player, Vector3 near)
    {
        if (StandIn(player) is { } known) return known;
        var v = new Visitor { Name = $"Visitor_{player}", Player = player };
        _here[player] = v;
        AddChild(v);
        v.Position = v.Target = near;
        v.Heard = _clock;
        v.AddChild(v.Stand = Enemy.ForHero(player, player));
        v.Stand.GlobalPosition = near;
        return v.Stand;
    }

    /// <summary>Why a blow at this player can't land, if it can't: they're in a tavern, or already down.</summary>
    public string? WhyNot(string player) =>
        _here.TryGetValue(player, out var v) ? v.Safe ? "is in a tavern, where nobody's blows land" : v.Down ? "is already down" : null : null;

    /// <summary>Whether a player is about but in the shadows, where nobody can pick them out to strike.</summary>
    public bool AnyHiddenWithin(Vector3 at, float range) => _here.Values.Any(v => v.Hidden && v.Position.DistanceTo(at) < range);

    public void Seen(string player, Moved where)
    {
        if (!_here.TryGetValue(player, out var v))
        {
            v = new Visitor { Name = $"Visitor_{player}", Player = player, Host = GetParent() as Main };
            _here[player] = v;
            AddChild(v);
            v.Position = new Vector3(where.X, where.Y, where.Z);
            v.Rotation = new Vector3(0, where.Yaw, 0);
        }
        v.Take(where, _clock);
    }

    /// <summary>The roster says who's online: anyone else is gone.</summary>
    public void Roster(IReadOnlyList<GroupView> groups)
    {
        var online = groups.Where(g => g.Online).Select(g => g.Player).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (player, v) in _here.ToList())
            if (!online.Contains(player)) { _here.Remove(player); v.QueueFree(); }
    }

    public override void _Process(double delta)
    {
        _clock += delta;
        foreach (var (player, v) in _here.ToList())
        {
            if (_clock - v.Heard > Stale) { _here.Remove(player); v.QueueFree(); continue; }
            v.Ease(delta);
            v.Mark(Fighting?.Invoke(player) == true);
        }
        foreach (var (player, v) in _asleep)
        {
            v.Drift(delta, _clock);
            v.Mark(v.Strikable && Fighting?.Invoke(player) == true);
        }
    }

    sealed partial class Visitor : Node3D
    {
        Body? _figure;
        Label3D? _plate;
        string _look = "", _avatar = "";
        string? _gear;
        int _beat = -1;
        float _yaw, _speed;
        public Vector3 Target;
        public double Heard;
        public string Player = "";
        public Enemy Stand = null!;
        /// <summary>The game, for what a ride needs to be built (a skyboat, a ship, a wagon).</summary>
        public Main? Host;
        bool _marked;
        /// <summary>In the shadows: not drawn, no name over them, and not there to be struck.</summary>
        public bool Hidden;
        /// <summary>In a tavern, or knocked down, as they last said: blows at them don't land.</summary>
        public bool Safe, Down;

        /// <summary>Gone from the game, and left standing where they were.</summary>
        public bool Asleep;
        bool _fallen, _safe;
        double _health = 1;
        string _name = "";
        /// <summary>Where they were left, the next spot they're shuffling to, and when they'll move again.</summary>
        Vector3 _home, _toward;
        double _stillUntil;
        readonly Random _dice = new();

        /// <summary>Asleep, still standing, and not in a tavern: there to be struck.</summary>
        public bool Strikable => Asleep && !_fallen && !_safe;

        public string PlateText => _plate?.Text ?? "";

        /// <summary>The server's word on this sleeper: how they look, where they were left, how they're faring.</summary>
        public void Sleep(SleeperView s, double now)
        {
            var first = _figure is null;
            Take(new Moved(s.Look, s.Avatar, s.Name, s.X, s.Y, s.Z, s.Yaw, 0, null, 0, Gear: s.Gear), now);
            _name = s.Name;
            _safe = s.Safe;
            var home = new Vector3(s.X, s.Y, s.Z);
            if (first || home.DistanceTo(_home) > 0.5f) { _home = _toward = home; Position = home; }
            if (s.Health < _health - 1e-6 && !first) Flinch();
            _health = s.Health;
            if (s.Fallen && !_fallen) { _figure?.Die(); _toward = Position; }
            else if (!s.Fallen && _fallen) _figure?.Rise();
            _fallen = s.Fallen;
            if (_plate is not null)
                _plate.Text = _fallen ? $"{_name} (cut down)" : _health < 0.999 ? $"{_name} (asleep, {_health:P0})" : $"{_name} (asleep)";
        }

        /// <summary>A sleeper stands about, now and then shuffling a step or two to somewhere near where they were left.</summary>
        public void Drift(double delta, double now)
        {
            if (_fallen) return;
            var gap = _toward - Position;
            gap.Y = 0;
            var far = gap.Length();
            const float Pace = 0.7f;
            if (far > 0.05f)
            {
                var step = Math.Min(far, Pace * (float)delta);
                Position += gap / far * step;
                Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, Mathf.Atan2(gap.X, gap.Z), (float)Math.Min(1, delta * 6)), 0);
                _figure?.Move(Pace, true, false);
                if (far - step <= 0.05f) _stillUntil = now + 3 + _dice.NextDouble() * 6;
                return;
            }
            _figure?.Move(0, true, false);
            if (now < _stillUntil) return;
            var angle = _dice.NextDouble() * Math.Tau;
            var reach = SleeperStray * (0.3 + 0.7 * _dice.NextDouble());
            _toward = _home + new Vector3((float)(Math.Sin(angle) * reach), 0, (float)(Math.Cos(angle) * reach));
            _stillUntil = double.MaxValue; // until they get there
        }

        public void Take(Moved m, double now)
        {
            Heard = now;
            if (!IsInstanceValid(Stand)) AddChild(Stand = Enemy.ForHero(Player, m.Name));
            if (Stand.Stats.Name != m.Name) Stand.Stats.Name = m.Name;
            if (_figure is null || m.Look != _look || (m.Avatar ?? "") != _avatar || m.Gear != _gear) Dress(m);
            Target = new Vector3(m.X, m.Y, m.Z);
            _yaw = m.Yaw;
            _speed = m.Speed;
            if (_plate is not null && _plate.Text != m.Name && !Asleep) _plate.Text = m.Name;
            Hidden = m.Hidden;
            (Safe, Down) = (m.Safe, m.Down);
            Company(Hidden ? null : m.Followers);
            Aboard(Hidden || Asleep ? null : m.Ride);
            if (_figure is not null) _figure.Visible = !Hidden;
            if (_plate is not null) _plate.Visible = !Hidden;
            if (m.Clip is { } clip && m.Beat != _beat)
            {
                if (_beat >= 0 && _figure is not null)
                    switch (clip)
                    {
                        case "Attack": _figure.Attack(); break;
                        case "Attack!": _figure.Attack(true); break;
                        case "Cast": _figure.Cast(); break;
                        default: _figure.Perform(clip); break;
                    }
                _beat = m.Beat;
            }
        }

        void Dress(Moved m)
        {
            _figure?.QueueFree();
            _plate?.QueueFree();
            _look = m.Look;
            _avatar = m.Avatar ?? "";
            _gear = m.Gear;
            _figure = Figure.Create(m.Look, Tristinwold.Gameplay.Avatar.Parse(m.Avatar, m.Look));
            AddChild(_figure);
            if (m.Gear is not null) Wardrobe.Wear(_figure, Wardrobe.PackOf(m.Gear)); // what they wear, as they see it (a game too old to say: its class look)
            if (Vehicle is not null) _figure.Seat(Seated(RideKind));
            var top = Models.Bounds(_figure).End.Y;
            _marked = false;
            _plate = new Label3D
            {
                Text = Asleep ? $"{m.Name} (asleep)" : m.Name, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 34, OutlineSize = 10, PixelSize = 0.008f,
                NoDepthTest = true, RenderPriority = 10, Modulate = new Color(Asleep ? "#b8c4d0" : "#dff4ff"),
                Position = new Vector3(0, Math.Max(1.6f, top) * 0.78f, 0), // at the chest (see Nameplates)
            };
            Nameplates.Adopt(_plate);
            AddChild(_plate);
            _figure.Visible = _plate.Visible = !m.Hidden;
        }

        public void Flinch() => _figure?.Hurt();

        /// <summary>Their name red while the two heroes are fighting, pale blue otherwise.</summary>
        public void Mark(bool fighting)
        {
            if (_plate is null || fighting == _marked) return;
            _marked = fighting;
            _plate.Modulate = new Color(fighting ? "#ff6a5a" : Asleep ? "#b8c4d0" : "#dff4ff");
        }

        public void Ease(double delta)
        {
            var gap = Target - Position;
            var far = gap.Length();
            float moved;
            if (far > 25) { Position = Target; moved = 0; } // too far behind to catch up: just be there
            else if (far > 0.02f)
            {
                var pace = Math.Max(_speed, far * 3); // their own speed, or faster to close a gap
                var step = Math.Min(far, pace * (float)delta);
                Position += gap / far * step;
                moved = step / (float)Math.Max(delta, 1e-4);
            }
            else moved = 0;
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, _yaw, (float)Math.Min(1, delta * 10)), 0);
            if (Vehicle is not null) { Carry(delta); moved = far = 0; } // aboard, the figure goes where the ride goes
            _figure?.Move(Math.Min(moved, Math.Max(_speed, 0.5f) * 1.2f) is var pace2 && far > 0.05f ? Math.Max(pace2, 0.6f) : 0, true, false);
            // What's struck is where they last said they were, not the figure easing along behind them.
            if (IsInstanceValid(Stand)) Stand.GlobalPosition = Target;
            foreach (var t in _company) t.Ease(delta);
        }

        // ---- what they ride ----------------------------------------------------------------------

        /// <summary>What they're riding, drawn here only to be looked at (nobody here steers it), and what kind it is.</summary>
        public Node3D? Vehicle;
        public string RideKind = "";
        Vector3 _rideTarget, _seat;
        float _rideYaw, _rideSpeed;

        /// <summary>
        /// Their ride as they last said: built when they take it, gone when they get off, and otherwise told where to go.
        /// Where they sit on it is kept as a place on the ride itself, so the two go along together however each is eased.
        /// </summary>
        void Aboard(Ride? r)
        {
            if (r is null || Host is null)
            {
                if (Vehicle is not null) { Vehicle.QueueFree(); Vehicle = null; RideKind = ""; _figure?.Seat(false); }
                return;
            }
            var at = new Vector3(r.X, r.Y, r.Z);
            if (Vehicle is null || r.Kind != RideKind)
            {
                Vehicle?.QueueFree();
                Vehicle = Build(Host, r);
                RideKind = r.Kind;
                if (Vehicle is null) { RideKind = ""; return; }
                Vehicle.TopLevel = true; // placed in the world, not after the figure
                AddChild(Vehicle);
                Vehicle.GlobalPosition = at;
                Vehicle.Rotation = new Vector3(0, r.Yaw, 0);
                _figure?.Seat(Seated(r.Kind));
            }
            (_rideTarget, _rideYaw, _rideSpeed) = (at, r.Yaw, r.Speed);
            // Where the hero is on it, from the ride's own point of view: at the helm, on the box, in the saddle.
            _seat = new Basis(Vector3.Up, r.Yaw).Inverse() * (Target - at);
        }

        /// <summary>The ride eased toward where it was last said to be, and the figure kept in its seat on it.</summary>
        void Carry(double delta)
        {
            var v = Vehicle!;
            var gap = _rideTarget - v.GlobalPosition;
            var far = gap.Length();
            if (far > 60) v.GlobalPosition = _rideTarget; // too far behind to catch up (a skyboat flies fast): just be there
            else if (far > 0.02f) v.GlobalPosition += gap / far * Math.Min(far, Math.Max(_rideSpeed, far * 3) * (float)delta);
            v.Rotation = new Vector3(0, Mathf.LerpAngle(v.Rotation.Y, _rideYaw, (float)Math.Min(1, delta * 6)), 0);
            if (v is Wagon w) w.Shown = far > 0.05f ? Math.Max(_rideSpeed, far * 3) : 0;
            else if (v is Body b) b.Move(far > 0.05f ? Math.Max(_rideSpeed, far * 3) : 0, true, false);
            Position = v.GlobalPosition + v.GlobalTransform.Basis.Orthonormalized() * _seat;
        }

        static bool Seated(string kind) => !kind.StartsWith("ship");

        /// <summary>What a kind of ride is drawn as: the skyboat, a ship tied up (nobody at her wheel here), a wagon, a beast.</summary>
        static Node3D? Build(Main host, Ride r)
        {
            var parts = r.Kind.Split(':');
            switch (parts[0])
            {
                case "skyboat": return new Skyboat(host) { Name = "Ride" };
                case "ship" when parts.Contains("crew"):
                    var crewed = AtSea.Likeness(); // the ship of the crew they're on a voyage with, as she is
                    crewed.Name = "Ride";
                    return crewed;
                case "ship": return new OwnVessel(host) { Name = "Ride", Called = r.Name ?? "", Moored = true, Ghost = true };
                case "wagon": return new Wagon(host, null) { Name = "Ride", Steam = parts.Contains("steam"), Shown = 0 };
                case "mount" when parts.Length > 1 && parts[1].Length > 0:
                    var beast = Body.For(parts[1]);
                    beast.Name = "Ride";
                    beast.Scale = Vector3.One * Math.Clamp(r.Size, 0.1f, 20f);
                    return beast;
                default: return null; // something this game doesn't know how to draw: the hero alone, as before
            }
        }

        /// <summary>Their pets, apprentices and the rest, walking along with them: one body each, kept from word to word.</summary>
        readonly List<Tagalong> _company = [];

        /// <summary>The company at their heels, as they last said.</summary>
        public IReadOnlyList<Tagalong> Tagalongs => _company;

        void Company(IReadOnlyList<Follower>? followers)
        {
            var now = followers ?? [];
            while (_company.Count > now.Count) { _company[^1].QueueFree(); _company.RemoveAt(_company.Count - 1); }
            for (var i = 0; i < now.Count; i++)
            {
                var first = i >= _company.Count;
                if (first)
                {
                    var t = new Tagalong { Name = $"Tagalong_{i}", TopLevel = true }; // placed in the world, not after the hero
                    AddChild(t);
                    _company.Add(t);
                }
                _company[i].Take(now[i], first);
            }
        }
    }

    /// <summary>One of another hero's company, as their game last said: drawn, named, walking where it was.</summary>
    public sealed partial class Tagalong : Node3D
    {
        Body? _body;
        Label3D? _plate;
        string _look = "", _gear = "";
        float _size, _yaw, _speed;
        Vector3 _target;

        public string Look => _look;
        public string Gear => _gear;
        public Body? BodyForTest => _body;
        public string PlateText => _plate?.Text ?? "";
        public Vector3 Target => _target;

        public void Take(Follower f, bool first)
        {
            if (_body is null || f.Look != _look || Math.Abs(f.Size - _size) > 0.01f || (f.Gear ?? "") != _gear) Dress(f);
            _target = new Vector3(f.X, f.Y, f.Z);
            (_yaw, _speed) = (f.Yaw, f.Speed);
            if (first) { GlobalPosition = _target; Rotation = new Vector3(0, _yaw, 0); }
            if (_plate is not null && _plate.Text != f.Name) _plate.Text = f.Name;
        }

        void Dress(Follower f)
        {
            _body?.QueueFree();
            (_look, _size, _gear) = (f.Look, f.Size, f.Gear ?? "");
            _body = Body.For(f.Look);
            _body.Scale = Vector3.One * Math.Clamp(f.Size, 0.1f, 20f);
            AddChild(_body);
            if (_gear.Length > 0) Wardrobe.Wear(_body, Wardrobe.PackOf(_gear)); // an apprentice in their kit, a wolf in its helm
            var top = Math.Max(0.6f, Models.Bounds(_body).End.Y);
            if (_plate is null)
            {
                _plate = new Label3D
                {
                    Text = f.Name, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 28, OutlineSize = 8, PixelSize = 0.008f,
                    NoDepthTest = true, RenderPriority = 9, Modulate = new Color("#cfe8c0"),
                };
                Nameplates.Adopt(_plate);
                AddChild(_plate);
            }
            _plate.Position = new Vector3(0, top * 0.78f, 0);
        }

        public void Ease(double delta)
        {
            var gap = _target - GlobalPosition;
            var far = gap.Length();
            var moved = 0f;
            if (far > 30) GlobalPosition = _target;
            else if (far > 0.02f)
            {
                var step = Math.Min(far, Math.Max(_speed, far * 3) * (float)delta);
                GlobalPosition += gap / far * step;
                moved = step / (float)Math.Max(delta, 1e-4);
            }
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, _yaw, (float)Math.Min(1, delta * 10)), 0);
            _body?.Move(far > 0.05f ? Math.Max(Math.Min(moved, Math.Max(_speed, 0.5f) * 1.2f), 0.6f) : 0, true, false);
        }
    }
}
