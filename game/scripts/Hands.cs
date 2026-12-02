using Godot;

namespace Tristinwold.Game;

/// <summary>
/// A real body's hands closing round what they hold: each finger bends at its three joints (the thumb across the
/// grip), a hand with nothing in it rests half-curled the way a hand does, and the change between them takes a moment.
/// The clips came from figures with mittens for hands, so nothing else ever moves a finger.
/// </summary>
public partial class HumanGrip : SkeletonModifier3D
{
    /// <summary>Whether a hand ("LeftHand", "RightHand") holds something now.</summary>
    public Func<string, bool>? Holds { get; set; }

    static readonly string[] Fingers = ["Index", "Middle", "Ring", "Little"];

    /// <summary>Degrees each joint bends in a full grip: the knuckle, the middle and the tip.</summary>
    static readonly float[] Bend = [72, 88, 58];
    static readonly float[] ThumbBend = [18, 38, 42];

    /// <summary>How far each finger fans toward the middle one as it closes (the index in, the little finger in more).</summary>
    static readonly float[] Fan = [-6, 0, 5, 11];

    /// <summary>How far each hand is closed (0 open, 1 a fist round a grip), for the self-test.</summary>
    public float Closed(string hand) => hand.StartsWith("Left") ? _left : _right;

    const float Rest = 0.28f; // an empty hand, hanging: half-curled
    float _left = Rest, _right = Rest;
    readonly Dictionary<string, int> _bones = [];

    public override void _Ready()
    {
        if (GetSkeleton() is not { } sk) return;
        foreach (var side in new[] { "Left", "Right" })
        {
            foreach (var f in Fingers)
                foreach (var joint in new[] { "Proximal", "Intermediate", "Distal" })
                    _bones[side + f + joint] = sk.FindBone(side + f + joint);
            foreach (var joint in new[] { "Metacarpal", "Proximal", "Distal" })
                _bones[side + "Thumb" + joint] = sk.FindBone(side + "Thumb" + joint);
        }
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        if (GetSkeleton() is not { } sk) return;
        var step = (float)Math.Min(1, delta * 7);
        _left = Mathf.Lerp(_left, Holds?.Invoke("LeftHand") == true ? 1 : Rest, step);
        _right = Mathf.Lerp(_right, Holds?.Invoke("RightHand") == true ? 1 : Rest, step);
        Close(sk, "Left", _left);
        Close(sk, "Right", _right);
    }

    void Close(Skeleton3D sk, string side, float amount)
    {
        // Each finger's bones point along their own +Y; turning about +X curls the tip toward the palm.
        for (var f = 0; f < Fingers.Length; f++)
        {
            var joints = new[] { "Proximal", "Intermediate", "Distal" };
            for (var j = 0; j < 3; j++)
            {
                var bone = _bones[side + Fingers[f] + joints[j]];
                if (bone < 0) continue;
                var curl = new Quaternion(Vector3.Right, Mathf.DegToRad(Bend[j] * amount));
                if (j == 0) curl = new Quaternion(Vector3.Forward, Mathf.DegToRad(Fan[f] * amount * (side == "Left" ? -1 : 1))) * curl;
                sk.SetBonePoseRotation(bone, sk.GetBoneRest(bone).Basis.GetRotationQuaternion() * curl);
            }
        }
        // The thumb comes across the front of the grip and bends over it.
        var thumbs = new[] { "Metacarpal", "Proximal", "Distal" };
        for (var j = 0; j < 3; j++)
        {
            var bone = _bones[side + "Thumb" + thumbs[j]];
            if (bone < 0) continue;
            var across = new Quaternion(Vector3.Forward, Mathf.DegToRad((j == 0 ? 14 : 0) * amount * (side == "Left" ? -1 : 1)));
            var curl = new Quaternion(Vector3.Right, Mathf.DegToRad(ThumbBend[j] * amount));
            sk.SetBonePoseRotation(bone, sk.GetBoneRest(bone).Basis.GetRotationQuaternion() * across * curl);
        }
    }
}

/// <summary>
/// Keeps what a body holds out of the ground: a blade or staff that would dip into the earth, a step or a slope (or a
/// swing) carrying its tip down, is tipped up at the wrist just far enough to clear it, and eased back when there's
/// room again. A long one (a greatsword, a staff) is carried with its end well up off the ground, never trailing. Every figure has one; it looks only at what hangs from a hand.
/// </summary>
public partial class HeldGuard : Node
{
    /// <summary>How close to the ground a tip may come, in metres.</summary>
    const float Margin = 0.05f;

    /// <summary>A piece reaching further than this from the hand is a long one, and is carried with its end this high.</summary>
    const float LongReach = 0.85f, LongClearance = 0.35f;

    sealed class Held
    {
        public Basis Base;
        public Vector3[] Corners = []; // the corners of its parts, in its own space
        public float Reach; // how far its far end is from the grip
        public Quaternion Lift = Quaternion.Identity;
    }

    readonly Dictionary<ulong, Held> _held = [];
    Node3D? _figure;
    double _next;
    List<BoneAttachment3D> _hands = [];

    /// <summary>How far the pieces are tipped up from how they're held, in degrees (the self-test).</summary>
    public float Lifted => _held.Values.Select(h => Mathf.RadToDeg(h.Lift.GetAngle())).DefaultIfEmpty(0).Max();

    public override void _Ready() => _figure = GetParent() as Node3D;

    public override void _Process(double delta)
    {
        if (_figure is null || !_figure.IsVisibleInTree()) return;
        // Only where it can be seen: up close, every frame (a stride or a swing moves it that fast).
        if (GetViewport()?.GetCamera3D() is not { } cam || cam.GlobalPosition.DistanceTo(_figure.GlobalPosition) > 30) return;
        Guard(delta);
    }

    /// <summary>Looks at each held piece now, and lifts any that's in the ground.</summary>
    public void Guard(double delta = 1)
    {
        if (_figure is null) return;
        // The hands are looked for again now and then (gear put on, taken off), not every frame.
        if ((_next -= delta) <= 0 || _hands.Any(h => !IsInstanceValid(h)))
        {
            _next = 1;
            _hands = [.. _figure.FindChildren("*", "BoneAttachment3D", true, false).OfType<BoneAttachment3D>()
                .Where(b => b.BoneName.ToString() is var bone && (bone.Contains("Hand", StringComparison.OrdinalIgnoreCase) || bone.StartsWith("handslot")))];
        }
        var feet = _figure.GlobalPosition.Y;
        foreach (var hand in _hands)
        {
            foreach (var piece in hand.GetChildren().OfType<Node3D>())
            {
                var id = piece.GetInstanceId();
                if (!_held.TryGetValue(id, out var h)) _held[id] = h = Measure(piece);
                if (h.Reach < 0.3f) continue; // a dagger, a mug: nothing to catch the ground
                var grip = piece.GlobalPosition;
                var tip = h.Corners.Select(c => piece.GlobalTransform * c).MinBy(c => c.Y); // whichever end hangs lowest
                // A long piece (a greatsword, a staff, an axe on a long haft) is carried with its end well up, not trailing.
                var clear = h.Reach > LongReach ? LongClearance : Margin;
                var ground = Math.Max(City.FloorAt(tip), feet) + clear;
                if (tip.Y < ground)
                {
                    // Turned about the line across the blade, at the grip, so the tip rises just clear (and a little more).
                    var along = tip - grip;
                    if (along.Length() < 0.15f) continue; // the grip itself in the ground: nothing a wrist can do
                    var axis = along.Cross(Vector3.Up);
                    if (axis.LengthSquared() < 1e-4f * along.LengthSquared()) axis = _figure.GlobalBasis.X; // straight down: tipped forward
                    var parent = hand.GlobalBasis.Orthonormalized();
                    var angle = Mathf.Asin(Mathf.Clamp((ground - tip.Y + 0.04f) / Math.Max(0.1f, along.Length()), 0, 1));
                    h.Lift = (new Quaternion((parent.Inverse() * axis).Normalized(), angle) * h.Lift).Normalized();
                }
                else if (tip.Y > ground + 0.25f && h.Lift != Quaternion.Identity)
                    h.Lift = h.Lift.Slerp(Quaternion.Identity, 0.2f).Normalized();
                piece.Basis = new Basis(h.Lift) * h.Base;
            }
        }
        // Forget what was let go of.
        foreach (var gone in _held.Keys.Where(k => GodotObject.InstanceFromId(k) is not Node3D n || !IsInstanceValid(n)).ToList()) _held.Remove(gone);
    }

    static Held Measure(Node3D piece)
    {
        var h = new Held { Base = piece.Basis };
        var corners = new List<Vector3>();
        foreach (var mi in piece.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
        {
            var t = Transform3D.Identity;
            for (Node? n = mi; n is not null && n != piece; n = n.GetParent())
                if (n is Node3D n3) t = n3.Transform * t;
            var box = mi.GetAabb();
            for (var c = 0; c < 8; c++)
            {
                // In the piece's own space, less its own turn (that's what's lifted): the corner's reach from the grip.
                corners.Add(t * box.GetEndpoint(c));
                h.Reach = Math.Max(h.Reach, (h.Base * (t * box.GetEndpoint(c))).Length());
            }
        }
        h.Corners = [.. corners];
        return h;
    }
}
