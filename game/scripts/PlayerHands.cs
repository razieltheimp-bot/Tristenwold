using Godot;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

/// <summary>
/// The hero's own hands, in first person (see PlayerView). Their body's out of their sight there, so what they hold is
/// shown to them at the bottom of the view instead, hands up: a one-handed weapon in the right fist, with whatever the
/// off hand carries (a shield, a book, a second weapon) in the left; a two-handed weapon, a crossbow or a bow with both
/// hands on it; a staff upright in the right; nothing at all, two fists. The pieces are the same ones the body carries
/// (<see cref="Wardrobe.Model"/>), each turned so its length runs up out of the fist. A blow swings the hand that
/// struck (a weapon in each hand takes turns), a spell pushes the free hand out, and it all sways a little with the
/// walk. Only the player sees it: other players go on seeing the body.
/// </summary>
public partial class Player
{
    /// <summary>One hand as the player sees it: its fist and forearm, and what's in it, turning about the grip.</summary>
    sealed class SeenHand
    {
        public required Node3D Rig;
        public Vector3 Rest;
        public Basis RestTurn;
        public bool Holds;
    }

    Node3D? _hands;
    SeenHand? _rightHand, _leftHand;
    string _handsKey = "";
    int _handsBeat = -1;
    /// <summary>The swing under way: how far through (0..1), how long it takes, which hand, and how it goes.</summary>
    (double T, double Seconds, bool Left, string Kind)? _handSwing;
    bool _swingLeftNext;
    double _handsSway;
    Holding? _holding;

    // Where the elbows are, out of the bottom corners of the view (in the camera's own frame: -Z ahead, +X right, +Y up).
    static readonly Vector3 RightElbow = new(0.36f, -0.66f, -0.1f), LeftElbow = new(-0.36f, -0.66f, -0.1f);

    /// <summary>How big a held piece is drawn in the hero's own view, beside how big the body carries it.</summary>
    const float SeenScale = 0.45f;

    /// <summary>A frame for a hand: its Y along what it holds, its Z as near <paramref name="toward"/> as that allows.</summary>
    static Basis Along(Vector3 up, Vector3 toward)
    {
        var y = up.Normalized();
        var x = y.Cross(toward).Normalized();
        return new Basis(x, y, x.Cross(y));
    }

    /// <summary>Each frame: the hands up in first person, as what's worn has them, and moving with what the hero does.</summary>
    void TendHands(double delta)
    {
        var show = _firstPerson && Seat is null && Mount is null && !Downed && !_possessing && Figure is Figure && Camera.Current;
        if (!show)
        {
            if (_hands is not null && IsInstanceValid(_hands)) _hands.Visible = false;
            _handsBeat = Figure?.Beat ?? -1;
            return;
        }
        var key = $"{Pack.WornIn(Slot.Weapon)?.Id}|{Pack.WornIn(Slot.Offhand)?.Id}|{Pack.WornIn(Slot.Body)?.Id}|{Class.Id}|{Humans.Enabled}|{Appearance?.SkinHex}";
        if (_hands is null || !IsInstanceValid(_hands) || key != _handsKey)
        {
            _handsKey = key;
            RaiseHands(Hands.Of(Pack));
        }
        _hands!.Visible = true;

        // What the body's just done, the hands do too.
        if (Figure.Beat != _handsBeat)
        {
            if (_handsBeat >= 0 && Figure.Recent is { } clip) SwingFor(clip);
            _handsBeat = Figure.Beat;
        }
        var moving = new Vector2(Velocity.X, Velocity.Z).Length();
        _handsSway += delta * (2 + Math.Min(moving, 8) * 1.1);
        var sway = new Vector3(Mathf.Sin((float)_handsSway) * 0.006f, Mathf.Abs(Mathf.Cos((float)_handsSway)) * 0.008f, 0) * Math.Min(1, 0.25f + moving * 0.25f);
        foreach (var hand in new[] { _rightHand, _leftHand })
        {
            if (hand is null) continue;
            hand.Rig.Position = hand.Rest + sway;
            hand.Rig.Basis = hand.RestTurn;
        }
        if (_handSwing is not { } s) return;
        var t = s.T + delta / s.Seconds;
        if (t >= 1) { _handSwing = null; return; }
        _handSwing = s with { T = t };
        var struck = s.Left ? _leftHand : _rightHand;
        if (struck is null) return;
        var (lift, reach, turn) = SwingAt(s.Kind, (float)t);
        struck.Rig.Position += new Vector3((s.Left ? 1 : -1) * turn * 0.1f, lift, -reach);
        struck.Rig.Basis = new Basis(Vector3.Right, -turn * 1.25f) * new Basis(Vector3.Up, (s.Left ? -1 : 1) * turn * 0.5f) * struck.RestTurn;
        // Both hands are on a two-handed weapon: the other hand goes with it.
        if (_holding is { BothOnIt: true } && (s.Left ? _rightHand : _leftHand) is { } other)
        {
            other.Rig.Position += new Vector3((s.Left ? 1 : -1) * turn * 0.1f, lift, -reach);
            other.Rig.Basis = new Basis(Vector3.Right, -turn * 1.25f) * new Basis(Vector3.Up, (s.Left ? -1 : 1) * turn * 0.5f) * other.RestTurn;
        }
    }

    /// <summary>A swing at a moment (0..1): how far the hand lifts, how far it reaches ahead, and how far over it tips (0..1), by what's being done.</summary>
    static (float Lift, float Reach, float Turn) SwingAt(string kind, float t)
    {
        static float Bell(float t, float peak) => t < peak ? Mathf.SmoothStep(0, 1, t / peak) : Mathf.SmoothStep(1, 0, (t - peak) / (1 - peak));
        return kind switch
        {
            "cast" => (0.06f * Bell(t, 0.4f), 0.22f * Bell(t, 0.4f), 0), // pushed out ahead, palm first
            "block" => (0.16f * Bell(t, 0.3f), 0.05f * Bell(t, 0.3f), -0.1f * Bell(t, 0.3f)), // brought up across
            "shoot" => (0.02f * Bell(t, 0.15f), -0.06f * Bell(t, 0.15f), -0.08f * Bell(t, 0.15f)), // the kick of it
            // A blow: drawn back and up for the first fifth, then down through and ahead, and back to rest.
            _ => t < 0.2f ? (0.09f * (t / 0.2f), -0.05f * (t / 0.2f), -0.35f * (t / 0.2f))
                : (0.09f - 0.2f * Bell((t - 0.2f) / 0.8f, 0.3f), 0.2f * Bell((t - 0.2f) / 0.8f, 0.3f), -0.35f * (1 - Mathf.SmoothStep(0, 1, (t - 0.2f) / 0.15f)) + Bell((t - 0.2f) / 0.8f, 0.3f)),
        };
    }

    /// <summary>What the body's just done (a clip of its), as the hands do it: a blow, a spell, a block, a shot.</summary>
    void SwingFor(string clip)
    {
        var h = _holding ?? Hands.Of(Pack);
        var kind = clip.Contains("Spellcast") || clip == "Cast" || clip.Contains("Throw") || clip.Contains("Use_Item") || clip.Contains("Interact") ? "cast"
            : clip.Contains("Block") ? "block"
            : clip.Contains("Ranged") ? "shoot"
            : clip.StartsWith("Attack") || clip.Contains("Melee") ? "blow" : null;
        if (kind is null) return;
        if (kind == "blow" && h.Hold is Hold.Bow or Hold.Crossbow) kind = "shoot";
        // Which hand: a spell from the free hand (the left, unless both are on the weapon); a block with the shield;
        // a blow with the weapon, or with each in turn when there's one in each hand (and with each fist in turn, unarmed).
        var left = kind switch
        {
            "cast" => !h.BothOnIt && h.Hold != Hold.Staff && h.Left is null,
            "block" => h.Left is not null,
            "blow" when h.Paired || h.Hold == Hold.Fists => _swingLeftNext = !_swingLeftNext,
            _ => h.Hold == Hold.Bow,
        };
        _handSwing = (0, kind switch { "cast" => 0.5, "block" => 0.7, "shoot" => 0.35, _ => h.BothOnIt ? 0.55 : 0.42 }, left, kind);
    }

    /// <summary>The hands built afresh for what's held now.</summary>
    void RaiseHands(Holding h)
    {
        if (_hands is not null && IsInstanceValid(_hands)) { _hands.GetParent()?.RemoveChild(_hands); _hands.QueueFree(); }
        _holding = h;
        _handSwing = null;
        _hands = new Node3D { Name = "Hands" };
        Camera.AddChild(_hands);
        var skin = new StandardMaterial3D { AlbedoColor = new Color(Appearance?.SkinHex ?? "#d9a886"), Roughness = 0.75f };
        var sleeve = new StandardMaterial3D { AlbedoColor = Pack.WornIn(Slot.Body) is { Tint: { } tint } armour ? new Color(tint) : new Color("#5b4a3a"), Roughness = 0.85f, Metallic = Pack.WornIn(Slot.Body)?.Metal == true ? 0.6f : 0 };
        var toMe = new Vector3(0, 0.15f, 1); // the hand's back to the player

        SeenHand Hand(bool left, Vector3 at, Basis turn, Node3D? piece, float along = 0)
        {
            var rig = new Node3D { Name = left ? "LeftHand" : "RightHand", Position = at, Basis = turn };
            _hands!.AddChild(rig);
            if (piece is not null) rig.AddChild(piece);
            // The fist round the grip, knuckles up the handle; and the forearm down to where the elbow would be.
            var fist = new Node3D { Name = "Fist", Position = new Vector3(0, along, 0) };
            var ball = new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 12, Rings = 8 };
            fist.AddChild(new MeshInstance3D { Mesh = ball, Scale = new Vector3(0.062f, 0.07f, 0.078f), MaterialOverride = skin });
            for (var k = 0; k < 4; k++) // the knuckles, up the far side of the grip
                fist.AddChild(new MeshInstance3D { Mesh = ball, Scale = Vector3.One * 0.027f, Position = new Vector3(0, -0.027f + k * 0.018f, -0.034f), MaterialOverride = skin });
            var inner = left ? 1f : -1f; // the thumb's on the inside, toward the middle of the view
            fist.AddChild(new MeshInstance3D { Mesh = new CapsuleMesh { Radius = 0.011f, Height = 0.052f, RadialSegments = 8, Rings = 3 }, Position = new Vector3(inner * 0.03f, 0.014f, -0.012f), Rotation = new Vector3(1.25f, 0, inner * 0.5f), MaterialOverride = skin });
            rig.AddChild(fist);
            var elbow = turn.Inverse() * ((left ? LeftElbow : RightElbow) - at) - fist.Position;
            var length = Math.Clamp(elbow.Length(), 0.2f, 0.5f);
            var down = elbow.Normalized();
            var arm = new MeshInstance3D { Name = "Forearm", Mesh = new CylinderMesh { TopRadius = 0.025f, BottomRadius = 0.04f, Height = length, RadialSegments = 10 }, MaterialOverride = sleeve };
            arm.Basis = new Basis(new Quaternion(Vector3.Up, -down));
            arm.Position = fist.Position + down * (length / 2 + 0.022f);
            rig.AddChild(arm);
            return new SeenHand { Rig = rig, Rest = at, RestTurn = turn, Holds = piece is not null };
        }

        switch (h.Hold)
        {
            case Hold.TwoHanded:
            {
                // Held up across the body from the right, both fists on the grip, the right above the left.
                var turn = Along(new Vector3(-0.1f, 0.85f, -0.5f), toMe);
                var at = new Vector3(0.25f, -0.2f, -0.5f);
                _rightHand = Hand(false, at, turn, Held(h.Right!, false), 0.06f);
                _leftHand = Hand(true, at, turn, null, -0.09f);
                break;
            }
            case Hold.Crossbow:
            {
                // Levelled ahead: its length away from the player, the trigger hand under it and the other further up the stock.
                var turn = Along(new Vector3(0, 0.06f, -1), new Vector3(0, -1, 0));
                var at = new Vector3(0.1f, -0.15f, -0.44f);
                _rightHand = Hand(false, at, turn, Held(h.Right!, false, lying: true), 0);
                _leftHand = Hand(true, at, turn, null, 0.13f);
                break;
            }
            case Hold.Bow:
            {
                // Upright in the left hand out ahead; the right back by the string.
                _leftHand = Hand(true, new Vector3(-0.16f, -0.13f, -0.56f), Along(new Vector3(0.12f, 1, -0.05f), toMe), Held(h.Right!, false));
                _rightHand = Hand(false, new Vector3(0.14f, -0.2f, -0.4f), Along(new Vector3(-0.3f, 0.8f, -0.4f), toMe), null);
                break;
            }
            case Hold.Staff:
                _rightHand = Hand(false, new Vector3(0.3f, -0.2f, -0.5f), Along(new Vector3(-0.03f, 1, -0.16f), toMe), Held(h.Right!, false, slide: 0.3f));
                _leftHand = OffHand(h.Left);
                break;
            case Hold.OneHanded:
                _rightHand = Hand(false, new Vector3(0.28f, -0.21f, -0.5f), Along(new Vector3(-0.06f, 0.85f, -0.5f), toMe), Held(h.Right!, false));
                _leftHand = OffHand(h.Left);
                break;
            default:
                // Fists up, either side.
                _rightHand = Hand(false, new Vector3(0.24f, -0.2f, -0.48f), Along(new Vector3(-0.25f, 0.9f, -0.3f), toMe), null);
                _leftHand = OffHand(h.Left);
                break;
        }

        // The left hand with the off hand's piece: a shield held up across the left, anything else (a book, a second weapon) as the right holds its own, mirrored; or an empty fist.
        SeenHand OffHand(Item? piece)
        {
            if (piece is null) return Hand(true, new Vector3(-0.24f, -0.2f, -0.48f), Along(new Vector3(0.25f, 0.9f, -0.3f), toMe), null);
            if (Voices.IsShield(piece)) return Hand(true, new Vector3(-0.33f, -0.29f, -0.52f), Along(new Vector3(0.1f, 1, -0.06f), toMe), Held(piece, true, shield: true));
            return Hand(true, new Vector3(-0.28f, -0.21f, -0.5f), Along(new Vector3(0.06f, 0.85f, -0.5f), toMe), Held(piece, true));
        }

        foreach (var mesh in _hands.FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>())
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; // the body casts the hero's shadow, weapon and all
    }

    /// <summary>
    /// A piece as it sits in a seen hand: turned so its length runs up the hand's Y from the grip (a crossbow's too:
    /// the hand that holds it points ahead), or, a shield, so its face is away from the player and its middle's at the fist.
    /// </summary>
    static Node3D? Held(Item item, bool left, bool shield = false, bool lying = false, float slide = 0)
    {
        if (Wardrobe.Model(item) is not { } piece) return null;
        // Smaller than the body carries it: an arm's length from the eyes, a sword its real size would fill the view.
        var scale = SeenScale * (shield ? 0.85f : 1);
        var seen = new Node3D { Name = $"Seen_{item.Id}", Scale = Vector3.One * scale };
        var hold = new Node3D();
        seen.AddChild(hold);
        hold.AddChild(piece);
        var box = Models.Bounds(piece);
        if (box.Size.Length() < 0.001f) return seen;
        var size = box.Size;
        var centre = box.GetCenter();
        if (shield)
        {
            // Its thinnest way is the way it faces: that goes away from the player (the hand's -Z), and its middle to the fist.
            var thin = size.X <= size.Y && size.X <= size.Z ? Vector3.Right : size.Y <= size.Z ? Vector3.Up : Vector3.Back;
            // Its back to the player, the way an arm carries it: what they see of their own shield is the inside of it.
            hold.Basis = thin == Vector3.Back ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi) * new Basis(new Quaternion(thin, Vector3.Forward));
            hold.Position = -(hold.Basis * centre) + new Vector3(0, 0.04f, -0.05f) / scale;
            return seen;
        }
        // Its longest way, pointing from the grip (the piece's own origin) toward where most of it is.
        var longest = size.X >= size.Y && size.X >= size.Z ? Vector3.Right : size.Y >= size.Z ? Vector3.Up : Vector3.Back;
        if (centre.Dot(longest) < 0) longest = -longest;
        if (lying)
        {
            // Levelled: its length ahead, its arms out to either side (its next longest way across the hand), not rolled over.
            var across2 = new[] { Vector3.Right, Vector3.Up, Vector3.Back }.Where(a => a != longest.Abs()).OrderByDescending(a => (size * a).Length()).First();
            hold.Basis = new Basis(across2, longest, across2.Cross(longest)).Transposed();
        }
        else if (longest != Vector3.Up) hold.Basis = longest == Vector3.Down ? new Basis(Vector3.Right, Mathf.Pi) : new Basis(new Quaternion(longest, Vector3.Up));
        // The grip to the fist: whatever the piece is off its own origin across the hand comes out, so the handle's in it.
        var across = hold.Basis * centre;
        hold.Position = new Vector3(-across.X, lying ? -across.Y * 0.4f : -(size * longest.Abs()).Length() * slide, -across.Z); // a staff's held a way up its length
        return seen;
    }

    // ---- for the self-test ----

    /// <summary>The hands as they're shown just now: whether they're up, what's in each (the item's id, "fist" for an empty hand), and whether both are on one piece.</summary>
    public (bool Shown, string Right, string Left, bool BothOnIt, bool Paired) HandsForTest
    {
        get
        {
            static string In(SeenHand? hand) => hand?.Rig.GetChildren().FirstOrDefault(c => c.Name.ToString().StartsWith("Seen_"))?.Name.ToString()["Seen_".Length..] ?? "fist";
            var shown = _hands is not null && IsInstanceValid(_hands) && _hands.Visible;
            return (shown, In(_rightHand), In(_leftHand), _holding?.BothOnIt == true, _holding?.Paired == true);
        }
    }
    /// <summary>Where each fist is, in the camera's own frame (for the self-test: in front of the eyes, low, right and left).</summary>
    public (Vector3 Right, Vector3 Left) FistsForTest => (FistOf(_rightHand), FistOf(_leftHand));
    Vector3 FistOf(SeenHand? hand) => hand?.Rig.GetNodeOrNull<Node3D>("Fist") is { } fist ? Camera.GlobalTransform.AffineInverse() * fist.GlobalPosition : Vector3.Zero;
    public bool HandSwingingForTest => _handSwing is not null;
    public void TendHandsForTest(double delta) => TendHands(delta);
}
