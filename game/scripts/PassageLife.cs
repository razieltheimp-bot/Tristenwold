using Godot;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The Brasswake packet: the harbour master's hired ship, out from the north pier to the island's Strangers' Dock over
/// the real sea, and home again. Walk her deck while she sails and watch the coast go by, or go over her side and swim
/// for it: she keeps her course either way, and waits at the dock once she's in.
/// </summary>
public partial class Main
{
    /// <summary>The packet: under way, or tied up at the Strangers' Dock while the hero's anywhere near the island.</summary>
    Packet? _packet;
    /// <summary>Her way through the water, in metres a second, and how fast she comes round.</summary>
    public const float PacketSpeed = 14, PacketTurn = 0.6f;
    /// <summary>Further than this from her and the hero's gone over the side for good: she makes her port without them.</summary>
    const float PacketLost = 1500;
    /// <summary>Where the packet lands her passengers home: the north pier, by the harbour master's post.</summary>
    static readonly Vector3 NorthPier = new(122, 0, -30);

    /// <summary>On the packet's deck, on their own feet.</summary>
    bool OnPacket => _packet is { } ship && IsInstanceValid(ship) && ship.OnDeck(_player.GlobalPosition) && _player.Seat is null;
    bool _packetCrew;

    /// <summary>Booked aboard: her lines come in and she stands out, out from the north pier or home from the island's dock.</summary>
    void HirePassage(bool home, int wage)
    {
        _hud.EndTalk();
        Isle.Passage = 0;
        Isle.PassageHome = home;
        Isle.PassagePay = wage;
        if (home) Isle.Berthed = Isle.PacketBerthed = false;
        DrawPacket();
        StepOntoPacket();
        _hud.Toast(home
            ? "Lines in. The packet stands away from the Strangers' Dock and the island falls astern, still steaming. Walk her deck if you like; she'll put you ashore at the north pier."
            : $"Aboard the Brasswake packet. Her lines come in, and she stands out across the cove for the harbour mouth, and the island {Brasswake.Leagues(0)} days' sailing east in its steam. Walk her deck if you like, or go over the side; she'll keep her course.", 10);
        Save();
    }

    void DrawPacket()
    {
        if (_packet is not null && IsInstanceValid(_packet)) return;
        _packet = new Packet(this) { Called = "the Brass Packet", Moored = true };
        AddChild(_packet);
        PlacePacket(_packet, snap: true);
        _packet.Hands(4);
    }

    void DropPacket()
    {
        if (_packet is not null && IsInstanceValid(_packet)) _packet.QueueFree();
        _packet = null;
        if (_packetCrew) CrewAtEase();
        _packetCrew = false;
    }

    /// <summary>Up her side and onto her deck, amidships, with the company.</summary>
    void StepOntoPacket()
    {
        if (_packet is not { } ship) return;
        _player.Dismount();
        if (_player.Seat is not null) _player.StandUp(ship.DeckSpot);
        _player.GlobalPosition = ship.DeckSpot;
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        CrewTo(ship.DeckSpot, ship);
    }

    /// <summary>Where she is now: along her course, or alongside the dock. Comes round gently, unless she's just been put there.</summary>
    void PlacePacket(OwnVessel ship, bool snap, double delta = 0)
    {
        var (x, z, heading) = Isle.Passage is { } m ? Brasswake.Along(m, Isle.PassageHome) : (Brasswake.Berth.X, Brasswake.Berth.Z, -Math.PI / 2);
        var yaw = (float)heading + Mathf.Pi; // her bow is -Z
        if (!snap) yaw = Mathf.RotateToward(ship.Rotation.Y, yaw, PacketTurn * (float)delta);
        ship.GlobalPosition = new Vector3((float)x, (float)WorldGen.WaterLevel + (snap ? 0 : Mathf.Sin((float)Time.GetTicksMsec() / 900f) * 0.12f), (float)z);
        ship.Rotation = new Vector3(0, yaw, 0);
        if (snap) ship.ResetPhysicsInterpolation();
    }

    /// <summary>
    /// Each frame: the packet drawn while there's a passage on or she's waiting at the dock with the hero about the
    /// island; a passage from a loaded game puts the hero back on her deck.
    /// </summary>
    void TendPassage()
    {
        if (Isle.Passage is not null)
        {
            if (_atSea is not null) { Isle.Passage = Brasswake.CourseLength; PacketIn(); return; } // gone to sea on another ship: she makes her port without them
            if (_packet is null || !IsInstanceValid(_packet))
            {
                _packet = null;
                DrawPacket();
                StepOntoPacket(); // a game saved on her passage
            }
            return;
        }
        if (Isle.Berthed && Isle.PacketBerthed && _isle is not null) DrawPacket();
        else if (_packet is not null) DropPacket();
    }

    /// <summary>Her way along her course, and the hero and their company carried with her while they're on her deck.</summary>
    public void SailPacket(Packet ship, double delta)
    {
        if (ship != _packet || Isle.Passage is not { } m) return;
        var was = ship.GlobalTransform;
        var on = OnPacket;
        Isle.Passage = Math.Min(Brasswake.CourseLength, m + PacketSpeed * delta);
        PlacePacket(ship, snap: false, delta);
        if (on)
        {
            // Carried with her: where they stood on her deck, wherever she's got to.
            _player.GlobalPosition = ship.GlobalTransform * (was.AffineInverse() * _player.GlobalPosition);
            CrewAboard(ship);
            _packetCrew = true;
        }
        else if (_packetCrew)
        {
            CrewAtEase(); // over the side with the hero: they swim after them
            _packetCrew = false;
        }
        if (Isle.Passage >= Brasswake.CourseLength || !on && Flat(ship.GlobalPosition, _player.GlobalPosition) > PacketLost) PacketIn();
    }

    /// <summary>In: alongside the Strangers' Dock, or the north pier at home. Whoever's on her deck goes ashore.</summary>
    void PacketIn()
    {
        var (home, aboard, wage) = (Isle.PassageHome, OnPacket, Isle.PassagePay);
        (Isle.Passage, Isle.PassageHome, Isle.PassagePay) = (null, false, 0);
        if (wage > 0)
        {
            _player.Crowns += wage;
            Sound.Ui("coin", -2);
        }
        var paid = wage > 0 ? $" The company pays you {wage} crowns for the run." : "";
        if (home)
        {
            DropPacket();
            if (aboard)
            {
                Ashore(NorthPier);
                CrewTo(_player.GlobalPosition, null);
            }
            _hud.Toast($"The packet comes in under the harbour wall and her lines go ashore at the north pier. Tristinwold.{paid}", 8);
        }
        else
        {
            Isle.Berthed = Isle.PacketBerthed = true;
            if (_packet is { } ship) PlacePacket(ship, snap: true);
            if (aboard)
            {
                DrawIsle();
                _player.GlobalPosition = TheIsle.Gangway;
                _player.Velocity = Vector3.Zero;
                _player.ResetPhysicsInterpolation();
                CrewTo(TheIsle.Gangway, null);
                _packetCrew = false;
            }
            _hud.Toast($"Under the island's east side, out of the noise of its paddles, and in to the Strangers' Dock: the packet's lines go ashore, and she'll wait there to take you home.{paid}", 9);
        }
        Save();
    }

    /// <summary>The packet at the dock: off her onto the dock, or from the dock down onto her.</summary>
    (string Verb, Action Act)? PacketAction(Vector3 pos)
    {
        if (_packet is not { } ship || !IsInstanceValid(ship) || Isle.Passage is not null || _player.Seat is not null) return null;
        if (ship.OnDeck(pos)) return ("step onto the dock", () =>
        {
            _player.GlobalPosition = TheIsle.Gangway;
            _player.Velocity = Vector3.Zero;
            _player.ResetPhysicsInterpolation();
            CrewTo(TheIsle.Gangway, null);
        });
        if (pos.DistanceTo(ship.GlobalPosition with { Y = pos.Y }) <= 10) return ($"go aboard {ship.Called}", StepOntoPacket);
        return null;
    }

    /// <summary>For the self-test.</summary>
    public OwnVessel? PacketForTest => _packet;
    public bool OnPacketForTest => OnPacket;
}

/// <summary>The packet: a ship of the hero's own lines with the harbour master's crew aboard, sailing her course on her own.</summary>
public partial class Packet(Main host) : OwnVessel(host)
{
    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta); // her sail filling (she's nobody's to steer)
        host.SailPacket(this, delta);
    }
}
