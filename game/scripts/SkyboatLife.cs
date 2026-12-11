using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The skyboat's company and her helm: the hero's people and pets ride in her with them; the helm can be handed to an
/// apprentice (who'll take her to any place the hero's found, over the real country), or lashed to hold her course, while
/// the hero sits forward and looks about; her seat belts can come out, for anyone who'd sooner jump; and she has a swivel
/// gun at her rail, and a flame thrower at her bow if the yard's fitted one.
/// </summary>
public partial class Main
{
    /// <summary>Who of the company can take her helm: the one who rides in her with the hero, if they're an apprentice or a squire.</summary>
    Bond? SkyPilot() => SkyMate()?.Bond is { } b && PartyRules.IsApprentice(b) ? b : null;

    /// <summary>She's a lifeboat: besides the hero she holds this many, and the rest of the company follow below.</summary>
    public const int SkyboatHolds = 1;
    /// <summary>Whom the hero's said comes with them in her (a companion's name), if they've said.</summary>
    string? _skyMate;

    /// <summary>Those who could ride in her: everyone with the hero but what they'd ride themselves (a horse or a dragon doesn't fit in a lifeboat).</summary>
    IEnumerable<Enemy> SkyCouldRide() => _companions.Where(c => IsInstanceValid(c) && c.State != EnemyState.Dead && c != _player.Mount && c != _worn && c.Leader == _player && (c.Bond is null || !IsMount(c.Bond)));

    /// <summary>The one who does: whoever the hero's picked, or else an apprentice (who can take her helm), or else the first of the company.</summary>
    Enemy? SkyMate()
    {
        var could = SkyCouldRide().ToList();
        return could.FirstOrDefault(c => _skyMate is not null && c.Stats.Name == _skyMate)
            ?? could.FirstOrDefault(c => c.Bond is { Following: true } b && PartyRules.IsApprentice(b)) ?? could.FirstOrDefault();
    }

    /// <summary>Those who ride in her: the hero and one other, and that's her full.</summary>
    IEnumerable<Enemy> SkyRiders() => SkyMate() is { } mate ? [mate] : [];

    /// <summary>On the ground beside her: who comes along, when there's more than one who could.</summary>
    (string, Action)[] SkyMateOption(Action back)
    {
        var could = SkyCouldRide().ToList();
        if (could.Count < 2 || SkyMate() is not { } now) return [];
        return [($"She holds you and one other: {now.Stats.Name} comes. Take someone else", () =>
        {
            var next = could[(could.IndexOf(now) + 1) % could.Count];
            _skyMate = next.Stats.Name;
            _hud.Toast($"{next.Stats.Name} comes with you in her. The rest follow below, and catch you up when she's down.", 5);
            back();
        })];
    }

    /// <summary>Each frame she's carrying them: in their places along her boards, the one with the helm at the helm.</summary>
    public void SkyCrewAboard(Skyboat boat)
    {
        var pilot = boat.AtHelm ? null : SkyPilot();
        var i = 0;
        var riders = SkyRiders().ToList();
        // Anyone else who was in her (the hero's picked another) is out of her, and follows below.
        foreach (var c in _companions.Where(c => IsInstanceValid(c) && c.Carried && !riders.Contains(c))) c.Carried = false;
        foreach (var c in riders)
        {
            c.Carried = true;
            var helm = pilot is not null && c.Bond == pilot;
            var spots = boat.AtHelm ? Skyboat.CrewSpots : Skyboat.CrewSpotsRiding;
            c.GlobalPosition = boat.GlobalTransform * (helm ? Skyboat.PilotSpot : spots[i++ % spots.Length]);
            c.Rotation = new Vector3(0, boat.Rotation.Y + (helm ? 0 : i % 2 == 0 ? 0.5f : -0.5f), 0);
        }
        boat.Carrying = true;
    }

    /// <summary>Out of her, onto the ground beside her: those she was carrying, and nobody else.</summary>
    void SkyCrewDown(Skyboat boat)
    {
        var i = 0;
        foreach (var c in _companions.Where(c => IsInstanceValid(c) && c.Carried))
        {
            c.Carried = false;
            var spot = boat.GlobalPosition + boat.GlobalTransform.Basis.X * 2.6f + new Vector3(Mathf.Cos(i * 1.3f) * 2.2f, 0, Mathf.Sin(i * 1.3f) * 2.2f);
            c.GlobalPosition = spot with { Y = City.FloorAt(spot) + 0.4f };
            c.ResetPhysicsInterpolation();
            i++;
        }
        boat.Carrying = false;
    }

    /// <summary>E, aboard: down and nowhere to go, it's the step off; in the air, or with somewhere to go, what there is to do in her.</summary>
    (string Verb, Action Act) SkyAboardAction() => _skyboat is { Landed: true, Bound: null } ? ("step off the skyboat", LeaveSkyboat) : ("see to the skyboat", SkyMenu);

    void SkyMenu()
    {
        if (_skyboat is not { Aboard: true } boat) return;
        var pilot = SkyPilot();
        var up = boat.GlobalPosition.Y - Skyboat.Floor(boat.GlobalPosition);
        var options = new List<(string, Action)>();
        if (boat.AtHelm) options.Add((pilot is not null ? $"Give {pilot.Name} the helm, and sit forward (V)" : "Lash the helm, and sit forward (V)", () => { _hud.EndTalk(); ToggleSkyHelm(); }));
        else options.Add(("Take the helm yourself (V)", () => { _hud.EndTalk(); ToggleSkyHelm(); }));
        if (pilot is not null) options.Add(($"Have {pilot.Name} take her somewhere", SkyWhereTo));
        if (boat.Bound is not null) options.Add(("Never mind that: hold her as she goes", () => { boat.Bound = null; boat.Hold(); _hud.EndTalk(); }));
        if (boat.Landed) options.Add(("Step off", () => { _hud.EndTalk(); boat.Bound = null; LeaveSkyboat(); }));
        else if (!_sea.SkyBelts) options.Add(($"Jump over the side ({up:0} m down)", SkyJump));
        options.Add(SkyBeltsOption(SkyMenu));
        options.Add(("Back", _hud.EndTalk));
        _hud.Talk("Your skyboat", $"{(boat.Bound is { } b ? $"{boat.Pilot ?? "The lashed helm"} is taking her to {b.Name}. " : boat.AtHelm ? "You have the helm. " : $"{boat.Pilot ?? "The lashed helm"} has her, and holds her as she goes. ")}" +
            $"{up:0} m up, {_sea.SkyFuel:0} seconds of steam in her. The seat belts are {(_sea.SkyBelts ? "in" : "out")}. " +
            $"The left button fires her swivel gun where you look{(_sea.HasSkyFitting(SeaBook.FlameThrower) ? ", and the right throws fire from her bow" : "")}.", [.. options]);
    }

    (string, Action) SkyBeltsOption(Action back) => (_sea.SkyBelts ? "Take the seat belts out of her (then you can jump, in the air)" : "Put the seat belts back in her", () =>
    {
        _sea.SkyBelts = !_sea.SkyBelts;
        _hud.Toast(_sea.SkyBelts ? "Belted in again: nobody leaves her but on the ground." : "The belts are out. In the air, E and then over the side, whenever you like. It's your neck.", 5);
        Save();
        back();
    });

    /// <summary>V, aboard: the helm handed over (to an apprentice, or a lashing), or taken back.</summary>
    public void ToggleSkyHelm()
    {
        if (_skyboat is not { Aboard: true } boat) return;
        if (boat.AtHelm)
        {
            var pilot = SkyPilot();
            (boat.AtHelm, boat.Pilot, boat.Bound) = (false, pilot?.Name, null);
            boat.Hold();
            _hud.Toast(pilot is not null ? $"{pilot.Name} takes the helm and holds her as she goes. E to tell them where to take her; V and she's yours again."
                : "The helm's lashed: she holds her course and her height. V and she's yours again.", 7);
        }
        else
        {
            (boat.AtHelm, boat.Pilot, boat.Bound) = (true, null, null);
            _hud.Toast("You have the helm.", 3);
        }
        _player.Rotation = new Vector3(0, boat.Rotation.Y, 0);
    }

    /// <summary>Where an apprentice at the helm can take her: any place the hero's found, the nearest first.</summary>
    void SkyWhereTo()
    {
        if (_skyboat is not { Aboard: true } boat || SkyPilot() is not { } pilot) return;
        var here = boat.GlobalPosition;
        var places = _explored.Discovered.Select(_world.Find).OfType<Settlement>().Select(s => (Place: s, Far: s.DistanceTo(here.X, here.Z)))
            .Where(p => p.Far > p.Place.Radius + 120).OrderBy(p => p.Far).Take(SkyPlaces).ToList();
        var options = places.Select(p => ($"{p.Place.Name} ({p.Far / 1000:0.0} km)", (Action)(() => SkyBoundFor(p.Place)))).ToList();
        options.Add(("Nowhere: back", SkyMenu));
        _hud.Talk(pilot.Name, places.Count > 0 ? "Where to? I'll set her down just outside." : "Where to? You've not found anywhere yet that I could steer for.", [.. options]);
    }
    const int SkyPlaces = 10;

    void SkyBoundFor(Settlement place)
    {
        if (_skyboat is not { Aboard: true } boat || SkyPilot() is not { } pilot) return;
        var centre = new Vector3((float)place.X, 0, (float)place.Z);
        var from = (boat.GlobalPosition - centre) with { Y = 0 };
        var spot = centre + (from.LengthSquared() > 1 ? from.Normalized() : Vector3.Right) * ((float)place.Radius + Skyboat.SetsDownOutside); // short of the place, on the side she comes in from
        (boat.AtHelm, boat.Pilot, boat.Bound) = (false, pilot.Name, (spot, place.Name));
        _hud.EndTalk();
        _hud.Toast($"{pilot.Name} takes the helm, and brings her round for {place.Name}. Sit back. (V takes the helm again.)", 7);
    }
    public void SkyBoundForTest(Settlement place) => SkyBoundFor(place);
    public void SkyJumpForTest() => SkyJump();

    /// <summary>She's been set down where she was bound.</summary>
    public void SkyArrived(Skyboat boat, string where)
    {
        (_sea.SkyX, _sea.SkyZ) = (boat.GlobalPosition.X, boat.GlobalPosition.Z);
        _hud.Toast($"{boat.Pilot ?? "She"} sets her down by {where}. E to step off.", 7);
        Save();
    }

    /// <summary>Over the side in the air, with the belts out. The fall is the hero's own affair; she comes down by herself.</summary>
    void SkyJump()
    {
        if (_skyboat is not { Aboard: true } boat || _sea.SkyBelts) return;
        _hud.EndTalk();
        var pilot = SkyPilot();
        (boat.Aboard, boat.AtHelm, boat.Pilot, boat.Bound) = (false, true, null, null);
        boat.CastOff();
        (_sea.SkyX, _sea.SkyZ) = (boat.GlobalPosition.X, boat.GlobalPosition.Z);
        _player.StandUp(boat.GlobalPosition + boat.GlobalTransform.Basis.X * 2.2f + Vector3.Up * 0.6f);
        _hud.Toast(pilot is not null ? $"Over the side you go. {pilot.Name} will bring her down after you." : "Over the side you go. With nobody at her helm she'll come down by herself, gently.", 6);
    }

    /// <summary>Coming down with nobody aboard (the hero jumped): where she is, kept, and whoever's still in her, carried.</summary>
    public void SkyDrifting(Skyboat boat)
    {
        (_sea.SkyX, _sea.SkyZ) = (boat.GlobalPosition.X, boat.GlobalPosition.Z);
        if (boat.Carrying) SkyCrewAboard(boat);
    }

    /// <summary>Down, by herself: her company climbs out, and she waits where she's settled.</summary>
    public void SkySettled(Skyboat boat)
    {
        (_sea.SkyX, _sea.SkyZ) = (boat.GlobalPosition.X, boat.GlobalPosition.Z);
        SkyCrewDown(boat);
        Save();
    }

    /// <summary>What Osric's yard will fit to a skyboat.</summary>
    IEnumerable<(string, Action)> SkyFits(Person master)
    {
        if (!_sea.Skyboat) yield break;
        foreach (var (id, kind) in SeaBook.SkyFittingKinds.Where(k => !_sea.HasSkyFitting(k.Key)))
            yield return ($"Fit {kind.Name} to the skyboat. ({kind.Price} crowns: {kind.Text})", () =>
            {
                var crowns = _player.Crowns;
                if (_sea.FitSky(id, ref crowns) is null) { Say(master, $"{kind.Price} crowns for {kind.Name}. Come back when you have them."); return; }
                _player.Crowns = crowns;
                Sound.Ui("anvil");
                Say(master, $"{Capital(kind.Name)} on your skyboat: {kind.Text}.");
                Save();
            });
    }
}

public partial class Skyboat
{
    /// <summary>The hero's own hands on her helm. Otherwise an apprentice has it, or it's lashed, and the hero sits forward.</summary>
    public bool AtHelm { get; set; } = true;
    /// <summary>Who has the helm when the hero hasn't: an apprentice's name, or null for a lashing.</summary>
    public string? Pilot { get; set; }
    /// <summary>Where the one at the helm is taking her, to set her down.</summary>
    public (Vector3 At, string Name)? Bound { get; set; }
    /// <summary>Some of the company are in her (see <see cref="Main.SkyCrewAboard"/>).</summary>
    public bool Carrying { get; set; }

    /// <summary>Where the company stand in her, on her bottom boards: either side of her boiler and abaft it, and one in her bows.</summary>
    public static readonly Vector3[] CrewSpots = [new(0.62f, 0.6f, 0.55f), new(-0.62f, 0.6f, 0.55f), new(0.62f, 0.6f, -1), new(-0.62f, 0.6f, -1), new(0, 0.6f, -2.15f)];
    /// <summary>The same with the hero sat forward: nobody in the bows, in their way.</summary>
    public static readonly Vector3[] CrewSpotsRiding = [new(0.62f, 0.6f, 0.55f), new(-0.62f, 0.6f, 0.55f), new(0.7f, 0.6f, -0.75f), new(-0.7f, 0.6f, -0.75f)];
    public static readonly Vector3 PilotSpot = new(0, 0.6f, 1.75f);

    public const float Cruise = 60, SetsDownOutside = 45, GunReach = 80, FlameReach = 24;
    float _heldSpeed, _heldY;
    double _gunWait, _flameWait;
    bool _adrift;

    /// <summary>Left in the air with nobody at her helm (the hero's jumped): from now she comes down by herself.</summary>
    public void CastOff() => _adrift = true;

    /// <summary>A helm handed over with nowhere to go: she's held as she goes, at this speed and this height.</summary>
    public void Hold() => (_heldSpeed, _heldY) = (Mathf.Max(_speed, 0), GlobalPosition.Y);

    /// <summary>What whoever has the helm does with it this frame, when it isn't the hero: for somewhere, or holding her as she goes.</summary>
    (bool Forward, bool Back, float Turn, bool Up, bool Down) Steered()
    {
        var here = GlobalPosition;
        var floor = Floor(here);
        if (Bound is not { } bound) return (_speed < _heldSpeed - 0.5f, false, 0, here.Y < _heldY - 1, here.Y > _heldY + 1.5f && here.Y > floor + 0.5f);
        var to = (bound.At - here) with { Y = 0 };
        var far = to.Length();
        if (far < 14) // over the spot: the way off her, and down
        {
            if (Landed && Mathf.Abs(_speed) < 1.5f) { Bound = null; (_speed, _heldSpeed, _heldY) = (0, 0, floor); main.SkyArrived(this, bound.Name); }
            return (false, _speed > 0.5f, 0, false, here.Y > floor + 0.05f);
        }
        var off = Mathf.AngleDifference(Rotation.Y, Mathf.Atan2(-to.X, -to.Z));
        var speed = Mathf.Clamp(far / 7, 2.5f, MostSpeed) * (Mathf.Abs(off) > 0.8f ? 0.4f : 1); // slow while she's brought round, and coming in
        var along = to / far;
        // Over whatever's ahead of her as well as what's under her, and down by degrees as she comes in.
        var high = Mathf.Max(floor, Mathf.Max(Floor(here + along * 60), Floor(here + along * 130))) + (far < 170 ? Mathf.Clamp(far * 0.35f, 2, Cruise) : Cruise);
        return (_speed < speed - 0.5f, _speed > speed + 2, Mathf.Clamp(off * 2, -1, 1), here.Y < high - 1.5f, here.Y > high + 3);
    }

    /// <summary>Nobody aboard and not down (the hero jumped): she comes down by herself, gently, and settles.</summary>
    void Adrift(float d)
    {
        if (!_adrift) return; // waiting where she was left; or another hero's, only drawn here, that goes where they take her
        var floor = Floor(GlobalPosition);
        if (GlobalPosition.Y <= floor + 0.02f)
        {
            (_adrift, _speed, _climb) = (false, 0, 0);
            main.SkySettled(this);
            return;
        }
        _speed = Mathf.MoveToward(_speed, 0, 4 * d);
        _climb = Mathf.Lerp(_climb, -3.5f, d * 2);
        var at = GlobalPosition - GlobalTransform.Basis.Z * _speed * d + Vector3.Up * _climb * d;
        at.Y = Mathf.Max(at.Y, Floor(at));
        GlobalPosition = at;
        main.SkyDrifting(this);
    }

    /// <summary>
    /// Her guns, from the seat (a seated hero's own blows don't land, so she reads the buttons herself): the swivel gun at
    /// her rail puts a shot into whatever the hero's looking at, and the flame thrower, if she has one, throws fire from
    /// her bow the way they look, off her own boiler.
    /// </summary>
    void Guns(double delta)
    {
        _gunWait -= delta;
        _flameWait -= delta;
        var hero = main.PlayerNode;
        if (main.HudNode.Talking || main.HudNode.MapOpen || main.HudNode.WindowOpen || hero.Downed) return;
        var eye = hero.Camera.GlobalTransform;
        var aim = -eye.Basis.Z.Normalized();
        if (Keys.Held("attack") && _gunWait <= 0) Shoot(eye.Origin, aim);
        if (Keys.Held("spell") && _flameWait <= 0) Flame(aim);
    }

    public void Shoot(Vector3 from, Vector3 aim)
    {
        _gunWait = 0.8;
        var hero = main.PlayerNode;
        var mark = hero.FoesNow().Where(e => e.GlobalPosition.DistanceTo(from) < GunReach && (e.GlobalPosition + Vector3.Up - from).Normalized().Dot(aim) > 0.9f)
            .OrderByDescending(e => (e.GlobalPosition + Vector3.Up - from).Normalized().Dot(aim)).FirstOrDefault();
        var muzzle = GlobalPosition + GlobalTransform.Basis * new Vector3(0.95f, 1.35f, 0.4f);
        Effects.Bolt(GetParent(), muzzle, mark is not null ? mark.GlobalPosition + Vector3.Up : muzzle + aim * GunReach, DamageKind.Physical, 0.16f);
        Sound.Sfx("cannon", GlobalPosition, -12);
        if (mark is not null) hero.GunHit(mark, SeaBook.SkyGunShot(hero.Hero.Level), DamageKind.Physical);
    }

    public void Flame(Vector3 aim)
    {
        var ahead = -GlobalTransform.Basis.Z;
        if (!main.Sea.HasSkyFitting(SeaBook.FlameThrower) || aim.Dot(ahead) < -0.25f) return; // none fitted; or not back through her own gas-bag
        if (!main.BurnSkyFuel(SeaBook.SkyFlameBurns)) return; // it's her boiler's fire: no steam, no flame
        _flameWait = 0.25;
        var hero = main.PlayerNode;
        var nozzle = GlobalPosition + GlobalTransform.Basis * new Vector3(0, 1.05f, -2.9f);
        Effects.Cone(GetParent(), nozzle, aim, DamageKind.Fire, FlameReach);
        foreach (var e in hero.FoesNow().ToList())
        {
            var to = e.GlobalPosition + Vector3.Up - nozzle;
            if (to.Length() < FlameReach && to.Normalized().Dot(aim) > 0.8f) hero.GunHit(e, SeaBook.SkyFlameLick(hero.Hero.Level), DamageKind.Fire);
        }
    }
}
