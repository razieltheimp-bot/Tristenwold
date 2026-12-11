using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Fighting in the dark between the worlds (see <see cref="Reaving"/>). Reavers' hulks drift out there, each with its
/// name beside it, and they leave a ship alone: nothing comes out of one unless she closes with it on purpose (E at
/// the wheel, close by). A pinnace carries two fighters slung at her sides and a galleon four; they cast off, do her
/// fighting for her, and come back to their bays, and the hero can leave the wheel and watch on her bridge's screen. A sloop
/// is her own fighter: the hero fights her from the wheel, with her bow chasers on the attack button. Nobody's ship
/// is ever lost to it: shot up badly enough, she breaks off.
/// </summary>
public partial class Main
{
    enum CraftState { Docked, Away, Home, Down }

    sealed class Craft
    {
        public required Node3D Node;
        public required bool Ours;
        /// <summary>Where she is and how she's moving, measured from the hulk she's fighting over.</summary>
        public Vector3 At, Vel;
        public double Hull, Reload;
        public int Bay;
        public float Sway;
        public CraftState State;
        /// <summary>Too shot up to go out again this fight.</summary>
        public bool Spent;
    }

    sealed class Reave
    {
        public required Hulk Hulk;
        public bool Over, Won;
        public double AllSpentFor;
    }

    readonly Dictionary<string, (Hulk Hulk, Node3D Node, Label3D Label)> _voidHulks = [];
    readonly List<Craft> _fighters = [], _reavers = [];
    Reave? _reaving;
    double _hulkTick, _chaserReload;
    readonly Rng _reaveRng = new(0x4EA7);

    /// <summary>A hulk's lanterns carry this far: nearer than a world can be seen from, so the dark isn't hung with their names.</summary>
    const double HulkSeen = 6500;

    /// <summary>Where each fighter hangs when she's in her bay: out at the ship's sides, wingtip to her rail.</summary>
    static readonly Vector3[] Bays = [new(7.5f, 0.8f, 1.2f), new(-7.5f, 0.8f, 1.2f), new(7.5f, 0.8f, -5.0f), new(-7.5f, 0.8f, -5.0f)];
    /// <summary>A hulk's a big dead ship: this many times the size she's modelled at.</summary>
    const float HulkSize = 3;
    /// <summary>The ship's fighters keep this close to her, so the fight's about her and can be watched from her deck.</summary>
    const float KeepBy = 130;

    public bool InReaveFight => _reaving is { Over: false };

    /// <summary>Space pirates (see <see cref="VoidPirates"/>): whether they come by themselves (the self-test turns it off), and how long till they may again.</summary>
    public bool VoidPiratesRoam { get; set; } = true;
    double _voidPirateWait = 45;

    /// <summary>Every half second out in the dark: now and then, well clear of home, a raider comes up on her and puts her fighters out.</summary>
    void WatchForVoidPirates(Indoors room, bool sure = false)
    {
        var book = _standing.Void;
        if (_reaving is not null || !InVoid) return;
        if (!sure && (!VoidPiratesRoam || (_voidPirateWait -= 0.5) > 0 || !_reaveRng.Chance(VoidPirates.Odds))) return;
        if (VoidPirates.ComeUp(_reaveRng, book.X, book.Y, book.Z, id => book.Reaved.TryGetValue(id, out var day) && _city.Day - day < Reaving.Back) is not { } raider) return;
        if (_voidHulks.Remove(raider.Id, out var old)) { old.Node.QueueFree(); old.Label.QueueFree(); } // where she lay the last time
        _voidHulks[raider.Id] = (raider, HulkWreck(room), WorldLabel(room, "#ff9a8a"));
        _voidPirateWait = VoidPirates.Rest;
        StartReaving(raider);
    }

    /// <summary>The ship's place measured from a hulk.</summary>
    Vector3 ShipFrom(Hulk h) => new((float)(_standing.Void.X - h.X), (float)(_standing.Void.Y - h.Y), (float)(_standing.Void.Z - h.Z));

    bool HulkCrewed(Hulk h) => !_standing.Void.Reaved.TryGetValue(h.Id, out var day) || _city.Day - day >= Reaving.Back;

    // ---- every frame, out in the dark -------------------------------------------------------------------------------------

    void TendReaving(double delta, Indoors room)
    {
        var book = _standing.Void;
        if (_vessel is not { } ship || !IsInstanceValid(ship)) return;
        // Her fighters, as many as a ship her size carries.
        var want = Reaving.FightersFor(_sea.Size);
        _fighters.RemoveAll(f => !IsInstanceValid(f.Node));
        if (_fighters.Count != want && _reaving is null)
        {
            foreach (var f in _fighters) f.Node.QueueFree();
            _fighters.Clear();
            for (var i = 0; i < want; i++)
            {
                var node = FighterCraft(ours: true);
                room.AddChild(node);
                _fighters.Add(new Craft { Node = node, Ours = true, Bay = i, Hull = Reaving.FighterHull(_player.Hero.Level), Sway = i * 1.7f });
            }
        }
        if ((_hulkTick -= delta) <= 0)
        {
            _hulkTick = 0.5;
            foreach (var h in TheVoid.HulksNear(book.X, book.Y, book.Z, HulkSeen))
                if (!_voidHulks.ContainsKey(h.Id)) _voidHulks[h.Id] = (h, HulkWreck(room), WorldLabel(room, "#ff9a8a"));
            foreach (var (id, h) in _voidHulks.ToList())
                if (h.Hulk.DistanceTo(book.X, book.Y, book.Z) > HulkSeen * 1.3 && _reaving?.Hulk.Id != id)
                {
                    h.Node.QueueFree();
                    h.Label.QueueFree();
                    _voidHulks.Remove(id);
                }
            var named = _voidHulks.Values.OrderBy(v => v.Hulk.DistanceTo(book.X, book.Y, book.Z)).Take(2).Select(v => v.Hulk.Id).ToHashSet();
            foreach (var (h, _, label) in _voidHulks.Values)
            {
                label.Visible = named.Contains(h.Id);
                var off = h.DistanceTo(book.X, book.Y, book.Z);
                var back = book.Reaved.TryGetValue(h.Id, out var day) ? Reaving.Back - (_city.Day - day) : 0;
                label.Text = VoidPirates.IsRaider(h)
                    ? HulkCrewed(h) ? $"{h.Name}\na pirate raider, level {h.Level}: {h.Reavers} fighters\n{off:N0} off" : $"{h.Name}\na pirate raider, beaten and dark\n{off:N0} off"
                    : HulkCrewed(h)
                    ? $"{h.Name}\na reavers' hulk, level {h.Level}: {h.Reavers} fighters\n{off:N0} off"
                    : $"{h.Name}\na hulk, stripped and dark ({back} {(back == 1 ? "day" : "days")} till another crew finds her)\n{off:N0} off";
            }
            WatchForVoidPirates(room);
        }
        foreach (var (h, node, label) in _voidHulks.Values)
        {
            PlaceInVoid(node, label, new Vector3((float)h.X, (float)h.Y, (float)h.Z), HulkSize);
            node.RotateY((float)delta * 0.03f);
            label.Position = node.Position + Vector3.Up * 40 * node.Scale.X;
        }
        if (_reaving is { } fight) ReaveStep(fight, ship, delta);
        else
            foreach (var f in _fighters) Dock(f, ship);
    }

    /// <summary>The nearest hulk with a crew in her that the ship's close enough to close with.</summary>
    Hulk? HulkInReach()
    {
        var book = _standing.Void;
        return _voidHulks.Values.Select(v => v.Hulk).Where(h => HulkCrewed(h) && h.DistanceTo(book.X, book.Y, book.Z) < Reaving.HailWithin)
            .MinBy(h => h.DistanceTo(book.X, book.Y, book.Z));
    }

    /// <summary>The nearest hulk in sight, crewed or not (for the line that says what there is to steer for).</summary>
    Hulk? NearestHulk() => _voidHulks.Values.Select(v => v.Hulk).Where(HulkCrewed).MinBy(h => h.DistanceTo(_standing.Void.X, _standing.Void.Y, _standing.Void.Z));

    void Dock(Craft f, OwnVessel ship)
    {
        f.State = CraftState.Docked;
        f.Vel = Vector3.Zero;
        // Level at her side, a wingtip against her rail, nose to her bow.
        f.Node.GlobalTransform = ship.GlobalTransform * new Transform3D(Basis.Identity, Bays[f.Bay]);
    }

    // ---- a fight ------------------------------------------------------------------------------------------------------------

    /// <summary>E at the wheel, close by a hulk with a crew in her: the hero's own choice, and the only way a fight starts.</summary>
    void StartReaving(Hulk h)
    {
        if (!InVoid || _reaving is not null || _indoors is not { } room || _vessel is not { } ship) return;
        if (!HulkCrewed(h)) { _hud.Toast($"{h.Name} is stripped and dark: nobody aboard her to fight.", 4); return; }
        _reaving = new Reave { Hulk = h };
        foreach (var old in _reavers.Where(r => IsInstanceValid(r.Node))) old.Node.QueueFree();
        _reavers.Clear();
        var from = ShipFrom(h);
        for (var i = 0; i < h.Reavers; i++)
        {
            var node = FighterCraft(ours: false);
            room.AddChild(node);
            var at = new Vector3((float)_reaveRng.NextDouble() * 40 - 20, 14 + i * 5, (float)_reaveRng.NextDouble() * 40 - 20);
            _reavers.Add(new Craft { Node = node, Ours = false, At = at, Vel = (from - at).Normalized() * 30, Hull = Reaving.ReaverHull(h.Level), State = CraftState.Away, Sway = i * 2.3f, Reload = 1.5 + i * 0.3 });
        }
        foreach (var f in _fighters)
        {
            f.Hull = Reaving.FighterHull(_player.Hero.Level);
            (f.Spent, f.State) = (false, CraftState.Away);
            f.At = from + ship.GlobalTransform.Basis * Bays[f.Bay];
            f.Vel = ship.GlobalTransform.Basis * new Vector3(Mathf.Sign(Bays[f.Bay].X) * 16, 3, -8); // cast off sideways, clear of her
            f.Reload = 0.8 + f.Bay * 0.2;
        }
        Sound.Ui("quest");
        if (VoidPirates.IsRaider(h))
            _hud.Banner("PIRATES", $"{Capital(h.Name)} comes up out of the dark with no lanterns showing, and {h.Reavers} fighters drop from her racks. "
                + (_fighters.Count > 0 ? $"{_sea.ShipName}'s own {_fighters.Count} cast off from her sides to meet them. " : $"{_sea.ShipName} is a sloop: she's her own fighter. Bring her bow onto them and fire her chasers ({(TouchMode ? "the attack button" : "left mouse")}). ")
                + "Beat them and what she's taken is yours; or run, and leave her astern.", 10);
        else _hud.Banner("REAVERS", _fighters.Count > 0
            ? $"Red lanterns come alight all down {h.Name}, and {h.Reavers} fighters drop out of her. {_sea.ShipName}'s own {_fighters.Count} cast off from her sides to meet them. Let go of the wheel and watch on her bridge's screen if you like: they do her fighting."
            : $"Red lanterns come alight all down {h.Name}, and {h.Reavers} fighters drop out of her. {_sea.ShipName} is a sloop: she's her own fighter. Bring her bow onto them and fire her chasers ({(TouchMode ? "the attack button" : "left mouse")}).", 10);
    }

    /// <summary>One step of a fight: everyone flies, shoots, and is shot.</summary>
    void ReaveStep(Reave fight, OwnVessel ship, double delta)
    {
        var d = (float)delta;
        var h = fight.Hulk;
        var from = ShipFrom(h);
        var level = _player.Hero.Level;
        var flying = _reavers.Where(r => r.State == CraftState.Away).ToList();
        var out_ = _fighters.Where(f => f.State == CraftState.Away).ToList();
        if (!fight.Over)
        {
            // Ours go for the nearest reaver; theirs for the nearest of ours, or for the ship if there's none flying.
            foreach (var f in out_)
            {
                if (flying.MinBy(r => r.At.DistanceSquaredTo(f.At)) is not { } mark) break;
                // They keep by her: out to meet whatever comes in, and no chasing it off into the dark.
                var chase = f.At.DistanceTo(from) < KeepBy || mark.At.DistanceTo(from) < KeepBy;
                Fly(f, chase ? mark.At : from + Vector3.Up * 10, 62, 58, d, shun: from);
                if (Lined(f, mark.At, 115) && Shoots(f, 0.9))
                {
                    Tracer(f, mark.At, from, "#7fe0ff");
                    if (_reaveRng.Chance(0.7) && (mark.Hull -= Reaving.FighterShot(level)) <= 0) ReaverDown(mark, from);
                }
            }
            foreach (var r in flying.Where(r => r.State == CraftState.Away))
            {
                var prey = out_.Where(f => f.State == CraftState.Away).MinBy(f => f.At.DistanceSquaredTo(r.At));
                var aim = prey?.At ?? from + Vector3.Up * 4;
                Fly(r, aim, 58, 50, d, shun: from);
                if (!Lined(r, aim, 115) || !Shoots(r, 1.1)) continue;
                Tracer(r, aim, from, "#ff5038");
                if (prey is not null)
                {
                    if (_reaveRng.Chance(0.5) && (prey.Hull -= Reaving.ReaverShot(h.Level)) <= 0)
                    {
                        (prey.Spent, prey.State) = (true, CraftState.Home);
                        _hud.Toast("One of your fighters is shot through and limping back to her bay.", 4);
                    }
                }
                else if (_reaveRng.Chance(0.8))
                {
                    _sea.Hull = Math.Max(Reaving.HullFloor, _sea.Hull - SeaBook.Hulls[_sea.Size].Takes);
                    Sound.Sfx("hit_wood", ship.GlobalPosition, -6);
                }
            }
            if (_reavers.All(r => r.State == CraftState.Down)) ReaveWon(fight);
            else if (from.Length() > Reaving.LeftAstern) BreakOff($"{h.Name} and her reavers fall astern, and give it up.");
            else if (_fighters.Count == 0 && _sea.Hull <= 25) BreakOff($"{_sea.ShipName} can't take any more of that. You put her helm over and run, and the reavers let you go: there's a yard at home that can mend her.");
            else if (_fighters.Count > 0 && _fighters.All(f => f.Spent) && (fight.AllSpentFor += delta) > 4)
                BreakOff($"Every one of {_sea.ShipName}'s fighters is back in her bay with holes in it. She shows the reavers her stern, and they let her go.");
            if (_fighters.Count == 0) FireChasers(fight, ship, delta);
            if (!fight.Over) _hud.HellsLine($"Reavers out of {h.Name}: {_reavers.Count(r => r.State == CraftState.Away)} of {h.Reavers} still flying\n"
                + (_fighters.Count > 0
                    ? $"Your fighters: {_fighters.Count(f => f.State == CraftState.Away)} away, {_fighters.Count(f => f.Spent)} shot up. E at the wheel breaks off."
                    : $"{_sea.ShipName}'s hull {_sea.Hull:0}%. {(TouchMode ? "Attack" : "Left mouse")} fires her bow chasers. E breaks off."));
        }
        // Coming home: to her bay, as fast as it takes to catch her.
        foreach (var f in _fighters.Where(f => f.State == CraftState.Home))
        {
            var bay = from + ship.GlobalTransform.Basis * Bays[f.Bay];
            var to = bay - f.At;
            var pace = f.Spent && !fight.Over ? 40f : 260f;
            if (to.Length() < 6 + pace * d) { Dock(f, ship); continue; }
            f.Vel = to.Normalized() * pace;
            f.At += f.Vel * d;
        }
        foreach (var c in _fighters.Concat(_reavers))
        {
            if (c.State is not (CraftState.Away or CraftState.Home) || !IsInstanceValid(c.Node)) continue;
            c.Node.GlobalPosition = Indoors.StageAt + (c.At - from);
            if (c.Vel.LengthSquared() > 1 && Mathf.Abs(c.Vel.Normalized().Dot(Vector3.Up)) < 0.98f) c.Node.LookAt(c.Node.GlobalPosition + c.Vel, Vector3.Up);
        }
        foreach (var f in _fighters.Where(f => f.State == CraftState.Docked)) Dock(f, ship);
        if (fight.Over && _fighters.All(f => f.State == CraftState.Docked))
        {
            foreach (var f in _fighters) (f.Spent, f.Hull) = (false, Reaving.FighterHull(level));
            _reaving = null;
            _reavers.Clear();
            _voidTick = 0;
        }
    }

    /// <summary>Steers a craft at something: she can only turn so fast, so she overshoots and comes round again.</summary>
    void Fly(Craft c, Vector3 mark, float top, float turn, float d, Vector3? shun = null)
    {
        var to = mark - c.At;
        var want = to.Normalized();
        c.Sway += d;
        // Never dead straight: a weave, so they don't all fly the one line.
        want += new Vector3(Mathf.Sin(c.Sway * 0.9f), Mathf.Cos(c.Sway * 0.7f) * 0.6f, Mathf.Sin(c.Sway * 1.3f + 1)) * 0.35f;
        if (to.Length() < 18) want = c.Vel.LengthSquared() > 1 ? c.Vel.Normalized() : want; // on through, not into it
        if (shun is { } keep && c.At.DistanceTo(keep) < 16) want += (c.At - keep).Normalized() * 2; // not through the ship
        c.Vel = (c.Vel + want.Normalized() * turn * d).LimitLength(top);
        c.At += c.Vel * d;
        c.Reload -= d;
    }

    static bool Lined(Craft c, Vector3 mark, float reach)
    {
        var to = mark - c.At;
        return to.Length() < reach && c.Vel.LengthSquared() > 1 && c.Vel.Normalized().Dot(to.Normalized()) > 0.72f;
    }

    bool Shoots(Craft c, double every)
    {
        if (c.Reload > 0) return false;
        c.Reload = every * (0.85 + _reaveRng.NextDouble() * 0.3);
        return true;
    }

    /// <summary>A sloop's own guns: the attack button at her wheel fires her bow chasers at whatever's under her bowsprit.</summary>
    void FireChasers(Reave fight, OwnVessel ship, double delta)
    {
        _chaserReload -= delta;
        if (fight.Over || !ship.Aboard || _hud.Talking || !Keys.Held("attack")) return;
        FireChasersNow(fight, ship);
    }

    void FireChasersNow(Reave fight, OwnVessel ship)
    {
        if (_chaserReload > 0) return;
        _chaserReload = 0.35;
        var from = ShipFrom(fight.Hulk);
        var bow = from + ship.GlobalTransform.Basis * new Vector3(0, 3, -9.5f);
        var ahead = -ship.GlobalTransform.Basis.Z;
        // Her gunner lays them: anything flying within a couple of points of her bow, high or low.
        var mark = _reavers.Where(r => r.State == CraftState.Away).Where(r =>
        {
            var to = r.At - bow;
            var flat = new Vector3(to.X, 0, to.Z);
            return to.Length() < 260 && flat.Length() > 1 && flat.Normalized().Dot(ahead) > 0.95f && Mathf.Abs(to.Y) < flat.Length();
        }).MinBy(r => r.At.DistanceSquaredTo(bow));
        Spark(bow, mark?.At ?? bow + ahead * 200, from, "#ffe08a");
        Sound.Sfx("cannon", ship.GlobalPosition, -8);
        if (mark is not null && _reaveRng.Chance(0.85) && (mark.Hull -= Reaving.ChaserShot(_player.Hero.Level)) <= 0) ReaverDown(mark, from);
    }

    void ReaverDown(Craft r, Vector3 from)
    {
        r.State = CraftState.Down;
        if (!IsInstanceValid(r.Node)) return;
        var at = Indoors.StageAt + (r.At - from);
        r.Node.QueueFree();
        Sound.Sfx("explosion", at, 0, 1, 400);
        if (_indoors is not { } room) return;
        var burst = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 12, Rings = 6 }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#ffb040"), EmissionEnabled = true, Emission = new Color("#ff8020"), EmissionEnergyMultiplier = 4, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha },
        };
        room.AddChild(burst);
        burst.GlobalPosition = at;
        var tween = burst.CreateTween();
        tween.TweenProperty(burst, "scale", Vector3.One * 9, 0.45);
        tween.Parallel().TweenProperty(burst.MaterialOverride, "albedo_color:a", 0f, 0.45);
        tween.TweenCallback(Callable.From(burst.QueueFree));
    }

    void Tracer(Craft c, Vector3 mark, Vector3 from, string colour) => Spark(c.At, mark, from, colour);

    /// <summary>A bolt, seen for an instant, from one place in the fight to another.</summary>
    void Spark(Vector3 a, Vector3 b, Vector3 from, string colour)
    {
        if (_indoors is not { } room || a.DistanceTo(b) < 0.5f) return;
        var (p, q) = (Indoors.StageAt + (a - from), Indoors.StageAt + (b - from));
        var bolt = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.3f, 0.3f, p.DistanceTo(q)) }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(colour), EmissionEnabled = true, Emission = new Color(colour), EmissionEnergyMultiplier = 5, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
        };
        room.AddChild(bolt);
        bolt.GlobalPosition = (p + q) / 2;
        var along = (q - p).Normalized();
        bolt.LookAt(q, Mathf.Abs(along.Dot(Vector3.Up)) > 0.98f ? Vector3.Right : Vector3.Up);
        GetTree().CreateTimer(0.09).Timeout += () => { if (IsInstanceValid(bolt)) bolt.QueueFree(); };
    }

    void ReaveWon(Reave fight)
    {
        var h = fight.Hulk;
        (fight.Over, fight.Won) = (true, true);
        var book = _standing.Void;
        book.Reaved[h.Id] = _city.Day;
        if (book.Reaved.Count > 400) foreach (var old in book.Reaved.OrderBy(r => r.Value).Take(book.Reaved.Count - 400).Select(r => r.Key).ToList()) book.Reaved.Remove(old);
        var (crowns, items) = Reaving.Prize(h, _city.Day);
        _player.Crowns += crowns;
        foreach (var (id, n) in items) _player.Pack.Add(id, n);
        GainXp(Reaving.Xp(h));
        foreach (var f in _fighters.Where(f => f.State == CraftState.Away)) f.State = CraftState.Home;
        Sound.Ui("quest");
        _hud.Banner(VoidPirates.IsRaider(h) ? "THE RAIDER IS YOURS" : "THE HULK IS YOURS", $"The last of {h.Name}'s reavers goes up in a flower of fire, and her lanterns go out one by one. What was in her hold is in {_sea.ShipName}'s now: {crowns:N0} crowns, {string.Join(", ", items.Select(i => Items.Count(i.Id, i.N).ToLowerInvariant()))}."
            + (_fighters.Count > 0 ? " Your fighters are coming home to their bays." : ""), 10);
        _hulkTick = 0;
        Save();
    }

    /// <summary>The fight given up: the reavers go home, and so do the ship's own fighters. Nothing's lost but the prize.</summary>
    void BreakOff(string said)
    {
        if (_reaving is not { Over: false } fight) return;
        fight.Over = true;
        foreach (var r in _reavers.Where(r => IsInstanceValid(r.Node))) r.Node.QueueFree();
        _reavers.Clear();
        foreach (var f in _fighters.Where(f => f.State == CraftState.Away)) f.State = CraftState.Home;
        _hud.Toast(said, 7);
        _hulkTick = 0;
        _voidTick = 0;
        Save();
    }

    /// <summary>Out of the dark, or the room gone: nothing left flying.</summary>
    void EndReaving()
    {
        _reaving = null;
        _reavers.Clear();
        _fighters.Clear();
        _voidHulks.Clear();
    }

    // ---- what they look like -------------------------------------------------------------------------------------------

    /// <summary>A fighter: a pointed hull, two wings, a fin, and a lantern burning at her tail. Ours are brass and sea-green; reavers' are black and red.</summary>
    static Node3D FighterCraft(bool ours)
    {
        var root = new Node3D();
        var hull = new StandardMaterial3D { AlbedoColor = new Color(ours ? "#b08a3a" : "#2a2228"), Roughness = 0.45f, Metallic = ours ? 0.7f : 0.3f };
        var wing = new StandardMaterial3D { AlbedoColor = new Color(ours ? "#2a6a7a" : "#6a1a1a"), Roughness = 0.8f };
        var glow = new StandardMaterial3D { AlbedoColor = new Color(ours ? "#7fe0ff" : "#ff4030"), EmissionEnabled = true, Emission = new Color(ours ? "#7fe0ff" : "#ff4030"), EmissionEnergyMultiplier = 4, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = 0.6f, Height = 4.4f, RadialSegments = 8 }, MaterialOverride = hull, RotationDegrees = new Vector3(-90, 0, 0) });
        foreach (var side in new[] { -1f, 1f })
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2.6f, 0.12f, 1.4f) }, MaterialOverride = wing, Position = new Vector3(side * 1.5f, 0, 1.0f), RotationDegrees = new Vector3(0, side * (ours ? -18 : 22), 0) });
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.12f, 1.1f, 0.9f) }, MaterialOverride = wing, Position = new Vector3(0, 0.6f, 1.7f) });
        root.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.38f, Height = 0.76f, RadialSegments = 8, Rings = 4 }, MaterialOverride = glow, Position = new Vector3(0, 0, 2.3f) });
        return root;
    }

    /// <summary>A reavers' hulk: a dead ship of the dark, broken-backed, with red lanterns hung down her sides.</summary>
    static Node3D HulkWreck(Node3D room)
    {
        var root = new Node3D();
        room.AddChild(root);
        var iron = new StandardMaterial3D { AlbedoColor = new Color("#3a3438"), Roughness = 0.8f, Metallic = 0.5f };
        var rust = new StandardMaterial3D { AlbedoColor = new Color("#5a3a2a"), Roughness = 0.95f };
        var lamp = new StandardMaterial3D { AlbedoColor = new Color("#ff5040"), EmissionEnabled = true, Emission = new Color("#ff3020"), EmissionEnergyMultiplier = 4, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(15, 12, 40) }, MaterialOverride = iron, Position = new Vector3(0, 0, -24), RotationDegrees = new Vector3(4, 3, 0) });
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(14, 11, 34) }, MaterialOverride = iron, Position = new Vector3(2, -4, 22), RotationDegrees = new Vector3(-12, -9, 6) });
        root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = 7.5f, Height = 18, RadialSegments = 4 }, MaterialOverride = iron, Position = new Vector3(0, 0.5f, -52), RotationDegrees = new Vector3(-86, 45, 0) });
        for (var i = 0; i < 7; i++) // her ribs, where the plating's gone
            root.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 8.6f, OuterRadius = 9.6f, Rings = 16, RingSegments = 6 }, MaterialOverride = rust, Position = new Vector3(i % 2, -1, -6 + i * 3.4f), RotationDegrees = new Vector3(90, 0, i * 5) });
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.4f, 30, 1.4f) }, MaterialOverride = rust, Position = new Vector3(0, 16, -20), RotationDegrees = new Vector3(0, 0, 14) });
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(34, 0.8f, 9) }, MaterialOverride = rust, Position = new Vector3(0, 6.5f, -30), RotationDegrees = new Vector3(0, 0, -6) });
        for (var i = 0; i < 8; i++)
            root.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.9f, Height = 1.8f, RadialSegments = 8, Rings = 4 }, MaterialOverride = lamp, Position = new Vector3(i % 2 == 0 ? 8.2f : -8.2f, 2 - i % 3, -40 + i * 9) });
        root.AddChild(new OmniLight3D { LightColor = new Color("#ff4030"), LightEnergy = 3, OmniRange = 90 });
        return root;
    }

    // ---- for the self-test ----
    public IReadOnlyCollection<string> VoidHulksForTest => _voidHulks.Keys;
    public void VoidPiratesForTest() { if (_indoors is { } room) WatchForVoidPirates(room, sure: true); }
    public string? ReavingWithForTest => _reaving?.Hulk.Id;
    public (bool On, bool Over, bool Won, int Flying, int Away, int Docked, int Spent) ReavingForTest =>
        (_reaving is not null, _reaving?.Over ?? false, _reaving?.Won ?? false, _reavers.Count(r => r.State == CraftState.Away),
            _fighters.Count(f => f.State == CraftState.Away), _fighters.Count(f => f.State == CraftState.Docked), _fighters.Count(f => f.Spent));
    public int FightersForTest => _fighters.Count;
    public Vector3? FighterAtForTest(int i) => i < _fighters.Count && IsInstanceValid(_fighters[i].Node) ? _fighters[i].Node.GlobalPosition : null;
    public void ReaveStepForTest(double delta) { if (_reaving is { } f && _vessel is { } ship) ReaveStep(f, ship, delta); }
    public void FireChasersForTest() { if (_reaving is { } f && _vessel is { } ship) { _chaserReload = 0; FireChasersNow(f, ship); } }
    public Vector3? ReaverFromShipForTest(int i) => _reaving is { } f && i < _reavers.Count && _reavers[i].State == CraftState.Away ? _reavers[i].At - ShipFrom(f.Hulk) : null;
    /// <summary>Where the nearest thing flying is, as it's drawn (for pictures).</summary>
    public Vector3? NearestCraftForTest => _fighters.Concat(_reavers).Where(c => c.State == CraftState.Away && IsInstanceValid(c.Node))
        .Select(c => (Vector3?)c.Node.GlobalPosition).MinBy(at => at!.Value.DistanceSquaredTo(Indoors.StageAt));
    /// <summary>One of ours that's flying and the reaver nearest it, as they're drawn (for pictures).</summary>
    public (Vector3 Ours, Vector3 Theirs)? DuelForTest
    {
        get
        {
            var ours = _fighters.Where(c => c.State == CraftState.Away && IsInstanceValid(c.Node)).ToList();
            var theirs = _reavers.Where(c => c.State == CraftState.Away && IsInstanceValid(c.Node)).ToList();
            if (ours.Count == 0 || theirs.Count == 0) return null;
            var (f, r) = ours.SelectMany(f => theirs.Select(r => (f, r))).MinBy(p => p.f.At.DistanceSquaredTo(p.r.At));
            return (f.Node.GlobalPosition, r.Node.GlobalPosition);
        }
    }
    public double ReaverHullsForTest => _reavers.Where(r => r.State == CraftState.Away).Sum(r => r.Hull);
    public void WeakenReaversForTest() { foreach (var r in _reavers) r.Hull = Math.Min(r.Hull, 1); }
    public void SpendFightersForTest() { foreach (var f in _fighters.Where(f => f.State == CraftState.Away)) (f.Spent, f.State) = (true, CraftState.Home); }
}
