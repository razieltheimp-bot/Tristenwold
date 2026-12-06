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

    bool DeepWater(Vector3 at) => _world.Height(at.X, at.Z) < WorldGen.WaterLevel - 4 && !Brasswake.Blocks(at.X, at.Z);

    /// <summary>Once a second: the far ships let go, the lookouts' watch, and more ships put out while there's room.</summary>
    void WatchTheSea()
    {
        foreach (var r in _rovers.Where(r => r != _fight && Flat(r.GlobalPosition, _player.GlobalPosition) > SeaRover.LoseAt).ToList())
        {
            _rovers.Remove(r);
            r.QueueFree();
        }
        var ship = _vessel;
        var out_ = ship is not null && IsInstanceValid(ship) && OnOwnShip && _atSea is null && _indoors is null && _cave is null && OutAtSea(ship);
        foreach (var r in _rovers)
        {
            if (!out_ && r.Now == RoverShip.Doing.Chasing) r.Now = RoverShip.Doing.Roaming;
            if (!out_ || _fight is not null) continue;
            var far = Flat(r.GlobalPosition, ship!.GlobalPosition);
            if (r.Now == RoverShip.Doing.Roaming && far < SeaRover.Spots)
            {
                r.Now = RoverShip.Doing.Chasing;
                _hud.Toast($"A sail! {Capital(r.Rover.Ship)}, {r.Rover.Sort}: {r.Rover.Crew} under {r.Rover.Captain}, and she's coming about for you. Outrun her, or stand and fight!", 8);
            }
            else if (r.Now == RoverShip.Doing.Chasing && far > SeaRover.GivesUp)
            {
                r.Now = RoverShip.Doing.Roaming;
                _hud.Toast($"{Capital(r.Rover.Ship)} falls astern and gives up the chase.", 5);
            }
        }
        if (out_ && RoversRoam && _rovers.Count(r => !r.Beaten) < SeaRover.MostAbout) PutOut(ship!);
    }

    /// <summary>Another ship on the water, somewhere off in the deep water about the hero, if there's room for her.</summary>
    void PutOut(OwnVessel ship)
    {
        for (var tries = 0; tries < 12; tries++)
        {
            var a = _lootRng.NextDouble() * Math.Tau;
            var r = SeaRover.SpawnNear + _lootRng.NextDouble() * (SeaRover.SpawnFar - SeaRover.SpawnNear);
            var at = ship.GlobalPosition + new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * (float)r;
            if (!DeepWater(at) || !DeepWater(at + Vector3.Forward * 15) || !DeepWater(at + Vector3.Back * 15) || _rovers.Any(o => Flat(o.GlobalPosition, at) < SeaRover.Apart)) continue;
            var t = _guilds.PlaySeconds;
            var rover = SeaRover.Muster(_lootRng, _player.Hero.Level, new Vector2(at.X, at.Z).Length(), [.. _rovers.Select(o => o.Rover.PirateCrewId ?? "")], c => _sea.IsBroken(c, t));
            PutOutRover(at, rover, (float)(_lootRng.NextDouble() * Math.Tau));
            return;
        }
    }

    RoverShip PutOutRover(Vector3 at, SeaRover rover, float yaw)
    {
        var ship = new RoverShip(this, rover) { Called = rover.Ship, Moored = true };
        AddChild(ship);
        ship.GlobalPosition = at with { Y = (float)WorldGen.WaterLevel };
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
            if (DeepWater(to)) return to;
        }
        return ship.GlobalPosition - ship.GlobalTransform.Basis.Z * 100;
    }

    /// <summary>Where a chasing ship steers: for the hero's ship while she's far, then for the place alongside her.</summary>
    public Vector3 Quarry(RoverShip r)
    {
        if (_vessel is not { } ship || !IsInstanceValid(ship)) return r.GlobalPosition;
        if (Flat(r.GlobalPosition, ship.GlobalPosition) > 60)
        {
            r.Side = (r.GlobalPosition - ship.GlobalPosition).Dot(ship.GlobalTransform.Basis.X) >= 0 ? 1 : -1;
            return ship.GlobalPosition;
        }
        return AlongsideOf(ship, r.Side);
    }

    static Vector3 AlongsideOf(OwnVessel ship, int side) => ship.GlobalPosition + ship.GlobalTransform.Basis.X.Normalized() * side * Alongside;

    // ---- boarding ---------------------------------------------------------------------------------------------

    /// <summary>She's alongside: grapples in, and her whole crew come over the rail, her captain at their head.</summary>
    void Grapple(RoverShip r, OwnVessel ship)
    {
        r.Now = RoverShip.Doing.Grappled;
        r.GlobalPosition = AlongsideOf(ship, r.Side) with { Y = (float)WorldGen.WaterLevel };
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

    /// <summary>The captain and the crew are down: the captain's chest is the hero's, and the ship is left to drift.</summary>
    void Victory(RoverShip r)
    {
        var (crowns, goods) = r.Rover.Chest(_lootRng);
        _player.Crowns += crowns;
        Take(goods);
        if (PirateCrew.Get(r.Rover.PirateCrewId) is { } crew) _sea.Break(crew, _guilds.PlaySeconds); // and that crew keeps its head down a while
        _sea.Repelled++;
        _standing.Good(2, $"beat {r.Rover.Crew} at sea");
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
        if (_fight is null && _vessel is { } mine && IsInstanceValid(mine) && OutAtSea(mine) && OnOwnShip)
            foreach (var r in _rovers.Where(r => IsInstanceValid(r) && r.Now == RoverShip.Doing.Chasing))
                if (Flat(r.GlobalPosition, AlongsideOf(mine, r.Side)) < 5) { Grapple(r, mine); break; }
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
