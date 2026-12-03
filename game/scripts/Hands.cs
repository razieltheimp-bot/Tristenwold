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
/// Keeps what a body holds out of the ground. A blade, a staff or a crossbow that a stance, a stride, a step or a slope
/// would carry down into the earth is turned at the wrist by the least that keeps every part of it clear (a long one,
/// well clear), and eased back when there's room again; a long-armed hero's hands hang about the knee, so a long piece
/// may be carried level, or up. One too long for any turn to clear (a forged greataxe taller than its bearer) is slid up
/// through the grip, as a long haft is held low. It's worked out afresh each frame from where the hand is now, keeping
/// to how it's carried while that still clears, so nothing builds up or flips about. Every figure has one; it looks only
/// at what hangs from a hand. A figure in a scene of its own (the hero on the pack's plinth) has only its own feet for ground.
/// </summary>
public partial class HeldGuard : Node
{
    /// <summary>How close to the ground a piece may come, in metres.</summary>
    const float Margin = 0.05f;

    /// <summary>A piece reaching further than this from the hand (in metres) is a long one, and is carried with its end this high when it can be.</summary>
    const float LongReach = 0.85f, LongClearance = 0.35f;

    /// <summary>A piece reaching further than this is held up in both hands (see <see cref="HoldsLong"/>).</summary>
    const float StanceReach = 1.2f;

    /// <summary>The furthest a piece is turned from how it's held, in degrees, and the step tried; turns past
    /// <see cref="EasyLift"/> are only for keeping it out of the ground at all, not for carrying it high.</summary>
    const int MaxLift = 170, Step = 10, EasyLift = 80;

    sealed class Held
    {
        public Basis Base; // how it's held, unturned
        public Vector3 Pos; // where, unraised
        public Basis WrittenBasis; // what was last put on it here (anything else means it was moved by someone else: that's the new hold)
        public Vector3 WrittenPos;
        public Vector3[] Corners = []; // the corners of its parts, in its own space
        public Vector3 Far; // its far end, in its own space
        public float Reach; // how far its far end is from the grip, in the hand's units
        public float Angle; // degrees turned now
        public Vector3 Axis = Vector3.Right; // what it's turned about, in the hand's space
        public float Raise; // metres slid up through the grip
    }

    readonly Dictionary<ulong, Held> _held = [];
    Node3D? _figure;
    double _next;
    List<BoneAttachment3D> _hands = [];

    /// <summary>Whether a hand holds something long: a greataxe, a staff, a heavy crossbow, held up in both hands rather than at the hip.</summary>
    public bool HoldsLong { get; private set; }

    /// <summary>How far the pieces are turned from how they're held, in degrees (the self-test).</summary>
    public float Lifted => _held.Values.Select(h => Math.Abs(h.Angle)).DefaultIfEmpty(0).Max();

    readonly HashSet<ulong> _watched = [];
    bool _near;
    double _look;

    public override void _Ready() => _figure = GetParent() as Node3D;

    public override void _Process(double delta)
    {
        // Only where it can be seen: up close, every frame (a stride or a swing moves it that fast).
        _near = _figure is not null && _figure.IsVisibleInTree() && GetViewport()?.GetCamera3D() is { } cam && cam.GlobalPosition.DistanceTo(_figure.GlobalPosition) <= 30;
        // Looked at once the bones are posed for the frame (the clip, then the stretch to the figure's proportions), as
        // what's held is drawn; a figure whose bones don't move this frame keeps what it was given.
        // The bones are looked for now and then (a change of look builds a new body), not every frame.
        if (!_near || ((_look -= delta) > 0 && _watched.Count > 0)) return;
        _look = 2;
        foreach (var sk in _figure!.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>())
            if (_watched.Add(sk.GetInstanceId())) sk.SkeletonUpdated += () => { if (_near && IsInstanceValid(this)) Guard(GetProcessDeltaTime()); };
    }

    /// <summary>Looks at each held piece now, and turns up (or slides up) any that would be in the ground.</summary>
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
        var ease = (float)Math.Min(1, delta * 4);
        var holdsLong = false;
        var feet = _figure.GlobalPosition.Y;
        // The world's floor only for a figure in the world: on the pack's plinth, the town's floor would be metres above it.
        var inWorld = _figure.GetWorld3D() is { } w && w == GetTree()?.Root?.World3D;
        foreach (var hand in _hands)
        {
            // Where the hand is now, from the posed bones (the attachment may not have caught up yet).
            var at = hand.GetParent() is Skeleton3D bones && bones.FindBone(hand.BoneName) is var b and >= 0 ? bones.GlobalTransform * bones.GetBoneGlobalPose(b) : hand.GlobalTransform;
            var turn = at.Basis.Orthonormalized();
            var scale = at.Basis.Scale.Length() / Mathf.Sqrt(3);
            foreach (var piece in hand.GetChildren().OfType<Node3D>())
            {
                if (!piece.Visible) continue;
                var id = piece.GetInstanceId();
                if (!_held.TryGetValue(id, out var h) || !Same(piece.Basis, h.WrittenBasis) || !piece.Position.IsEqualApprox(h.WrittenPos))
                    _held[id] = h = Measure(piece);
                var reach = h.Reach * scale;
                if (h.Corners.Length > 0 && reach > StanceReach) holdsLong = true;
                if (reach < 0.3f || h.Corners.Length == 0) continue; // a dagger, a mug: nothing to catch the ground
                var far = at * (h.Pos + h.Base * h.Far);
                var floor = inWorld ? Math.Max(City.FloorAt(far), feet) : feet;
                var (ground, well) = (floor + Margin, floor + (reach > LongReach ? LongClearance : Margin));
                // Turned about the line across it, at the grip, so its far end rises.
                var along = at.Basis * (h.Base * h.Far);
                var across = along.Cross(Vector3.Up);
                if (across.LengthSquared() < 1e-4f * along.LengthSquared()) across = _figure.GlobalBasis.X; // straight down: tipped forward
                var axis = (turn.Inverse() * across).Normalized();
                float Lowest(Vector3 about, float degrees)
                {
                    var basis = new Basis(about, Mathf.DegToRad(degrees)) * h.Base;
                    var low = float.MaxValue;
                    foreach (var c in h.Corners) low = Math.Min(low, (at * (h.Pos + basis * c)).Y);
                    return low;
                }
                // The least turn (up or back) that carries it well clear; failing that, the least that keeps it out of the
                // ground at all (a crossbow at the knee, carried level); failing that, whatever leaves it highest.
                int? wellAt = null, clearAt = null;
                var (bestAt, best) = (0, float.MinValue);
                for (var d = 0; d <= MaxLift; d += Step)
                {
                    foreach (var s in d == 0 ? [0] : new[] { d, -d })
                    {
                        var low = Lowest(axis, s);
                        if (low > best + 0.01f) (bestAt, best) = (s, low);
                        clearAt ??= low >= ground ? s : null;
                        if (d <= EasyLift) wellAt ??= low >= well ? s : null;
                    }
                    if (wellAt is not null || (clearAt is not null && d >= EasyLift)) break;
                }
                var want = wellAt ?? clearAt ?? bestAt;
                var enough = wellAt is not null ? well : clearAt is not null ? ground : best; // how high the chosen turn carries it
                // Kept as it's carried while that still does (nothing flips about); otherwise turned at once, never a frame in the ground.
                if (Lowest(h.Axis, h.Angle) < enough - 0.02f) (h.Angle, h.Axis) = (want, axis);
                else if (Math.Abs(want) < Math.Abs(h.Angle))
                {
                    // Room again: eased back towards the lesser turn, only as far as still clears.
                    var eased = Math.Abs(h.Angle - want) < 2 ? want : Mathf.Lerp(h.Angle, want, ease);
                    if (Lowest(h.Axis, eased) >= enough - 0.02f) h.Angle = eased;
                    if (h.Angle == want) h.Axis = axis;
                }
                var basis = h.Angle == 0 ? h.Base : new Basis(h.Axis, Mathf.DegToRad(h.Angle)) * h.Base;
                // Still in the ground at its best turn: slid up through the grip (up to most of its length), as a long haft is held low.
                var short_ = Math.Max(0, ground - Lowest(h.Axis, h.Angle));
                var raise = Math.Min(short_, reach * 0.6f);
                h.Raise = raise >= h.Raise ? raise : Mathf.Lerp(h.Raise, raise, ease);
                piece.Basis = basis;
                piece.Position = h.Raise > 0.001f ? h.Pos + at.Basis.Inverse() * (Vector3.Up * h.Raise) : h.Pos;
                (h.WrittenBasis, h.WrittenPos) = (piece.Basis, piece.Position);
            }
        }
        HoldsLong = holdsLong;
        // Forget what was let go of.
        foreach (var gone in _held.Keys.Where(k => GodotObject.InstanceFromId(k) is not Node3D n || !IsInstanceValid(n)).ToList()) _held.Remove(gone);
    }

    /// <summary>The same turn, allowing for what a node loses storing it.</summary>
    static bool Same(Basis a, Basis b) => (a.X - b.X).LengthSquared() + (a.Y - b.Y).LengthSquared() + (a.Z - b.Z).LengthSquared() < 1e-4f;

    static Held Measure(Node3D piece)
    {
        var h = new Held { Base = piece.Basis, Pos = piece.Position, WrittenBasis = piece.Basis, WrittenPos = piece.Position };
        var corners = new List<Vector3>();
        // The piece itself may be the mesh (a class's own crossbow is one), or hold its parts.
        var meshes = piece.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().ToList();
        if (piece is MeshInstance3D own) meshes.Add(own);
        foreach (var mi in meshes)
        {
            if (!mi.Visible) continue;
            var t = Transform3D.Identity;
            for (Node? n = mi; n is not null && n != piece; n = n.GetParent())
                if (n is Node3D n3) t = n3.Transform * t;
            var box = mi.GetAabb();
            for (var c = 0; c < 8; c++)
            {
                // In the piece's own space, less its own turn (that's what's turned): the corner's reach from the grip.
                var corner = t * box.GetEndpoint(c);
                corners.Add(corner);
                var reach = (h.Base * corner).Length();
                if (reach > h.Reach) (h.Reach, h.Far) = (reach, corner);
            }
        }
        h.Corners = [.. corners];
        return h;
    }
}
