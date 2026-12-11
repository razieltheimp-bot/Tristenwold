using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The open sea isn't empty. Pirates, sea-bandits and barbarian raiders roam the deep water, a few of them about the
/// hero's ship at a time, each crew on one great ship with its captain and a full crew aboard, harder the further out
/// they are. Their lookouts see the hero's ship and they come for her: alongside, grapples in, and over the rail onto
/// her deck, holing her while they're on it. Or the hero lays alongside one of them and goes over her rail first. Beat
/// the captain and crew and the captain's chest is the hero's, and their ship is left to drift and go down.
///
/// And every vessel the hero rides has a hull to watch: their ship (on a voyage too) and the skyboat. Wrecked at sea, the
/// ship's towed home and the hero's put ashore; a flying ship or a skyboat with nothing left of her hull comes down where
/// she is, hard.
/// </summary>
public partial class Main
{
    readonly List<RoverShip> _rovers = [];
    /// <summary>The ship whose crew the hero's fighting just now, and her crew, wherever they are.</summary>
    RoverShip? _fight;
    readonly List<Enemy> _rovingCrew = [];
    readonly Dictionary<Enemy, double> _astray = [];
    double _roverTick;
    /// <summary>How far apart two ships lie when one's alongside the other, and how close one has to be to board her.</summary>
    public const float Alongside = 6.6f, BoardReach = 15;
    /// <summary>Whether the ships put out by themselves (the self-test turns it off, and puts them where it wants them).</summary>
    public bool RoversRoam { get; set; } = true;

    /// <summary>On their own ship: at her wheel, or about her deck.</summary>
    bool OnOwnShip => AboardShip || _vessel is { } v && IsInstanceValid(v) && v.OnDeck(_player.GlobalPosition);

    RoverShip? RoverUnder(Vector3 at) => _rovers.FirstOrDefault(r => IsInstanceValid(r) && r.OnDeck(at));

    static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>The planks under a point, on the hero's ship or any other on the water near them (see <see cref="City.Decks"/>).</summary>
    public float? DeckAt(Vector3 at)
    {
        if (_vessel is { } own && IsInstanceValid(own) && own.DeckUnder(at) is { } deck) return deck;
        foreach (var r in _rovers)
            if (IsInstanceValid(r) && r.DeckUnder(at) is { } theirs) return theirs;
        // Any other ship of the same lines: the fleet at their berths, another hero's tied up with a shop, a pirate's at anchor.
        foreach (var v in OwnVessel.Afloat)
            if (IsInstanceValid(v) && v.DeckUnder(at) is { } hers) return hers;
        if (_isle is not null && TheIsle.RockAt(at) is { } rock) return rock; // Brasswake's rock and her dock, out where she lies
        return Hulls.DeckUnder(at); // and the scanned ships: at anchor in the bay, at a quay

    }

    void TendRovers(double delta)
    {
        City.Decks = DeckAt;
        _rovers.RemoveAll(r => !IsInstanceValid(r));
        TendBoarding(delta);
        TendSkyHulls();
        TendKnocks();
        ShowHullBar();
        if ((_roverTick -= delta) > 0) return;
        _roverTick = 1;
        WatchTheSea();
    }

    // ---- the ships on the water --------------------------------------------------------------------------------

    /// <summary>Out on the open sea in her: afloat (not up in the air), and clear of the harbour and the city.</summary>
    bool OutAtSea(OwnVessel ship) => ship.GlobalPosition.Y < WorldGen.WaterLevel + 1 && Flat(ship.GlobalPosition, ShipBerth) > 250
        && new Vector2(ship.GlobalPosition.X, ship.GlobalPosition.Z).Length() > City.OuterRadius + 150;

    /// <summary>Up in the air in her (a flying ship, or the skyboat), and clear of the city: where sky pirates hunt.</summary>
    static bool InTheAir(Node3D craft) => craft.GlobalPosition.Y > OwnVessel.Floor(craft.GlobalPosition) + 10
        && new Vector2(craft.GlobalPosition.X, craft.GlobalPosition.Z).Length() > City.OuterRadius + 250;

    bool DeepWater(Vector3 at) => _world.Height(at.X, at.Z) < WorldGen.WaterLevel - 4 && !Brasswake.Blocks(at.X, at.Z);

    /// <summary>Once a second: the far ships let go, the lookouts' watch, and more ships put out while there's room.</summary>
    void WatchTheSea()
    {
        _rovers.RemoveAll(r => !IsInstanceValid(r) || r.IsQueuedForDeletion());
        foreach (var r in _rovers.Where(r => r != _fight && r != _atSea?.Rover && Flat(r.GlobalPosition, _player.GlobalPosition) > SeaRover.LoseAt).ToList())
        {
            _rovers.Remove(r);
            r.QueueFree();
        }
        var ship = _vessel;
        var out_ = ship is not null && IsInstanceValid(ship) && OnOwnShip && _atSea is null && _indoors is null && _cave is null && OutAtSea(ship);
        // Aboard somebody else's ship on a voyage, out of the harbour: she's on the same sea, and fair game to the same crews.
        var crewed = !out_ && _atSea is { UnderWay: true, HeroAboard: true } c && _indoors is null && _cave is null
            && Flat(c.GlobalPosition, ShipBerth) > 600 && new Vector2(c.GlobalPosition.X, c.GlobalPosition.Z).Length() > City.OuterRadius + 400 ? c : null;
        // Up in the air, in a flying ship of their own or in the skyboat: the sea's crews can't reach them, and the sky's can.
        var flying = ship is not null && IsInstanceValid(ship) && OnOwnShip && _atSea is null && _indoors is null && _cave is null && InTheAir(ship);
        var boat = !flying && _skyboat is { Aboard: true } sky && IsInstanceValid(sky) && _indoors is null && _cave is null && InTheAir(sky) ? sky : null;
        var up = flying || boat is not null;
        var hunted = out_ || crewed is { FairGame: true } || up;
        Vector3? prey = out_ || flying ? ship!.GlobalPosition : boat?.GlobalPosition ?? crewed?.GlobalPosition;
        // The company's patrols want anyone with a price on their head, and any pirate's ship with her crew aboard her; an honest
        // ship they leave be (and the crews after her had better look out for them).
        var wanted = _standing.Outlaw || crewed is not null && _sea.Outlaw;
        SeaFights();
        foreach (var r in _rovers)
        {
            var after = hunted && (r.Rover.Lawless || wanted) && r.Rover.Aloft == up; // whether this one would come for her (a ship on the water can't reach one in the air, nor an airship one afloat)
            if (!after && r.Now == RoverShip.Doing.Chasing) r.Now = RoverShip.Doing.Roaming;
            if (!after || prey is not { } quarry || _fight is not null) continue;
            var far = Flat(r.GlobalPosition, quarry);
            if (r.Now == RoverShip.Doing.Roaming && far < SeaRover.Spots)
            {
                r.Now = RoverShip.Doing.Chasing;
                if (!r.Rover.Lawless)
                    _hud.Toast(_standing.Outlaw
                        ? $"A sail, and the company's colours! {Capital(r.Rover.Ship)}, marines under {r.Rover.Captain}. There's {_standing.Bounty} crowns on your head, and she's coming about to collect. Outrun her, or stand and fight!"
                        : $"A sail, and the company's colours! {Capital(r.Rover.Ship)}, marines under {r.Rover.Captain}. They know a pirate's ship when they see one, and she's coming about for us. Keep the deck work up, or stand to!", 9);
                else if (r.Rover.Aloft) _hud.Toast(boat is not null
                    ? $"An airship! {Capital(r.Rover.Ship)}, sky pirates: {r.Rover.Crew} under {r.Rover.Captain}, and she's coming about for you. A skyboat's too small for them to board, so they'll shoot: outrun her, or put your swivel gun through her gas-bag!"
                    : $"An airship! {Capital(r.Rover.Ship)}, sky pirates: {r.Rover.Crew} under {r.Rover.Captain}, and she's coming about for you. Outrun her, or stand and fight: they'll lay her alongside and come over the rail, up here.", 9);
                else _hud.Toast(crewed is null
                    ? $"A sail! {Capital(r.Rover.Ship)}, {r.Rover.Sort}: {r.Rover.Crew} under {r.Rover.Captain}, and she's coming about for you. Outrun her, or stand and fight!"
                    : $"A sail! {Capital(r.Rover.Ship)}, {r.Rover.Sort}: {r.Rover.Crew} under {r.Rover.Captain}, and she's coming about for us. Keep the deck work up and she may not catch us; or stand to and fight!", 8);
            }
            else if (r.Now == RoverShip.Doing.Chasing && far > SeaRover.GivesUp)
            {
                r.Now = RoverShip.Doing.Roaming;
                _hud.Toast($"{Capital(r.Rover.Ship)} falls astern and gives up the chase.", 5);
            }
        }
        if (boat is not null) SkyShots(boat);
        if (up && RoversRoam && _rovers.Count(r => !r.Beaten && r.Rover.Aloft) < SeaRover.MostAloft && _lootRng.Chance(SeaRover.AloftOdds)) PutOutAloft(prey!.Value);
        if (out_ && RoversRoam && _rovers.Count(r => !r.Beaten) < SeaRover.MostAbout) PutOut(ship!.GlobalPosition);
        // On a voyage aboard somebody else's ship the same crews are out on the same water, as many of them, and they come for her
        // as they'd come for a ship of the hero's own. A named captain who's out after her is one of them, in their own ship.
        else if (crewed is not null && RoversRoam && _rovers.Count(r => !r.Beaten) < SeaRover.MostAbout)
        {
            if (FlagOut(crewed) is { } flag && !_rovers.Any(r => r.Rover.FlagId == flag.Id))
                PutOut(crewed.GlobalPosition, SeaRover.Under(flag, _player.Hero.Level, new Vector2(crewed.GlobalPosition.X, crewed.GlobalPosition.Z).Length()));
            else PutOut(crewed.GlobalPosition);
        }
    }

    /// <summary>
    /// The named captain out after this voyage's ship, once she's well on her way: the Dread Pirate Soren after an honest
    /// ship on the far runs, Lu Wukong after a pirate's on her way home with her plunder.
    /// </summary>
    Flagship? FlagOut(AtSea crewed) =>
        _sea.Voyage is { } v && crewed.Along > 0.3 && !(v.Raid && !v.Homeward) ? Seas.Flag(v.Flag) : null;

    /// <summary>Another ship on the water, somewhere off in the deep water about the hero, if there's room for her.</summary>
    void PutOut(Vector3 about, SeaRover? who = null)
    {
        for (var tries = 0; tries < 12; tries++)
        {
            var a = _lootRng.NextDouble() * Math.Tau;
            var r = SeaRover.SpawnNear + _lootRng.NextDouble() * (SeaRover.SpawnFar - SeaRover.SpawnNear);
            var at = about + new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * (float)r;
            if (!DeepWater(at) || !DeepWater(at + Vector3.Forward * 15) || !DeepWater(at + Vector3.Back * 15) || _rovers.Any(o => Flat(o.GlobalPosition, at) < SeaRover.Apart)) continue;
            var t = _guilds.PlaySeconds;
            // Who she is: the company keeps its patrols out; of the rest, the further from home the more of them are Soren's own.
            var from = new Vector2(at.X, at.Z).Length();
            var rover = who
                ?? (_rovers.Count(o => !o.Beaten && o.Rover.Kind == RoverKind.Marines) < SeaRover.Patrols ? SeaRover.Patrol(_lootRng, _player.Hero.Level, from)
                : _lootRng.Chance(SeaRover.SorensOdds(from)) ? SeaRover.OfSorens(_lootRng, _player.Hero.Level, from)
                : SeaRover.Muster(_lootRng, _player.Hero.Level, from, [.. _rovers.Select(o => o.Rover.PirateCrewId ?? "")], c => _sea.IsBroken(c, t)));
            PutOutRover(at, rover, (float)(_lootRng.NextDouble() * Math.Tau));
            return;
        }
    }

    /// <summary>A sky pirates' airship, somewhere off in the air about the hero, at about their height.</summary>
    RoverShip? PutOutAloft(Vector3 about)
    {
        for (var tries = 0; tries < 12; tries++)
        {
            var a = _lootRng.NextDouble() * Math.Tau;
            var r = SeaRover.SpawnNear + 40 + _lootRng.NextDouble() * (SeaRover.SpawnFar - SeaRover.SpawnNear);
            var at = about + new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * (float)r;
            if (new Vector2(at.X, at.Z).Length() < City.OuterRadius + 200 || _rovers.Any(o => Flat(o.GlobalPosition, at) < SeaRover.Apart)) continue;
            at.Y = Mathf.Max(about.Y + (float)(_lootRng.NextDouble() * 40 - 10), OwnVessel.Floor(at) + 40);
            return PutOutRover(at, SeaRover.OfTheSky(_lootRng, _player.Hero.Level, new Vector2(at.X, at.Z).Length()), (float)(_lootRng.NextDouble() * Math.Tau));
        }
        return null;
    }

    /// <summary>An airship's guns at the skyboat, once a second: near enough, and loaded, she fires; and some of it goes home.</summary>
    void SkyShots(Skyboat boat)
    {
        foreach (var r in _rovers.Where(r => IsInstanceValid(r) && r.Rover.Aloft && r.Now == RoverShip.Doing.Chasing && r.GlobalPosition.DistanceTo(boat.GlobalPosition) < SeaRover.SkyShotReach))
        {
            if ((r.Reload -= 1) > 0) continue;
            r.Reload = SeaRover.SkyShotEvery;
            var hit = _lootRng.Chance(SeaRover.SkyShotHits);
            var from = r.GlobalPosition + Vector3.Up * 4;
            Effects.Bolt(this, from, hit ? boat.GlobalPosition + Vector3.Up : boat.GlobalPosition + new Vector3((float)_lootRng.NextDouble() * 12 - 6, (float)_lootRng.NextDouble() * 8 - 2, (float)_lootRng.NextDouble() * 12 - 6), Tristinwold.Deviant.DamageKind.Physical, 0.3f);
            if (!hit) continue;
            _sea.KnockSky(r.Rover.SkyShot);
            _hud.Toast($"A ball from {r.Rover.Ship} goes through her planks: the skyboat's hull is at {_sea.SkyHull:0}%.", 4);
        }
    }

    /// <summary>
    /// Every frame: each airship's gas-bag rides over her, to be shot at. Shot through, she's coming down, and her captain's
    /// chest with her. While her crew are over the hero's rail it's the crew that has to be beaten, as at sea.
    /// </summary>
    void TendSkyHulls()
    {
        foreach (var r in _rovers.Where(r => IsInstanceValid(r) && r.Rover.Aloft && r.HullMark is not null))
        {
            var bag = r.HullMark!;
            if (!IsInstanceValid(bag)) { r.HullMark = null; continue; }
            if (r.Beaten) { bag.QueueFree(); r.HullMark = null; continue; }
            if (_fight == r) bag.Stats.Heal(1e9);
            else if (bag.State == EnemyState.Dead || bag.Stats.Health <= 0) { r.HullMark = null; BroughtDown(r); continue; }
            bag.GlobalPosition = r.GlobalTransform * new Vector3(0, RoverShip.BagHeight, -0.6f);
        }
    }

    /// <summary>Her gas-bag's in ribbons: she's coming down, and the captain's chest is the hero's.</summary>
    void BroughtDown(RoverShip r)
    {
        var (crowns, goods) = r.Rover.Chest(_lootRng);
        _player.Crowns += crowns;
        Take(goods);
        _sea.Repelled++;
        Reckon(r.Rover);
        r.Drift();
        var list = string.Join(", ", goods.Select(g => $"{g.N} {Items.Get(g.Id)?.Name ?? g.Id}"));
        _hud.Toast($"{Capital(r.Rover.Ship)}'s gas-bag is in ribbons, and she's going down, {r.Rover.Captain} and {r.Rover.Crew} with her. Their chest goes over her side as she heels, and it's yours: {crowns} crowns, and {list}.", 10);
        Sound.Ui("coin", -2);
        Save();
    }

    RoverShip PutOutRover(Vector3 at, SeaRover rover, float yaw)
    {
        var ship = new RoverShip(this, rover) { Called = rover.Ship, Moored = true };
        AddChild(ship);
        ship.GlobalPosition = rover.Aloft ? at : at with { Y = (float)WorldGen.WaterLevel };
        if (rover.Aloft)
        {
            // Her gas-bag, as something to shoot at: it rides with her, does nothing, and is seen only by its name and what's left of it.
            var bag = Enemy.Create(Bestiary.Get("sky_hull"), at + Vector3.Up * RoverShip.BagHeight, rover.Danger, look: "townsfolk");
            bag.Stats.Name = $"{Capital(rover.Ship)}'s gas-bag";
            bag.Carried = true;
            AddEnemy(bag);
            bag.Figure.Visible = false;
            bag.HoldAloft();
            bag.RefreshPlate();
            ship.HullMark = bag;
        }
        ship.Rotation = new Vector3(0, yaw, 0);
        ship.Goal = RoverGoal(ship);
        _rovers.Add(ship);
        return ship;
    }

    /// <summary>Somewhere for a roaming ship to make for: deep water a few hundred metres off, along the coast or out to sea.</summary>
    public Vector3 RoverGoal(RoverShip ship)
    {
        for (var tries = 0; tries < 16; tries++)
        {
            var a = _lootRng.NextDouble() * Math.Tau;
            var to = ship.GlobalPosition + new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * (float)(150 + _lootRng.NextDouble() * 200);
            if (ship.Aloft || DeepWater(to)) return to;
        }
        return ship.GlobalPosition - ship.GlobalTransform.Basis.Z * 100;
    }

    /// <summary>Where a chasing ship steers: for the hero's ship while she's far, then for the place alongside her.</summary>
    public Vector3 Quarry(RoverShip r)
    {
        // An airship after the skyboat keeps her guns' length off her beam: there's nothing of her to lay alongside.
        if (r.Aloft && _skyboat is { Aboard: true } boat && IsInstanceValid(boat) && !OnOwnShip)
            return Flat(r.GlobalPosition, boat.GlobalPosition) > 45 ? boat.GlobalPosition : r.GlobalPosition - r.GlobalTransform.Basis.Z * 30;
        if (_atSea is { UnderWay: true, HeroAboard: true } crewed) // a crew's ship, with the hero aboard her
        {
            if (Flat(r.GlobalPosition, crewed.GlobalPosition) > 70)
            {
                r.Side = (r.GlobalPosition - crewed.GlobalPosition).Dot(crewed.GlobalTransform.Basis.X) >= 0 ? 1 : -1;
                return crewed.GlobalPosition;
            }
            return crewed.AlongsideOf(r.Side);
        }
        if (_vessel is not { } ship || !IsInstanceValid(ship)) return r.GlobalPosition;
        if (Flat(r.GlobalPosition, ship.GlobalPosition) > 60)
        {
            r.Side = (r.GlobalPosition - ship.GlobalPosition).Dot(ship.GlobalTransform.Basis.X) >= 0 ? 1 : -1;
            return ship.GlobalPosition;
        }
        return AlongsideOf(ship, r.Side);
    }

    /// <summary>How high a chasing airship wants to be: level with whoever she's after.</summary>
    public float QuarryHeight(RoverShip r) =>
        _skyboat is { Aboard: true } boat && IsInstanceValid(boat) && !OnOwnShip ? boat.GlobalPosition.Y - 3
        : _vessel is { } ship && IsInstanceValid(ship) ? ship.GlobalPosition.Y : r.GlobalPosition.Y;

    static Vector3 AlongsideOf(OwnVessel ship, int side) => ship.GlobalPosition + ship.GlobalTransform.Basis.X.Normalized() * side * Alongside;

    // ---- boarding ---------------------------------------------------------------------------------------------

    /// <summary>She's alongside: grapples in, and her whole crew come over the rail, her captain at their head.</summary>
    void Grapple(RoverShip r, OwnVessel ship)
    {
        r.Now = RoverShip.Doing.Grappled;
        r.GlobalPosition = AlongsideOf(ship, r.Side) with { Y = r.Aloft ? ship.GlobalPosition.Y : (float)WorldGen.WaterLevel };
        r.Rotation = new Vector3(0, ship.Rotation.Y, 0);
        if (ship.Aboard) // the hero's off the wheel to meet them, and the company with them
        {
            ship.Aboard = false;
            _player.StandUp(ship.BesideWheel);
            CrewAtEase();
            ShipShopUnderWay(false);
        }
        ship.Halt();
        (_sea.ShipX, _sea.ShipZ) = (ship.GlobalPosition.X, ship.GlobalPosition.Z); // she lies here now: off the wheel or not, she's not to be drawn back at her old mooring
        _sea.Damage(Knocks.Grapple);
        StartFight(r, ship);
        _hud.Toast($"Grapples! {Capital(r.Rover.Ship)} is alongside, and {r.Rover.Crew} are coming over the rail with {r.Rover.Captain} at their head. All hands!", 8);
        Save();
    }

    /// <summary>The fight's on with this ship's crew: they're out as fighters, and leap across to the hero's deck if told to.</summary>
    void StartFight(RoverShip r, OwnVessel? leapTo)
    {
        _fight = r;
        if (_vessel is { } own && IsInstanceValid(own)) own.Grappled = true;
        if (r.CrewOut) return;
        r.CrewOut = true;
        r.HideFigures();
        for (var i = 0; i < r.Rover.Hands; i++)
        {
            var e = Enemy.Create(Bestiary.Get(i == 0 ? r.Rover.CaptainKind : r.Rover.HandKind), r.Station(i) + Vector3.Up * 0.2f, r.Rover.Danger);
            if (i == 0) e.Stats.Name = r.Rover.Captain;
            e.Roam = 6;
            AddEnemy(e);
            _rovingCrew.Add(e);
            _astray[e] = 0;
            if (leapTo is not null) LeapAcross(e, leapTo, i);
            else e.Provoke(_player);
        }
    }

    /// <summary>Over the rail and across the gap, onto the other ship's deck, and at whoever's there.</summary>
    void LeapAcross(Enemy e, OwnVessel to, int n)
    {
        Vector3[] spots = [.. OwnVessel.HandSpots, .. OwnVessel.CrewSpots];
        var land = to is RoverShip r ? r.Station(1 + n % (RoverShip.Stations.Length - 1)) : to.GlobalTransform * spots[n % spots.Length];
        land += Vector3.Up * 0.3f;
        var from = e.GlobalPosition;
        e.Carried = true;
        var leap = e.CreateTween();
        leap.TweenInterval(0.12 * n);
        leap.TweenMethod(Callable.From<float>(t =>
        {
            if (!IsInstanceValid(e)) return;
            e.GlobalPosition = from.Lerp(land, t) + Vector3.Up * Mathf.Sin(t * Mathf.Pi) * 2.2f;
        }), 0f, 1f, 0.7);
        leap.TweenCallback(Callable.From(() =>
        {
            if (!IsInstanceValid(e)) return;
            e.Carried = false;
            e.ResetPhysicsInterpolation();
            e.Wander(land);
            e.Provoke(_player);
            _astray[e] = 0;
        }));
    }

    /// <summary>E alongside one of them: over her rail and onto her deck, the company with you, and at her crew.</summary>
    void BoardRover(RoverShip r)
    {
        if (_vessel is not { } ship || !IsInstanceValid(r) || _player.Mount is not null) return;
        if (ship.Aboard)
        {
            ship.Aboard = false;
            _player.StandUp(r.DeckSpot);
            ShipShopUnderWay(false);
        }
        ship.Halt();
        (_sea.ShipX, _sea.ShipZ) = (ship.GlobalPosition.X, ship.GlobalPosition.Z); // left where she lies while the hero's on the other deck
        CrewAtEase();
        if (r.Now is not RoverShip.Doing.Grappled) r.Now = RoverShip.Doing.Held;
        var fresh = !r.CrewOut;
        StartFight(r, null);
        _player.GlobalPosition = r.DeckSpot;
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        CrewTo(r.DeckSpot, r); // and your company with you
        _hud.Toast(fresh ? $"Over the rail and onto {r.Rover.Ship}'s deck! {r.Rover.Captain} and {r.Rover.Crew} come at you." : $"Over the rail onto {r.Rover.Ship}!", 7);
    }

    /// <summary>The boarding fight, a frame at a time: holes in the hero's hull, the fight following the hero from deck to deck, and how it ends.</summary>
    void TendBoarding(double delta)
    {
        if (_fight is not { } r) return;
        foreach (var e in _rovingCrew.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead && !e.Carried && e.Swimming).ToList())
            e.QueueFree(); // over the side, and gone in the swell
        // In the air there's no swell to take them: whoever goes over the side is gone, a long way down.
        if (IsInstanceValid(r) && r.Aloft)
            foreach (var e in _rovingCrew.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead && !e.Carried && e.GlobalPosition.Y < r.GlobalPosition.Y - 8).ToList())
                e.QueueFree();
        _rovingCrew.RemoveAll(e => !IsInstanceValid(e) || e.State == EnemyState.Dead || e.IsQueuedForDeletion());
        if (!IsInstanceValid(r)) { EndFight(); return; }
        var ship = _vessel is { } v && IsInstanceValid(v) ? v : null;
        if (r.Now == RoverShip.Doing.Grappled && ship is not null)
        {
            r.GlobalPosition = AlongsideOf(ship, r.Side) with { Y = ship.GlobalPosition.Y };
            r.Rotation = new Vector3(0, ship.Rotation.Y, 0);
        }
        if (_player.Downed) { Plundered(r); return; }
        if (_rovingCrew.Count == 0) { Victory(r); return; }
        // Boarders on her deck hack at her rigging and hole her, as they do on a voyage.
        var aboard = ship is null ? 0 : _rovingCrew.Count(e => ship.OnDeck(e.GlobalPosition));
        if (aboard > 0) _sea.Damage(aboard * Knocks.BoarderHarm * delta);
        // The hero's crossed to the other deck: whoever's left behind comes leaping after them.
        OwnVessel? heroOn = ship is not null && ship.OnDeck(_player.GlobalPosition) ? ship : r.OnDeck(_player.GlobalPosition) ? r : null;
        if (heroOn is null) return;
        var n = 0;
        foreach (var e in _rovingCrew.Where(e => !e.Carried).ToList())
        {
            OwnVessel? on = ship is not null && ship.OnDeck(e.GlobalPosition) ? ship : r.OnDeck(e.GlobalPosition) ? r : null;
            if (on is null || on == heroOn) { _astray[e] = 0; continue; }
            if ((_astray[e] = _astray.GetValueOrDefault(e) + delta) > 1.5) LeapAcross(e, heroOn, n++);
        }
    }

    /// <summary>What's thought of beating a crew at sea: well of it, unless they were the company's marines, which is a price on your head.</summary>
    void Reckon(SeaRover rover)
    {
        if (rover.Lawless) { _standing.Good(2, $"beat {rover.Crew} at sea"); return; }
        _standing.Evil(3, $"cut down {rover.Crew} at sea");
        _standing.Wanted(SeaRover.MarineBounty);
        SyncOutlaw();
        _hud.Toast($"That was a company ship, and it'll be known who did it: {SeaRover.MarineBounty} crowns on your head ({_standing.Bounty} in all). Every patrol on the water will be looking for you.", 9);
    }

    // ---- the company's patrols, and the crews they hunt ---------------------------------------------------------

    readonly List<(RoverShip Patrol, RoverShip Prey, double Until)> _seaFights = [];

    /// <summary>A patrol has run a lawless crew's ship down and laid her aboard: the two of them lie locked together and fight it out.</summary>
    public void ShipsEngage(RoverShip patrol, RoverShip prey)
    {
        if (!IsInstanceValid(prey) || !prey.Free || prey == _fight || prey == _atSea?.Rover) { (patrol.Mark, patrol.Now) = (null, RoverShip.Doing.Roaming); return; }
        (patrol.Now, prey.Now, patrol.Mark) = (RoverShip.Doing.Fighting, RoverShip.Doing.Fighting, prey);
        _seaFights.Add((patrol, prey, _clock + SeaRover.PatrolFight));
        if (Flat(patrol.GlobalPosition, _player.GlobalPosition) < 450)
            _hud.Toast($"Gunsmoke on the water: {patrol.Rover.Ship} has laid {prey.Rover.Ship} aboard, and the company's marines are over her rail at {prey.Rover.Crew}.", 7);
    }

    /// <summary>
    /// Once a second: each patrol with nothing better to do goes for the nearest lawless crew's ship in sight of her, and
    /// the fights between them are settled: more often than not it's the marines who win, and the loser's left drifting.
    /// </summary>
    void SeaFights()
    {
        foreach (var (patrol, prey, until) in _seaFights.ToList())
        {
            var (here, there) = (IsInstanceValid(patrol) && patrol.Now == RoverShip.Doing.Fighting, IsInstanceValid(prey) && prey.Now == RoverShip.Doing.Fighting);
            if (here && there && _clock < until) continue;
            _seaFights.RemoveAll(f => f.Patrol == patrol && f.Prey == prey);
            if (here) (patrol.Mark, patrol.Now) = (null, RoverShip.Doing.Roaming);
            if (there) prey.Now = RoverShip.Doing.Roaming;
            if (!here || !there) continue; // one of them's gone: the other goes about her business
            var (won, lost) = _lootRng.Chance(SeaRover.PatrolWins) ? (patrol, prey) : (prey, patrol);
            lost.Drift();
            won.Goal = RoverGoal(won);
            if (lost.Rover.Lawless && PirateCrew.Get(lost.Rover.PirateCrewId) is { } crew) _sea.Break(crew, _guilds.PlaySeconds);
            if (Flat(won.GlobalPosition, _player.GlobalPosition) < 450)
                _hud.Toast(won == patrol ? $"{Capital(prey.Rover.Ship)} strikes: the company's marines have {prey.Rover.Captain} in irons, and leave her ship to sink."
                    : $"{Capital(prey.Rover.Ship)} has beaten the patrol off: {patrol.Rover.Ship} is left drifting, and {prey.Rover.Crew} are still out here.", 7);
        }
        foreach (var patrol in _rovers.Where(r => IsInstanceValid(r) && !r.Rover.Lawless && r.Now == RoverShip.Doing.Roaming && r != _fight))
        {
            var prey = _rovers.Where(r => IsInstanceValid(r) && r.Rover.Lawless && r.Free && r != _fight && r != _atSea?.Rover && !_rovers.Any(o => o != patrol && o.Mark == r))
                .OrderBy(r => Flat(r.GlobalPosition, patrol.GlobalPosition)).FirstOrDefault();
            if (prey is null || Flat(prey.GlobalPosition, patrol.GlobalPosition) > SeaRover.PatrolSees) continue;
            (patrol.Mark, patrol.Now) = (prey, RoverShip.Doing.Hunting);
        }
    }

    /// <summary>
    /// A crew that boarded the ship the hero's on a voyage aboard, beaten on her deck: their captain's chest is the
    /// hero's, and their ship's left drifting astern. A named captain gets away in theirs, and leaves the price on
    /// their head behind.
    /// </summary>
    public void RoverBeatenOff(RoverShip r, bool slain)
    {
        _sea.Repelled++;
        if (Seas.Flag(r.Rover.FlagId) is { } f)
        {
            var first = !_sea.Humbled.Contains(f.Id);
            var price = _sea.Humble(f);
            _player.Crowns += price;
            if (first) Take([(f.Loot, 1)]);
            if (IsInstanceValid(r)) r.Now = RoverShip.Doing.Leaving;
            _hud.Toast($"{(slain ? "" : f.Escape + " ")}{(first ? $"The price on {f.Captain}: {price} crowns, and {Items.Get(f.Loot)!.Name} left behind on your deck." : $"+{price} crowns.")}", 12);
        }
        else
        {
            var (crowns, goods) = r.Rover.Chest(_lootRng);
            _player.Crowns += crowns;
            Take(goods);
            if (PirateCrew.Get(r.Rover.PirateCrewId) is { } crew) _sea.Break(crew, _guilds.PlaySeconds); // and that crew keeps its head down a while
            Reckon(r.Rover);
            if (IsInstanceValid(r)) r.Drift();
            var list = string.Join(", ", goods.Select(g => $"{g.N} {Items.Get(g.Id)?.Name ?? g.Id}"));
            _hud.Toast($"Beaten off! {r.Rover.Captain} is down, and {r.Rover.Crew} with them. The captain's chest is yours: {crowns} crowns, and {list}. {Capital(r.Rover.Ship)} is left drifting astern.", 10);
        }
        Sound.Ui("coin", -2);
        Save();
    }

    /// <summary>The captain and the crew are down: the captain's chest is the hero's, and the ship is left to drift.</summary>
    void Victory(RoverShip r)
    {
        var (crowns, goods) = r.Rover.Chest(_lootRng);
        _player.Crowns += crowns;
        Take(goods);
        if (PirateCrew.Get(r.Rover.PirateCrewId) is { } crew) _sea.Break(crew, _guilds.PlaySeconds); // and that crew keeps its head down a while
        _sea.Repelled++;
        Reckon(r.Rover);
        r.Drift();
        EndFight();
        var list = string.Join(", ", goods.Select(g => $"{g.N} {Items.Get(g.Id)?.Name ?? g.Id}"));
        _hud.Toast($"{r.Rover.Captain} is down, and {r.Rover.Crew} with them. The captain's chest is yours: {crowns} crowns, and {list}. {Capital(r.Rover.Ship)} is left drifting: E on her deck, or alongside her, to take her as a prize before she goes down.", 12);
        Sound.Ui("coin", -2);
        Save();
    }

    // ---- prizes ----------------------------------------------------------------------------------------------------

    /// <summary>
    /// E on a beaten ship, or alongside her: her armoury's stripped for the hero (the first time), and what's to be done
    /// with her. Put a prize crew aboard (the hands off her who'd sooner sign on than swim) and she's a ship of the
    /// fleet, sailing herself home with her hold, which is sold when she's in and the crowns sent to the hero; or sell her
    /// where she lies to the prize court, her hold with her; or leave her to go down.
    /// </summary>
    void PrizeTalk(RoverShip r)
    {
        if (!IsInstanceValid(r) || !r.Beaten || r.Claimed) return;
        var name = Capital(r.Rover.Ship);
        var armoury = "";
        if (r.PrizeHold is null)
        {
            r.PrizeHold = r.Rover.Hold(_lootRng);
            r.PrizeHull = SeaBook.PrizeHull(_lootRng);
            r.PrizeCoin = r.Rover.Plunder(_lootRng);
            var a = Loot.Roll(r.Rover.CaptainKind, _lootRng);
            var b = Loot.Roll(r.Rover.HandKind, _lootRng);
            var items = a.Items.Concat(b.Items).ToList();
            var coin = a.Crowns + b.Crowns;
            Take(items);
            _player.Crowns += coin;
            if (items.Count > 0 || coin > 0)
            {
                armoury = $" In her arms locker and the mates' bunks: {Loot.Describe(items)}{(coin > 0 ? $"{(items.Count > 0 ? ", " : "")}{coin} crowns" : "")}. It's yours.";
                Sound.Ui("pickup", -4);
            }
            Save();
        }
        var size = r.Rover.PrizeSize;
        var hull = SeaBook.Hulls[size];
        var dock = new HomeDock(_city);
        var holdWorth = r.PrizeHold.Sum(g => dock.Pays(g.Key) * g.Value);
        var price = SeaBook.PrizePrice(size, r.PrizeHull) + holdWorth + r.PrizeCoin;
        var hold = string.Join(", ", r.PrizeHold.Where(g => g.Value > 0).Select(g => $"{g.Value} {g.Key.ToString().ToLowerInvariant()}"));
        var options = new List<(string, Action)>();
        if (_sea.FleetRoom)
            options.Add(($"Put a prize crew aboard: she's mine. ({SeaBook.HandsFor(size)} of her hands sign on; she sails herself home to the harbour and joins your fleet)", () => KeepPrize(r)));
        options.Add(($"Sell her to the prize court. ({price} crowns, her hold and strongbox with her)", () => SellPrize(r, price)));
        options.Add(("Leave her to go down.", () => _hud.EndTalk()));
        _hud.Talk(name, $"{name}, a {hull.Name} that was {r.Rover.Crew}'s, her hull at {r.PrizeHull:0}%. In her hold: {(hold.Length > 0 ? hold : "nothing")} (about {holdWorth} crowns at the Exchange), and a strongbox below decks with {r.PrizeCoin} crowns in it.{armoury}"
            + (_sea.FleetRoom ? "" : $" There's no berth for her in the harbour: your fleet's full ({SeaBook.MostFleet} ships)."), [.. options]);
    }

    /// <summary>She's the hero's: a prize crew aboard, and she makes sail for home.</summary>
    void KeepPrize(RoverShip r)
    {
        var sailFor = Flat(r.GlobalPosition, Main.ShipBerth) / 6.0;
        if (_sea.TakePrize(r.Rover, r.PrizeHold ?? [], r.PrizeCoin, r.PrizeHull, _guilds.PlaySeconds, sailFor) is not { } f) { _hud.Toast("There's no berth for her: your fleet's full.", 5); return; }
        Claim(r);
        _hud.Toast($"{f.Name} is yours. {f.Hands} of her hands sign on rather than swim, and she makes sail for Tristinwold with her hold and strongbox. When she's in, her hold goes to the Exchange, her hull's mended out of the takings, and the rest comes to you; then she's tied up with your fleet, a {SeaBook.Hulls[f.Size].Name}, to sail, send trading, or sell at Osric's yard.", 12);
        Sound.Ui("quest", -6);
        Save();
    }

    /// <summary>Sold where she lies: the prize court's agent pays on word, and a prize crew takes her in.</summary>
    void SellPrize(RoverShip r, int price)
    {
        _player.Crowns += price;
        Claim(r);
        _hud.Toast($"Sold to the prize court: {price} crowns are yours. A prize crew takes {r.Rover.Ship} in to Tristinwold.", 8);
        Sound.Ui("coin", -2);
        Save();
    }

    void Claim(RoverShip r)
    {
        _hud.EndTalk();
        r.Claimed = true;
        r.Now = RoverShip.Doing.Leaving;
        if (r.OnDeck(_player.GlobalPosition)) GoAboard(); // back over to your own deck before she sails
    }

    /// <summary>The hero's down on their own deck: the boarders strip her hold and cast off.</summary>
    void Plundered(RoverShip r)
    {
        ClearRovingCrew();
        _sea.Hold.Clear();
        if (IsInstanceValid(r)) r.Now = RoverShip.Doing.Leaving;
        EndFight();
        if (!r.Rover.Lawless && _standing.Bounty > 0)
        {
            var bounty = _standing.Bounty;
            _standing.Bounty = 0; // collected: the company has what it wanted
            SyncOutlaw();
            _hud.Toast($"The marines have you. {r.Rover.Captain} takes your cargo against the {bounty} crowns on your head, calls it paid, casts off the grapples and stands away.", 10);
            return;
        }
        _hud.Toast($"{r.Rover.Crew} strip your hold while you lie on the deck, cut their grapples and stand away.", 9);
    }

    void EndFight()
    {
        _fight = null;
        _astray.Clear();
        if (_vessel is { } own && IsInstanceValid(own)) own.Grappled = false;
    }

    void ClearRovingCrew()
    {
        foreach (var e in _rovingCrew.Where(IsInstanceValid)) e.QueueFree();
        _rovingCrew.Clear();
    }

    /// <summary>E aboard: lay alongside one of them and board her, or from her deck cross back to your own.</summary>
    (string Verb, Action Act)? RoverAction(Vector3 pos)
    {
        if (_vessel is not { } ship || !IsInstanceValid(ship)) return null;
        if (AboardShip || ship.OnDeck(pos))
        {
            var near = _rovers.Where(r => IsInstanceValid(r) && !r.Beaten && r.Now != RoverShip.Doing.Leaving).MinBy(r => Flat(r.GlobalPosition, ship.GlobalPosition));
            if (near is not null && Flat(near.GlobalPosition, ship.GlobalPosition) < BoardReach && Mathf.Abs(near.GlobalPosition.Y - ship.GlobalPosition.Y) < 2)
                return ($"board {near.Rover.Ship}", () => BoardRover(near));
            var prize = _rovers.Where(r => IsInstanceValid(r) && r.Beaten && !r.Claimed && r.Drifted < RoverShip.Sinks).MinBy(r => Flat(r.GlobalPosition, ship.GlobalPosition));
            if (prize is not null && Flat(prize.GlobalPosition, ship.GlobalPosition) < BoardReach + 4) return ($"take {prize.Rover.Ship} as a prize", () => PrizeTalk(prize));
            return null;
        }
        if (RoverUnder(pos) is { Beaten: true, Claimed: false } taken && taken.Drifted < RoverShip.Sinks) return ($"take {taken.Rover.Ship} as a prize", () => PrizeTalk(taken));
        if (RoverUnder(pos) is { } under && Flat(under.GlobalPosition, ship.GlobalPosition) < 30) return ($"cross back to {_sea.ShipName}", GoAboard);
        return null;
    }

    // ---- knocks and wrecks --------------------------------------------------------------------------------------

    /// <summary>The hero's ship ran onto a shoal, a pier or a hillside (see <see cref="OwnVessel"/>): the faster, the worse.</summary>
    public void RanAground(OwnVessel ship, float speed)
    {
        var harm = Knocks.Aground(speed);
        if (ship != _vessel || harm <= 0) return;
        _sea.Damage(harm);
        _hud.Toast($"She strikes hard, and you hear her timbers go. {Capital(_sea.ShipName)}'s hull is at {_sea.Hull:0}%.", 5);
    }

    /// <summary>The skyboat came down hard, or ran into a hillside (see <see cref="Skyboat"/>).</summary>
    public void SkyLanded(float falling, float skidding)
    {
        var harm = Knocks.Landing(falling, skidding);
        if (!AboardSkyboat || harm <= 0) return;
        _sea.KnockSky(harm);
        _hud.Toast($"The skyboat comes down hard: her hull's at {_sea.SkyHull:0}%.", 5);
    }

    /// <summary>A frame's knocks: the hero's ship running into another, and what happens when a hull's gone.</summary>
    void TendKnocks()
    {
        if (_vessel is { } ship && IsInstanceValid(ship) && Mathf.Abs(ship.Way) > 3)
        {
            var bow = ship.GlobalPosition - ship.GlobalTransform.Basis.Z.Normalized() * 8.5f * Mathf.Sign(ship.Way);
            foreach (var r in _rovers.Where(IsInstanceValid))
            {
                var l = r.ToLocal(bow);
                if (Mathf.Abs(l.X) > 2.3f || l.Z < -9 || l.Z > 6.5f || Mathf.Abs(bow.Y - r.GlobalPosition.Y) > 3) continue;
                var speed = Mathf.Abs(ship.Way);
                _sea.Damage(Knocks.Ram(speed));
                ship.Halt();
                ship.GlobalPosition += ship.GlobalTransform.Basis.Z.Normalized() * 1.5f * Mathf.Sign(ship.Way); // and she rebounds
                if (!r.Beaten && r.Now == RoverShip.Doing.Roaming) r.Now = RoverShip.Doing.Chasing;
                _hud.Toast($"You run into {r.Rover.Ship}, with a crack you feel through your boots. {Capital(_sea.ShipName)}'s hull is at {_sea.Hull:0}%.", 5);
                break;
            }
        }
        if (_atSea is null && _sea.OwnShip && _sea.Hull <= 0 && _vessel is { } holed && IsInstanceValid(holed) && (OnOwnShip || _fight is not null))
        {
            if (holed.GlobalPosition.Y > OwnVessel.Floor(holed.GlobalPosition) + 1) CrashShip(holed);
            else Wreck(holed);
        }
        if (_sea.Skyboat && _skyboat is { Aboard: true } boat && _sea.SkyHull <= 0) CrashSkyboat(boat);
        // Chasers that have caught her up lay themselves alongside.
        if (_fight is null && _vessel is { } mine && IsInstanceValid(mine) && (OutAtSea(mine) || InTheAir(mine)) && OnOwnShip)
            foreach (var r in _rovers.Where(r => IsInstanceValid(r) && r.Now == RoverShip.Doing.Chasing && r.Aloft == InTheAir(mine)))
                if (Flat(r.GlobalPosition, AlongsideOf(mine, r.Side)) < 5 && (!r.Aloft || Mathf.Abs(r.GlobalPosition.Y - mine.GlobalPosition.Y) < 4)) { Grapple(r, mine); break; }
        // And the same with a crew's ship the hero's aboard on a voyage: it's her crew's fight, and the hero's with them (see AtSea).
        if (_fight is null && _atSea is { UnderWay: true, HeroAboard: true, FairGame: true } crewed)
            foreach (var r in _rovers.Where(r => IsInstanceValid(r) && r.Now == RoverShip.Doing.Chasing))
                if (Flat(r.GlobalPosition, crewed.AlongsideOf(r.Side)) < 9)
                {
                    crewed.Grappled(r);
                    _hud.Toast(Seas.Flag(r.Rover.FlagId) is { } named ? $"{named.Hail}. All hands!"
                        : $"Grapples! {Capital(r.Rover.Ship)} is alongside, and {r.Rover.Crew} are coming over the rail with {r.Rover.Captain} at their head. All hands!", 8);
                    break;
                }
    }

    /// <summary>
    /// Holed to the waterline at sea: her crew keep her afloat, the harbour's boats tow her home to her berth, and the
    /// hero's put ashore at the harbour, the company with them. The cargo's gone.
    /// </summary>
    void Wreck(OwnVessel ship)
    {
        var taker = _fight;
        ClearRovingCrew();
        if (taker is not null && IsInstanceValid(taker)) taker.Now = RoverShip.Doing.Leaving;
        EndFight();
        var ashore = HarbourPost + new Vector3(2, 0, 6);
        if (_player.Seat is not null) _player.StandUp(ashore);
        ship.Aboard = false;
        _sea.Wreck(ShipBerth.X, ShipBerth.Z);
        ship.QueueFree();
        _vessel = null;
        Ashore(ashore);
        CrewTo(_player.GlobalPosition, null);
        ShipShopUnderWay(false);
        _hud.Toast($"{Capital(_sea.ShipName)} is going down by the head. A fishing boat takes you off, and the harbour's boats tow her home to her berth, holed and empty ({_sea.Hull:0}%). Osric can mend her.", 10);
        Save();
    }

    /// <summary>A flying ship with nothing left of her hull: she comes down where she is, hard, and everyone aboard feels it.</summary>
    void CrashShip(OwnVessel ship)
    {
        ship.Halt();
        ship.GlobalPosition = ship.GlobalPosition with { Y = OwnVessel.Floor(ship.GlobalPosition) };
        _sea.CrashLand(skyboat: false);
        (_sea.ShipX, _sea.ShipZ) = (ship.GlobalPosition.X, ship.GlobalPosition.Z);
        if (ship.Aboard)
        {
            ship.Aboard = false;
            _player.StandUp(ship.BesideWheel);
            CrewAtEase();
        }
        var hurt = Knocks.CrashHurt(_player.Stats.Health, _player.Stats.MaxHealth);
        _player.Stats.Lose(hurt);
        _hud.Toast($"{Capital(_sea.ShipName)} comes down out of the sky like a dropped plate. You pick yourself up off her deck ({hurt:0} damage); she's at {_sea.Hull:0}%.", 9);
        Save();
    }

    /// <summary>The skyboat with nothing left of her hull: down she comes where she is, and throws the hero out.</summary>
    void CrashSkyboat(Skyboat boat)
    {
        boat.SetDown();
        _sea.CrashLand(skyboat: true);
        LeaveSkyboat();
        var hurt = Knocks.CrashHurt(_player.Stats.Health, _player.Stats.MaxHealth);
        _player.Stats.Lose(hurt);
        _hud.Toast($"The skyboat's gas-bag splits and she comes down hard, and throws you out ({hurt:0} damage). She's at {_sea.SkyHull:0}%: patch her with planks, or have Osric mend her.", 9);
        Save();
    }

    // ---- the hull bar, and mending ------------------------------------------------------------------------------

    /// <summary>The hull bar while the hero's aboard anything that floats or flies: a voyage's ship, their own, the skyboat.</summary>
    void ShowHullBar()
    {
        if (_atSea is not null) _hud.ShowHull(_sea.Hull, Capital(_sea.Outlaw ? _sea.Sworn.Ship : _sea.Ship));
        else if (_sea.OwnShip && (OnOwnShip || _fight is not null)) _hud.ShowHull(_sea.Hull, Capital(_sea.ShipName));
        else if (AboardSkyboat) _hud.ShowHull(_sea.SkyHull, "The skyboat");
        else _hud.ShowHull(null);
    }

    /// <summary>What Osric does for the skyboat, beside the ship.</summary>
    IEnumerable<(string, Action)> SkyMends(Person master)
    {
        if (!_sea.Skyboat || _sea.SkyHull >= 100) yield break;
        var cost = SeaBook.MendCost(_sea.SkyHull);
        yield return ($"Mend the skyboat. ({cost} crowns; she's at {_sea.SkyHull:0}%)", () =>
        {
            if (_player.Crowns < cost) { Say(master, $"{cost} crowns, or patch her yourself."); return; }
            _player.Crowns -= cost;
            _sea.SkyHull = 100;
            Say(master, "A new strake in her and the bag stitched. She'll fly.");
            Save();
        });
    }

    /// <summary>Planks from the pack, nailed over the holes: the ship's (aboard or close by, or on a voyage) and the skyboat's.</summary>
    IEnumerable<(string, Action)> HullPack()
    {
        var planks = _player.Pack.Count("plank");
        if (planks == 0) yield break;
        var nearShip = OnOwnShip || _vessel is { } v && IsInstanceValid(v) && _player.GlobalPosition.DistanceTo(v.GlobalPosition) < 14;
        if (_sea.Hull < 100 && (_atSea is not null || _sea.OwnShip && nearShip))
            yield return ($"Patch {(_atSea is not null ? _sea.Outlaw ? _sea.Sworn.Ship : _sea.Ship : _sea.ShipName)}'s hull with a plank ({planks}; she's at {_sea.Hull:0}%)", () => Patch(skyboat: false));
        if (_sea.Skyboat && _sea.SkyHull < 100 && _skyboat is { } b && _player.GlobalPosition.DistanceTo(b.GlobalPosition) < 8)
            yield return ($"Patch the skyboat with a plank ({planks}; she's at {_sea.SkyHull:0}%)", () => Patch(skyboat: true));
    }

    void Patch(bool skyboat)
    {
        _hud.EndTalk();
        if ((skyboat ? _sea.SkyHull : _sea.Hull) >= 100 || !_player.Pack.Take("plank")) return;
        _sea.Patch(skyboat);
        Sound.Ui("equip", -6);
        _hud.Toast(skyboat ? $"A plank nailed over the worst of it: the skyboat's at {_sea.SkyHull:0}%." : $"A plank nailed over the worst of it: she's at {_sea.Hull:0}%.", 4);
        Save();
    }

    // ---- what the sea sounds like ---------------------------------------------------------------------------------

    /// <summary>
    /// Whether it's the sea the hero hears: afloat (aboard anything on the water, or swimming out in it), or on the shore
    /// (down by the water with the sea a few strides off).
    /// </summary>
    (bool Afloat, bool Shore) SeaSounds(Vector3 pos)
    {
        if (_atSea is not null) return (true, false);
        var low = (float)WorldGen.WaterLevel + 2.5f;
        if (OnOwnShip && _vessel!.GlobalPosition.Y < low || RoverUnder(pos) is not null || AboardSkyboat && _skyboat!.GlobalPosition.Y < low) return (true, false);
        if (pos.Y > WorldGen.WaterLevel + 4) return (false, false); // up off the shore
        if (_world.Height(pos.X, pos.Z) < WorldGen.WaterLevel - 1.5) return (true, false); // out in the water
        foreach (var r in new[] { 10f, 22f })
            for (var a = 0; a < 8; a++)
            {
                var at = pos + new Vector3(Mathf.Cos(a * Mathf.Tau / 8), 0, Mathf.Sin(a * Mathf.Tau / 8)) * r;
                if (_world.Height(at.X, at.Z) < WorldGen.WaterLevel - 1.5) return (false, true);
            }
        return (false, false);
    }

    // ---- for the self-test ------------------------------------------------------------------------------------------

    public IReadOnlyList<RoverShip> RoversForTest => [.. _rovers.Where(IsInstanceValid)];
    public IReadOnlyList<Enemy> RovingCrewForTest => [.. _rovingCrew.Where(IsInstanceValid)];
    public RoverShip? FightForTest => _fight;
    public RoverShip PutOutRoverForTest(Vector3 at, SeaRover rover, float yaw) => PutOutRover(at, rover, yaw);
    public void WatchTheSeaForTest() => WatchTheSea();
    public RoverShip? PutOutAloftForTest(Vector3 about) => PutOutAloft(about);
    public string? RoverVerbForTest => RoverAction(_player.GlobalPosition)?.Verb;
    public void BoardRoverForTest(RoverShip r) => BoardRover(r);
    public void PrizeTalkForTest(RoverShip r) => PrizeTalk(r);
    public bool OnOwnShipForTest => OnOwnShip;
    public IEnumerable<string> HullPackForTest => HullPack().Select(o => o.Item1);
    public void PatchForTest(bool skyboat) => Patch(skyboat);
    public (bool Afloat, bool Shore) SeaSoundsForTest(Vector3 at) => SeaSounds(at);

    /// <summary>For the self-test: Osric's offer to mend the ship (or the skyboat), taken.</summary>
    public bool MendAtYardForTest(bool skyboat)
    {
        var osric = _townsfolk.FirstOrDefault(p => p.Npc.Id == Shipwright);
        if (osric is null) return false;
        var mend = YardWork(osric).FirstOrDefault(o => o.Item1.StartsWith(skyboat ? "Mend the skyboat" : $"Mend {_sea.ShipName}"));
        if (mend.Item2 is null) return false;
        mend.Item2();
        return true;
    }
}
