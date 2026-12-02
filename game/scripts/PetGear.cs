using Godot;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

/// <summary>
/// What a pet wears, on the pet: a helm on its skull (a leather cap, a steel one with a nasal, horns, a crown, a
/// wizard's hat) and barding over its back (hide, or steel plates), each in its piece's colour. Every beast is
/// measured from its own body: a skinned creature from the vertices its head bone moves and the trunk behind them,
/// a beast built from shapes from its head and trunk parts, so a wolf's helm sits on a wolf's skull and a bear's
/// barding covers a bear. The pieces hang from the head bone and the back bone, so they nod and sway with them.
/// </summary>
public static class PetGear
{
    const string Tag = "PetGear";

    /// <summary>Puts the pack's worn helm and armour on a beast (taking off what it wore before).</summary>
    public static void Wear(Body body, Pack pack)
    {
        foreach (var old in body.FindChildren(Tag + "*", "", true, false).ToList()) { old.GetParent()?.RemoveChild(old); old.QueueFree(); }
        var helm = pack.WornIn(Slot.Head);
        var armour = pack.WornIn(Slot.Body);
        if (helm is null && armour is null) return;
        if (Measure(body) is not { } m) return;
        if (helm is not null && m.Head is { } head) Hang(body, m, head.Mount, head.Bone, Helm(helm, head.Radius), head.At);
        if (armour is not null) Hang(body, m, m.Back.Mount, m.Back.Bone, Barding(armour, m.Back.HalfWidth, m.Back.HalfHeight, m.Back.Length), m.Back.At);
    }

    /// <summary>What was measured on a body, in words (for the picture tour).</summary>
    public static string Describe(Body body) => Measure(body) is not { } m ? "nothing measured"
        : $"skeleton {m.Skeleton?.Name}, head {(m.Head is { } h ? $"bone {(m.Skeleton is { } k && h.Bone >= 0 ? k.GetBoneName(h.Bone) : "-")} at {h.At.Origin} r {h.Radius:0.00} facing {h.At.Basis.Z}" : "none")}, back bone {(m.Skeleton is { } k2 && m.Back.Bone >= 0 ? k2.GetBoneName(m.Back.Bone) : "-")} at {m.Back.At.Origin} w {m.Back.HalfWidth:0.00} h {m.Back.HalfHeight:0.00} len {m.Back.Length:0.00} facing {m.Back.At.Basis.Z}, bounds {Models.Bounds(body)}";

    /// <summary>How many pieces a body has on (the self-test counts).</summary>
    public static int Count(Body body) => body.FindChildren(Tag + "_*", "", true, false).Count(n => n is Node3D { Name: var name } && !name.ToString().EndsWith("Mount"));

    /// <summary>Where something goes on the body, in the body's own space: <paramref name="At"/> faces the beast's front.</summary>
    sealed record Spot(Node3D? Mount, int Bone, Transform3D At, float Radius = 0, float HalfWidth = 0, float HalfHeight = 0, float Length = 0);
    sealed record Shape(Skeleton3D? Skeleton, Transform3D SkeletonToBody, Spot? Head, Spot Back);

    // ---- measuring -----------------------------------------------------------------------------------------------

    /// <summary>A node's place within <paramref name="root"/>, through every parent between (no need to be in the tree).</summary>
    static Transform3D Within(Node3D node, Node3D root)
    {
        var t = Transform3D.Identity;
        for (Node? n = node; n is not null && n != root; n = n.GetParent())
            if (n is Node3D n3) t = n3.Transform * t;
        return t;
    }

    /// <summary>Each skinned mesh's points in its skeleton's resting space, and the bone that moves each most (kept: a wolf is a wolf).</summary>
    static readonly Dictionary<ulong, List<(Vector3 At, int Bone)>> Skinned = [];

    static List<(Vector3 At, int Bone)> PointsOf(MeshInstance3D mi, Skeleton3D sk)
    {
        if (mi.Mesh is not ArrayMesh mesh) return [];
        var key = mesh.GetInstanceId() ^ ((ulong)sk.GetBoneCount() << 48);
        if (Skinned.TryGetValue(key, out var known)) return known;
        var points = new List<(Vector3, int)>();
        var skin = mi.Skin;
        var meshInSkeleton = Within(mi, sk);
        for (var s = 0; s < mesh.GetSurfaceCount(); s++)
        {
            var arrays = mesh.SurfaceGetArrays(s);
            var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var bonesV = arrays[(int)Mesh.ArrayType.Bones];
            var weightsV = arrays[(int)Mesh.ArrayType.Weights];
            if (verts.Length == 0 || bonesV.VariantType == Variant.Type.Nil || weightsV.VariantType == Variant.Type.Nil) continue;
            var bones = bonesV.AsInt32Array();
            var weights = weightsV.AsFloat32Array();
            var per = bones.Length / verts.Length;
            if (per == 0) continue;
            var step = Math.Max(1, verts.Length / 3000);
            for (var v = 0; v < verts.Length; v += step)
            {
                var k = 0;
                for (var j = 1; j < per; j++) if (weights[v * per + j] > weights[v * per + k]) k = j;
                var bind = bones[v * per + k];
                int bone;
                Vector3 at;
                if (skin is not null && bind < skin.GetBindCount())
                {
                    bone = skin.GetBindBone(bind) is var b and >= 0 ? b : sk.FindBone(skin.GetBindName(bind));
                    if (bone < 0) continue;
                    at = sk.GetBoneGlobalRest(bone) * skin.GetBindPose(bind) * verts[v];
                }
                else
                {
                    bone = bind;
                    at = meshInSkeleton * verts[v];
                }
                points.Add((at, bone));
            }
        }
        Skinned[key] = points;
        return points;
    }

    /// <summary>The bone that is the head: one called so, else an upper jaw, else the last of the neck.</summary>
    static int HeadBone(Skeleton3D sk)
    {
        var (best, score) = (-1, 0);
        for (var i = 0; i < sk.GetBoneCount(); i++)
        {
            var name = sk.GetBoneName(i).ToLowerInvariant();
            var s = name == "head" ? 6
                : (name.EndsWith("_head") || name.EndsWith(".head") || name.EndsWith("head")) && !name.Contains("bottom") ? 5
                : name.Contains("head") && !name.Contains("bottom") && !name.Contains("end") && !name.Contains("top") ? 4
                : name is "skull" or "jaw_upper" or "upper_jaw" ? 3 : 0;
            if (s > score) (best, score) = (i, s);
        }
        if (best >= 0) return best;
        for (var i = 0; i < sk.GetBoneCount(); i++) // the neck bone furthest from the root
            if (sk.GetBoneName(i).ToLowerInvariant().Contains("neck") && (best < 0 || Depth(sk, i) > Depth(sk, best))) best = i;
        return best;
    }

    static int Depth(Skeleton3D sk, int bone) { var d = 0; for (var b = sk.GetBoneParent(bone); b >= 0; b = sk.GetBoneParent(b)) d++; return d; }

    static bool Under(Skeleton3D sk, int bone, int top) { for (var b = bone; b >= 0; b = sk.GetBoneParent(b)) if (b == top) return true; return false; }

    static float Percentile(List<float> values, float p)
    {
        if (values.Count == 0) return 0;
        values.Sort();
        return values[Math.Clamp((int)(p * (values.Count - 1)), 0, values.Count - 1)];
    }

    static Shape? Measure(Body body)
    {
        // The points of the body in its own space, each marked with the bone (or part) it moves with, and whether it's the head.
        var points = new List<(Vector3 At, int Bone, bool Head)>();
        var sk = body.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().FirstOrDefault();
        var skToBody = sk is not null ? Within(sk, body) : Transform3D.Identity;
        var headBone = -1;
        if (sk is not null)
        {
            headBone = HeadBone(sk);
            foreach (var mi in body.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            {
                if (mi.Name.ToString().StartsWith(Tag) || !mi.Visible || mi.GetNodeOrNull<Skeleton3D>(mi.Skeleton) != sk) continue; // not a rider's
                foreach (var (at, bone) in PointsOf(mi, sk))
                    points.Add((skToBody * at, bone, headBone >= 0 && Under(sk, bone, headBone)));
            }
            if (headBone < 0 && points.Count > 0)
            {
                // No bone is called a head (a dog's are all "Bone.0nn"): the head is the bone carrying the most of what stands highest.
                var counts = points.GroupBy(p => p.Bone).Where(g => g.Count() >= Math.Max(12, points.Count / 40)).Select(g => (Bone: g.Key, Y: g.Average(p => p.At.Y))).ToList();
                if (counts.Count > 1)
                {
                    headBone = counts.MaxBy(c => c.Y).Bone;
                    for (var i = 0; i < points.Count; i++) points[i] = points[i] with { Head = Under(sk, points[i].Bone, headBone) };
                }
            }
        }
        if (points.Count < 20) // a beast built from shapes: the corners of its parts
        {
            points.Clear();
            sk = null;
            skToBody = Transform3D.Identity;
            var headPart = body.HeadPart;
            foreach (var mi in body.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            {
                if (mi.Name.ToString().StartsWith(Tag) || !mi.Visible) continue;
                var inHead = headPart is not null && (mi == headPart || headPart.IsAncestorOf(mi));
                var box = Within(mi, body) * mi.GetAabb();
                for (var c = 0; c < 8; c++) points.Add((box.GetEndpoint(c), -1, inHead));
            }
        }
        if (points.Count < 8) return null;

        var all = points.Aggregate(new Aabb(points[0].At, Vector3.Zero), (b, p) => b.Expand(p.At));
        var heads = points.Where(p => p.Head).Select(p => p.At).ToList();
        var centre = all.GetCenter();
        Vector3 forward;
        if (heads.Count >= 8)
        {
            var headCentre = heads.Aggregate(Vector3.Zero, (a, p) => a + p) / heads.Count;
            forward = (headCentre - centre) with { Y = 0 };
        }
        else forward = all.Size.X > all.Size.Z ? Vector3.Right : Vector3.Back;
        forward = forward.LengthSquared() < 1e-6f ? Vector3.Back : forward.Normalized();
        var side = forward.Cross(Vector3.Up).Normalized();
        var facing = Basis.LookingAt(forward, Vector3.Up, true); // +Z to the front

        // The head: a cap on the back of the skull (the snout runs on ahead), as wide as the skull, under the ears.
        Spot? head = null;
        if (heads.Count >= 8)
        {
            float T(Vector3 p) => p.Dot(forward);
            float U(Vector3 p) => p.Dot(side);
            var ts = heads.Select(T).ToList();
            var us = heads.Select(U).ToList();
            var ys = heads.Select(p => p.Y).ToList();
            var (t0, t1) = (Percentile(ts, 0.05f), Percentile(ts, 0.95f));
            var (u0, u1) = (Percentile(us, 0.1f), Percentile(us, 0.9f));
            var top = Percentile(ys, 0.9f);
            var length = Math.Max(0.02f, t1 - t0);
            var radius = Math.Clamp((u1 - u0) * 0.58f, length * 0.22f, length * 0.6f);
            var t = t0 + length * 0.38f;
            var u = (u0 + u1) / 2;
            // Only the points of the skull's back half say how high its crown is.
            var crown = heads.Where(p => Math.Abs(T(p) - t) < length * 0.25f).Select(p => p.Y).ToList();
            if (crown.Count > 4) top = Percentile(crown, 0.92f);
            var at = forward * t + side * u + Vector3.Up * (top - radius * 0.28f);
            head = sk is not null ? new Spot(null, headBone, new Transform3D(facing, at), radius) : new Spot(body.HeadPart, -1, new Transform3D(facing, at), radius);
        }

        // The back: the middle of the trunk (not the head, the legs or the tail), its top and its girth.
        var trunk = points.Where(p => !p.Head).ToList();
        if (trunk.Count < 8) trunk = points;
        var tt = trunk.Select(p => p.At.Dot(forward)).ToList();
        var (a, b) = (Percentile(tt, 0.03f), Percentile(tt, 0.97f));
        var span = Math.Max(0.05f, b - a);
        var floor = all.Position.Y + all.Size.Y * 0.35f; // above the legs
        var band = trunk.Where(p => p.At.Dot(forward) is var t && t > a + span * 0.28f && t < a + span * 0.72f && p.At.Y > floor).ToList();
        if (band.Count < 8) band = trunk;
        var bandU = band.Select(p => p.At.Dot(side)).ToList();
        var mid = (Percentile(bandU, 0.05f) + Percentile(bandU, 0.95f)) / 2;
        var halfWidth = Math.Max(0.03f, band.Select(p => Math.Abs(p.At.Dot(side) - mid)).ToList() is var w ? Percentile(w, 0.95f) : 0.1f);
        var backTop = Percentile(band.Select(p => p.At.Y).ToList(), 0.96f);
        var belly = Percentile(band.Select(p => p.At.Y).ToList(), 0.08f);
        var halfHeight = Math.Max(0.03f, (backTop - belly) / 2);
        var backAt = forward * (a + span * 0.5f) + side * mid + Vector3.Up * (backTop - halfHeight);
        var backBone = sk is not null ? band.Where(p => p.Bone >= 0).GroupBy(p => p.Bone).OrderByDescending(g => g.Count()).Select(g => g.Key).DefaultIfEmpty(-1).First() : -1;
        var back = new Spot(sk is null ? body.TorsoPart : null, backBone, new Transform3D(facing, backAt), 0, halfWidth, halfHeight, span * 0.46f);
        return new Shape(sk, skToBody, head, back);
    }

    /// <summary>Hangs a piece where it goes: from its bone (so it moves with it), its part, or the body itself.</summary>
    static void Hang(Body body, Shape m, Node3D? mount, int bone, Node3D piece, Transform3D at)
    {
        if (m.Skeleton is { } sk && bone >= 0)
        {
            var slot = new BoneAttachment3D { BoneName = sk.GetBoneName(bone), Name = $"{Tag}_{piece.Name}Mount" };
            sk.AddChild(slot);
            piece.Transform = sk.GetBoneGlobalRest(bone).AffineInverse() * m.SkeletonToBody.AffineInverse() * at;
            slot.AddChild(piece);
        }
        else if (mount is not null)
        {
            piece.Transform = Within(mount, body).AffineInverse() * at;
            mount.AddChild(piece);
        }
        else
        {
            piece.Transform = at;
            body.AddChild(piece);
        }
    }

    // ---- the pieces ------------------------------------------------------------------------------------------------

    static MeshInstance3D Part(Node3D parent, Mesh mesh, Material mat, Vector3 at, Vector3? turn = null, Vector3? scale = null)
    {
        var m = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Position = at, RotationDegrees = turn ?? Vector3.Zero, Scale = scale ?? Vector3.One };
        parent.AddChild(m);
        return m;
    }

    static Color Tint(Item item, string plain) => new(item.Tint ?? plain);

    /// <summary>A helm for a beast's head, <paramref name="r"/> across the skull, its front to +Z, sitting on its crown at the origin.</summary>
    static Node3D Helm(Item item, float r)
    {
        var helm = new Node3D { Name = $"{Tag}_Helm" };
        var kind = Garments.HeadOf(item.Id, item.Look, item.Metal);
        var steel = Armoury.Metal(Tint(item, "#9a9ea6"), 0.36f, item.Glow);
        var hide = Armoury.Leather("#" + Tint(item, "#6a4a30").ToHtml(false));
        switch (kind)
        {
            case "hat": // a wizard's pointed hat, a little askew
                var felt = Armoury.Cloth("#" + Tint(item, "#3a3a8a").ToHtml(false));
                Part(helm, new CylinderMesh { TopRadius = r * 1.5f, BottomRadius = r * 1.5f, Height = r * 0.08f, RadialSegments = 24 }, felt, Vector3.Zero);
                Part(helm, new CylinderMesh { TopRadius = 0, BottomRadius = r * 0.85f, Height = r * 2.4f, RadialSegments = 20 }, felt, new Vector3(0, r * 1.2f, -r * 0.1f), new Vector3(-12, 0, 6));
                break;
            case "crown":
                var gold = Armoury.Metal(Tint(item, "#e0b040"), 0.3f);
                Part(helm, new CylinderMesh { TopRadius = r * 0.95f, BottomRadius = r * 0.88f, Height = r * 0.35f, RadialSegments = 18, CapTop = false, CapBottom = false }, gold, new Vector3(0, r * 0.1f, 0));
                for (var i = 0; i < 7; i++)
                {
                    var ang = i * Mathf.Tau / 7;
                    Part(helm, new CylinderMesh { TopRadius = 0, BottomRadius = r * 0.14f, Height = r * 0.45f, RadialSegments = 4 }, gold, new Vector3(Mathf.Sin(ang) * r * 0.92f, r * 0.5f, Mathf.Cos(ang) * r * 0.92f));
                }
                Part(helm, new SphereMesh { Radius = r * 0.11f, Height = r * 0.22f }, new StandardMaterial3D { AlbedoColor = new Color("#c01818"), EmissionEnabled = true, Emission = new Color("#c01818"), EmissionEnergyMultiplier = 1.2f, Roughness = 0.1f }, new Vector3(0, r * 0.12f, r * 0.97f));
                break;
            default: // a cap: steel with a ridge and a nasal, or hide with a rolled rim (and horns, if it has them)
                var metal = kind == "cap"; // a helm (an iron one, a steel one): a leather cap is "leather"
                var mat = metal ? (Material)steel : hide;
                Part(helm, new SphereMesh { Radius = r, Height = r * 2, RadialSegments = 24, Rings = 12 }, mat, Vector3.Zero, scale: new Vector3(1, 0.62f, 1.15f));
                Part(helm, new TorusMesh { InnerRadius = r * 0.9f, OuterRadius = r * 1.04f, Rings = 28, RingSegments = 8 }, metal ? Armoury.Iron : Armoury.Leather("#2e2016"), new Vector3(0, -r * 0.05f, 0), scale: new Vector3(1, 0.7f, 1.15f));
                if (metal)
                {
                    Part(helm, new BoxMesh { Size = new Vector3(r * 0.14f, r * 0.2f, r * 2.1f) }, steel, new Vector3(0, r * 0.56f, 0), new Vector3(0, 0, 0), new Vector3(1, 1, 1));
                    Part(helm, new BoxMesh { Size = new Vector3(r * 0.18f, r * 0.75f, r * 0.08f) }, steel, new Vector3(0, -r * 0.25f, r * 1.14f), new Vector3(-12, 0, 0));
                }
                if (kind == "horned")
                    foreach (var s in new[] { -1, 1 })
                        Part(helm, new CylinderMesh { TopRadius = 0, BottomRadius = r * 0.2f, Height = r * 1.2f, RadialSegments = 10 }, Armoury.Leather("#e8dcc0"), new Vector3(s * r * 0.85f, r * 0.45f, 0), new Vector3(0, 0, -s * 55));
                break;
        }
        return helm;
    }

    /// <summary>
    /// Barding over a beast's back: a sheet curved over the trunk from flank to flank, <paramref name="length"/> along it,
    /// its front to +Z, round the origin (the middle of the trunk). Steel is studded in brass down the flanks and spine; hide has a row of dark studs down each flank.
    /// </summary>
    static Node3D Barding(Item item, float halfWidth, float halfHeight, float length)
    {
        var barding = new Node3D { Name = $"{Tag}_Barding" };
        var mat = item.Metal ? Armoury.Metal(Tint(item, "#9a9ea6"), 0.38f, item.Glow) : Armoury.Leather("#" + Tint(item, "#7a5a3a").ToHtml(false));
        mat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        var (rx, ry) = (halfWidth * 1.12f + 0.01f, halfHeight * 1.12f + 0.01f);
        var reach = Mathf.DegToRad(item.Metal ? 95 : 108); // how far down the flanks it hangs
        Part(barding, Shell(rx, ry, length, reach), mat, Vector3.Zero);
        var trim = item.Metal ? (Material)Armoury.Brass : Armoury.Leather("#2e2016");
        // Studs (on steel, brass rivets) in a row down each flank and along the spine, following the drape as it hugs in at the ends.
        Vector3 On(float v, float across, float lift = 1.01f)
        {
            var middle = Mathf.Sin(Mathf.Pi * v);
            var ang = across * reach * (0.82f + 0.18f * middle);
            var hug = (0.86f + 0.14f * middle) * lift;
            return new Vector3(Mathf.Sin(ang) * rx * hug, Mathf.Cos(ang) * ry * hug, -length / 2 + length * v);
        }
        var stud = new SphereMesh { Radius = rx * (item.Metal ? 0.035f : 0.025f), Height = rx * (item.Metal ? 0.07f : 0.05f), RadialSegments = 8, Rings = 4 };
        for (var i = 1; i < 8; i++)
            foreach (var across in item.Metal ? new[] { -0.85f, 0f, 0.85f } : [-0.93f, 0.93f])
                Part(barding, stud, trim, On(i / 8f, across));
        return barding;
    }

    /// <summary>A part of an elliptic tube: across from -<paramref name="reach"/> to +<paramref name="reach"/> radians from the top, along Z.</summary>
    static ArrayMesh Shell(float rx, float ry, float length, float reach)
    {
        const int Across = 20, Along = 10;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 At(int i, int j)
        {
            var v = (float)j / Along;
            var middle = Mathf.Sin(Mathf.Pi * v); // 0 at the ends, 1 over the middle of the back
            // Drawn in at the ends to hug the shoulders and haunches, and hanging lowest at the middle of each flank.
            var hang = reach * (0.82f + 0.18f * middle);
            var ang = -hang + 2 * hang * i / Across;
            var z = -length / 2 + length * v;
            var hug = 0.86f + 0.14f * middle;
            return new Vector3(Mathf.Sin(ang) * rx * hug, Mathf.Cos(ang) * ry * hug, z);
        }
        Vector3 Normal(int i)
        {
            var ang = -reach + 2 * reach * i / Across;
            return new Vector3(Mathf.Sin(ang) / rx, Mathf.Cos(ang) / ry, 0).Normalized();
        }
        for (var i = 0; i < Across; i++)
            for (var j = 0; j < Along; j++)
            {
                foreach (var (ii, jj) in new[] { (i, j), (i + 1, j), (i + 1, j + 1), (i, j), (i + 1, j + 1), (i, j + 1) })
                {
                    st.SetNormal(Normal(ii));
                    st.SetUV(new Vector2((float)ii / Across, (float)jj / Along));
                    st.AddVertex(At(ii, jj));
                }
            }
        return st.Commit();
    }
}
