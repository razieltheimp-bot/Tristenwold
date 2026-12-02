using Godot;

namespace Tristinwold.Game;

/// <summary>
/// The scanned ships made solid: their real decks, cabins and holds to walk, and their real sides to fetch up against,
/// whether they're riding at anchor in the bay, tied up at a quay, or under sail. Their small gear (the boat on its
/// chocks, casks, coils of rope, the rigging and the sails) isn't: nobody gets wedged on a lifeboat. And every one of
/// them knows where her planks are under someone, so a body that's on her stays on her and isn't sent down to the
/// seabed under her keel (see <see cref="City.Decks"/>).
/// </summary>
public static class Hulls
{
    /// <summary>The layer a hull's body is on as well as the world's own: how the planks under someone are found.</summary>
    public const uint Layer = 1u << 19;

    /// <summary>Every solid hull afloat, with the box her shapes fill, in her body's own space.</summary>
    static readonly List<(StaticBody3D Body, Aabb Box)> _afloat = [];

    /// <summary>A ship's shapes, made once for each mesh however many of her sisters lie in the bay.</summary>
    static readonly Dictionary<Mesh, Shape3D> _shapes = [];

    static bool Walkable(MeshInstance3D m)
    {
        var name = m.Name.ToString();
        return m.Mesh is not null && !name.Contains("rigging") && !name.Contains("sails") && !name.Contains("details");
    }

    /// <summary>
    /// The model's own hull made solid, on the hold she sits in (the hold keeps still; the model may roll a little on
    /// the swell over it). Returns the body.
    /// </summary>
    public static StaticBody3D SolidHull(Node3D hold, Node3D model)
    {
        var body = new StaticBody3D { CollisionLayer = 1 | Layer };
        hold.AddChild(body);
        Aabb? box = null;
        foreach (var m in model.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(Walkable))
        {
            if (!_shapes.TryGetValue(m.Mesh, out var shape)) _shapes[m.Mesh] = shape = m.Mesh.CreateTrimeshShape();
            // Where the mesh sits in the hold: up through the model's own nodes (the hold needn't be in the world yet).
            var at = Transform3D.Identity;
            for (Node? n = m; n is not null && n != hold; n = n.GetParent())
                if (n is Node3D n3) at = n3.Transform * at;
            body.AddChild(new CollisionShape3D { Shape = shape, Transform = at });
            var b = at * m.Mesh.GetAabb();
            box = box is { } so ? so.Merge(b) : b;
        }
        if (box is { } all) _afloat.Add((body, all));
        return body;
    }

    /// <summary>
    /// The planks under a point on any solid hull (her deck, or the floor of her hold or cabin if that's where they
    /// are), or null if they're not over one. From above her (a dragon's back, or a leap) it's whatever they'd come down
    /// on; from under her keel, her top deck.
    /// </summary>
    public static float? DeckUnder(Vector3 at)
    {
        _afloat.RemoveAll(h => !GodotObject.IsInstanceValid(h.Body));
        foreach (var (body, box) in _afloat)
        {
            if (!body.IsInsideTree()) continue;
            var to = body.GlobalTransform;
            var l = to.AffineInverse() * at;
            if (l.X < box.Position.X || l.X > box.End.X || l.Z < box.Position.Z || l.Z > box.End.Z) continue;
            var (bottom, top) = (box.Position.Y - 0.5f, box.End.Y + 0.5f);
            var from = l.Y < bottom ? top : l.Y + 1f; // from about their waist: under a cabin roof, not on top of it
            var ray = PhysicsRayQueryParameters3D.Create(to * (l with { Y = from }), to * (l with { Y = bottom }), Layer);
            ray.HitBackFaces = false;
            var hit = body.GetWorld3D().DirectSpaceState.IntersectRay(ray);
            if (hit.Count > 0 && ((Vector3)hit["normal"]).Y > 0.7f) return ((Vector3)hit["position"]).Y;
        }
        return null;
    }

    /// <summary>How many solid hulls there are about the world just now.</summary>
    public static int Count => _afloat.Count(h => GodotObject.IsInstanceValid(h.Body) && h.Body.IsInsideTree());
}
