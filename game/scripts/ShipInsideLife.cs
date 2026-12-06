using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Living below decks in a ship with a closed hull (see <see cref="ShipInside"/>): one sealed for the dark, or made
/// over for the deep. On the home world her hatch, amidships, goes down into her; the wheel on her bridge is the only
/// one she has, and taking it is how she's driven. Out in the dark the hero is never anywhere else: at her wheel, or
/// about her hall and rooms. A ship gone down into a sea trench comes up in its pool with the hero still inside her,
/// and her hatch is the way out into it.
///
/// A sailing ship has a below decks too, down the grating amidships: a hall of her hands' beds and the captain's
/// quarters, and two more rooms for every size she is over a sloop. Her wheel stays up on her quarterdeck.
/// </summary>
public partial class Main
{
    public const string ShipInsideKind = "shipinside";
    /// <summary>Where the ship is while the hero's below in her: on the home world (afloat, aloft or set down), or in a sea trench's pool.</summary>
    enum Lies { Home, Trench }
    /// <summary>Where below decks is hung in the dark: well under the ship, where nothing outside looks.</summary>
    static readonly Vector3 InsideUnder = new(0, -90, 0);

    ShipInside? _inside;
    Lies _lies;
    (float Y, float Yaw) _shipLay;

    public ShipInside? ShipInsideNode => _inside is { } i && IsInstanceValid(i) ? i : null;
    /// <summary>Inside her, on their own feet: not at the wheel.</summary>
    public bool BelowDecks => ShipInsideNode is not null && (_indoors is { Kind: ShipInsideKind } || InVoid && _vessel is { Aboard: false });

    /// <summary>Below decks, built: in a room of its own on the home world or in a trench, or as part of the dark.</summary>
    ShipInside NewInside(Node3D room, Vector3 at, bool live)
    {
        var inside = _sea.Voids || _sea.Dives
            ? new ShipInside(_sea.ShipName, _sea.Voids ? 4 : 2, deep: !_sea.Voids, live) { Position = at }
            : new ShipInside(_sea.ShipName, SideRooms(_sea.Size), deep: false, live: false, berths: SeaBook.HandsFor(_sea.Size)) { Position = at };
        room.AddChild(inside);
        inside.Eye = () => _vessel is { } v && IsInstanceValid(v) ? v.EyeView : new Transform3D(Basis.Identity, Indoors.StageAt);
        inside.Outside = OutsideWords;
        inside.Chart = VoidChart;
        inside.ChartWords = DeepWords;
        inside.Glass = ShipGlass;
        inside.Shown = !live; // out in the dark she's only drawn while somebody's off the wheel to see her
        return inside;
    }

    /// <summary>The rooms off a sailing ship's hall, besides the captain's quarters across its end: none in a sloop, and two more for each size up.</summary>
    public static int SideRooms(ShipSize size) => size switch { ShipSize.Small => 0, ShipSize.Medium => 2, _ => 4 };

    public void FurnishShipInside(Indoors room)
    {
        City.ShutOutSky(_sea.Voids || _sea.Dives ? new Color("#8f8a80") : new Color("#a08a68"), 0.35f, 0.002f);
        City.BelowName = p => p.Y > Indoors.Threshold ? $"Below decks, {_sea.ShipName}" : null;
        _inside = NewInside(room, Indoors.StageAt, live: false);
    }

    public void LeftShipInside() => _inside = null;

    // ---- what her screens say -------------------------------------------------------------------------------------------

    /// <summary>The outside screen, where there's no picture to show: lying on the home world, or in a trench's pool.</summary>
    string OutsideWords()
    {
        if (_lies == Lies.Trench)
            return $"{DeepSea.TrenchName(_trenchSeed)}\n{_sea.ShipName} lies in a black pool, in air older than ships. Her eye shows wet rock and nothing moving.\nThe hatch is aft. The wheel takes her up.";
        var deepHere = _sea.Dives && DeepSea.Deep(_sea.ShipX, _sea.ShipZ) >= DeepSea.DiveAt;
        var where = _shipLay.Y > (float)WorldGen.WaterLevel + 2 ? "hangs in the sky" : "lies stopped";
        return $"{_sea.ShipName} {where}, {DistanceWords(new Vector3((float)_sea.ShipX, 0, (float)_sea.ShipZ))} of Tristinwold.\n"
            + (_sea.Dives ? deepHere ? "Deep water under her keel: at the wheel, C takes her down.\n" : "Not the depth here to take her under.\n" : "")
            + (_sea.Voids ? "Past the top of the sky, this screen shows what her eye sees.\n" : "")
            + "Take the wheel to get her under way.";
    }

    string DistanceWords(Vector3 at)
    {
        var d = new Vector2(at.X, at.Z).Length();
        string[] names = ["north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west"];
        var bearing = (Math.Atan2(at.X, -at.Z) * 180 / Math.PI + 360 + 22.5) % 360;
        return d < 400 ? "in sight" : $"{d / 1000:0.0} km {names[(int)(bearing / 45)]}";
    }

    /// <summary>A ship for the deep has no chart of the dark: this is what she knows of the deep.</summary>
    string DeepWords()
    {
        var book = _standing.Deep;
        return $"Times taken under: {book.Dives}\n"
            + (book.Through ? "The dry way from a trench's pool to its Gate is known.\nPast the Gate: the Elderwild." : "What's at the far end of a trench: not known.")
            + (_lies == Lies.Trench ? $"\nNow: {DeepSea.TrenchName(_trenchSeed)}." : "");
    }

    /// <summary>Her glass: the ship herself in a few lines.</summary>
    string ShipGlass() =>
        $"Hull: {_sea.Hull:0} in 100\nHands: {_sea.Hands}\n"
        + (_sea.Flies || _sea.Steam ? $"Fire: {(_sea.Fuel > 0 ? $"{_sea.Fuel / 60:0} minutes" : "out")}\n" : "")
        + (_sea.Voids ? "Sealed for the dark\n" : "") + (_sea.Dives ? "Made over for the deep\n" : "")
        + (InVoid ? InReaveFight ? "Her fighters are out." : "Hanging where she is." : _lies == Lies.Trench ? "In the pool." : "Stopped.");

    /// <summary>The chart of the dark: where she is and how she's heading, home, her own orbital colony, every world in sight and every one landed on.</summary>
    (Vector3 Ship, float Yaw, List<ChartMark> Marks) VoidChart()
    {
        var book = _standing.Void;
        var here = InVoid ? VoidAt : new Vector3(0, (float)TheVoid.HomeRadius, 0); // not out there: she's at home
        var yaw = InVoid && _vessel is { } v && IsInstanceValid(v) ? v.Rotation.Y : 0;
        var marks = new List<ChartMark> { new("Home", Vector3.Zero, new Color("#8ac0f0"), true, false) };
        if (book.Orbital) marks.Add(new("Your orbital colony", OrbitalAt(_player.Company), new Color("#ffe0a0"), true, true));
        var seen = new HashSet<string>();
        foreach (var w in book.Landed.Select(TheVoid.Find).OfType<StarWorld>().Concat(TheVoid.Near(here.X, here.Y, here.Z, VoidSeen)))
        {
            if (!seen.Add(w.Id)) continue;
            var colour = w.Kind switch { StarWorldKind.Barren => "#c8c8c8", StarWorldKind.Inhabited => "#a8f0b0", StarWorldKind.Colonised => "#ffd890", _ => "#ffb0a0" };
            marks.Add(new(w.Name, new Vector3((float)w.X, (float)w.Y, (float)w.Z), new Color(colour), book.Landed.Contains(w.Id), ClaimOn(w) == _player.Company));
        }
        return (here, yaw, marks);
    }

    // ---- in and out of her ----------------------------------------------------------------------------------------------

    (string Verb, Action Act)? ShipInsideAction(Vector3 pos)
    {
        if (!BelowDecks || ShipInsideNode is not { } inside) return null;
        var dark = InVoid;
        if (inside.HasWheel && pos.DistanceTo(inside.WheelAt) < 2.2f)
            return dark ? ("take the wheel", BoardVessel)
                : _lies == Lies.Trench ? ($"take the wheel, and take {_sea.ShipName} up", SurfaceFromTrench)
                : ("take the wheel", WheelFromBelow);
        if (pos.DistanceTo(inside.LadderAt) < 2.2f)
            return dark ? ("try the hatch", () => _hud.Toast("Dogged down, and staying that way: there's nothing on the other side of it to breathe. Set her down on a world and it opens.", 6))
                : _lies == Lies.Trench ? ("climb out through the hatch", OutIntoTheTrench)
                : ("climb up through the hatch", UpTheHatch);
        return null;
    }

    /// <summary>Down her hatch from her deck (or, letting go of her wheel, left standing on her bridge): she waits where she is.</summary>
    void GoBelow(bool atWheel = false)
    {
        if (_vessel is not { } ship || _indoors is not null || _player.Mount is not null) return;
        ship.Aboard = false;
        ship.Halt();
        (_sea.ShipX, _sea.ShipZ) = (ship.GlobalPosition.X, ship.GlobalPosition.Z);
        _shipLay = (ship.GlobalPosition.Y, ship.Rotation.Y);
        if (_player.Seat is not null) _player.StandUp(ship.DeckSpot);
        _outside = ship.DeckSpot; // where a game closed down here finds them: on her deck
        CrewAtEase();
        ShipShopUnderWay(false);
        EnterShipInside(Lies.Home, atWheel);
        if (ShipInsideNode is { Timber: true } below)
            _hud.Toast($"Below decks in {_sea.ShipName}: her hands' beds down the hall, and the captain's quarters at the far end{(below.RoomCount > 1 ? ", with her other rooms off the hall on the way" : "")}. E at the ladder to climb back up.", 7);
    }

    /// <summary>Inside her, in a room of her own: at the foot of the ladder, or standing at her wheel.</summary>
    void EnterShipInside(Lies lies, bool atWheel)
    {
        _hud.EndTalk();
        if (_indoors is { } old) { RemoveChild(old); old.QueueFree(); }
        _lies = lies;
        _indoors = new Indoors(this, ShipInsideKind, 0);
        AddChild(_indoors);
        if (ShipInsideNode is not { } inside) return;
        var at = atWheel ? inside.BesideWheel : inside.FootOfLadder;
        _player.GlobalPosition = at;
        _player.Rotation = Vector3.Zero; // facing forward, up her hall to the bridge (or the captain's door)
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        CrewBelow(inside);
        inside.TendNow();
        Sound.Sfx("door_close", null, -6); // the hatch, shut over them
        Save();
    }

    /// <summary>The hero's company below with them, about her hall and bridge.</summary>
    void CrewBelow(ShipInside inside)
    {
        var i = 0;
        foreach (var c in _companions.Where(c => IsInstanceValid(c) && c.State != EnemyState.Dead && c != _player.Mount))
        {
            c.Carried = false;
            c.Visible = true;
            c.GlobalPosition = inside.CrewSpot(i++);
            c.ResetPhysicsInterpolation();
        }
    }

    /// <summary>Out of her and back to the home world, the ship drawn again where and how she was left: on the water, set down, or hanging in the sky.</summary>
    OwnVessel? ShipBackOutside()
    {
        _hud.EndTalk();
        GoOutside();
        if (_vessel is { } old && IsInstanceValid(old)) old.QueueFree();
        _vessel = null;
        TendVessel();
        if (_vessel is not { } ship) return null;
        ship.GlobalPosition = ship.GlobalPosition with { Y = Mathf.Max(_shipLay.Y, OwnVessel.Floor(ship.GlobalPosition)) };
        ship.Rotation = new Vector3(0, _shipLay.Yaw, 0);
        return ship;
    }

    /// <summary>Up the ladder and out onto her deck.</summary>
    void UpTheHatch()
    {
        if (ShipBackOutside() is null) return;
        GoAboard();
    }

    /// <summary>The wheel on her bridge, on the home world: she's driven from here, seen from outside.</summary>
    void WheelFromBelow()
    {
        if (ShipBackOutside() is not { } ship) return;
        _player.GlobalPosition = ship.DeckSpot;
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        CrewTo(ship.DeckSpot, ship);
        BoardVessel();
    }

    /// <summary>Out through her hatch into the trench she's lying in, beside its pool.</summary>
    void OutIntoTheTrench()
    {
        GoTrench(_trenchSeed, atGate: false);
        _hud.Toast($"Out through the hatch, and down {_sea.ShipName}'s side onto wet rock. She waits in the pool behind you.", 6);
    }

    /// <summary>The wheel of a closed hull let go of: the hero's left standing on her bridge, and she stops where she is.</summary>
    void LeaveWheelBelow(OwnVessel ship)
    {
        if (!InVoid)
        {
            GoBelow(atWheel: true);
            _hud.Toast($"You let go of the wheel and {_sea.ShipName} {(_shipLay.Y > OwnVessel.Floor(new Vector3((float)_sea.ShipX, 0, (float)_sea.ShipZ)) + 1 ? "hangs where she is" : "drifts to a stop")}. Her hall and her rooms are aft of you; the hatch is at the far end, up the ladder. E at the wheel to take her again.", 7);
            return;
        }
        if (ShipInsideNode is not { } inside) return;
        ship.Aboard = false;
        ship.Halt();
        inside.Shown = true;
        _player.StandUp(inside.BesideWheel);
        _player.Rotation = Vector3.Zero;
        CrewBelow(inside);
        ShipShopUnderWay(false);
        inside.TendNow();
        _hud.Toast($"You let go of the wheel and {_sea.ShipName} hangs where she is. The screen ahead of you shows what her eye sees, and the chart's to port. Her hall and her rooms are aft. E at the wheel to take her again.", 8);
        Save();
    }

    // ---- for the self-test ----
    public void GoBelowForTest() => GoBelow();
    public void UpTheHatchForTest() => UpTheHatch();
    public (string Verb, Action Act)? ShipInsideActionForTest(Vector3 at) => ShipInsideAction(at);
    public string LiesForTest => _lies.ToString();
}
