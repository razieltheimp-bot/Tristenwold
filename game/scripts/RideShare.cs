using Godot;
using Tristinwold.Shared;

namespace Tristinwold.Game;

/// <summary>
/// What the hero rides goes out with where they are (<see cref="Moved.Ride"/>): the skyboat at its helm, their own ship
/// under way, the crew's ship they're aboard on a voyage, a wagon from its box, a dragon or a horse from the saddle. Every other game on the server draws it under
/// them (<see cref="Visitors"/>), only to be looked at. A hero in the shadows gives nothing away, and an older server,
/// which wouldn't pass it on, isn't told.
/// </summary>
public partial class Main
{
    /// <summary>The server passes on what heroes ride (see <see cref="Wire.RideFeature"/>).</summary>
    bool _serverRides;
    (Vector3 At, double Clock)? _rideWas;

    /// <summary>A crew's ship on a voyage, the hero aboard her (drawn as she is: see <see cref="AtSea.Likeness"/>).</summary>
    public const string CrewShip = "ship:crew";

    Ride? RidingNow()
    {
        if (!_serverRides || _player.Hidden) return null;
        string? kind = null, name = null;
        Node3D? body = null;
        var size = 1f;
        if (_skyboat is { Aboard: true } sky) (kind, body) = ("skyboat", sky);
        else if (_vessel is { Aboard: true } ship) (kind, body, name) = ("ship" + (_sea.Flies ? ":flying" : "") + (_sea.Steam ? ":steam" : ""), ship, _sea.ShipName);
        else if (_atSea is { HeroAboard: true } crewed) (kind, body, name) = (CrewShip, crewed, _sea.Outlaw ? _sea.Sworn.Ship : _sea.Ship); // on a voyage: the crew's own ship, as she is, out on the same sea as everyone
        else if (_ridden is { } wagon && IsInstanceValid(wagon)) (kind, body) = (wagon.Steam ? "wagon:steam" : "wagon", wagon);
        else if (_player.Mount is { } mount && IsInstanceValid(mount) && mount.LookId.Length > 0) (kind, body, name, size) = ($"mount:{mount.LookId}", mount, mount.Stats.Name, mount.Figure.Scale.X);
        if (kind is null || body is null) { _rideWas = null; return null; }
        var at = body.GlobalPosition;
        // How fast it's going, from where it was the last time it was told: the other games ease it along at that pace.
        var speed = _rideWas is { } was && _clock - was.Clock > 0.01 ? was.At.DistanceTo(at) / (float)(_clock - was.Clock) : 0;
        _rideWas = (at, _clock);
        var yaw = body is Enemy beast ? beast.Figure.GlobalRotation.Y : body is AtSea ? body.GlobalRotation.Y + Mathf.Pi : body.GlobalRotation.Y; // a voyage's ship has her bow the other way about
        return new Ride(kind, at.X, at.Y, at.Z, yaw, Mathf.Round(speed * 10) / 10, name, size);
    }

    /// <summary>For the self-test.</summary>
    public bool ServerRidesForTest { get => _serverRides; set => _serverRides = value; }
    public Ride? RideNowForTest() => RidingNow();
}
