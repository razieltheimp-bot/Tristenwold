using Godot;

namespace Tristinwold.Game;

/// <summary>
/// First person and the arrow keys (--view-only). F4 brings the camera in to the hero's own eyes and hides their body
/// from them (its shadow stays), lets them look right up, and takes them back out behind the shoulder; a seat taken
/// and left doesn't lose it. With the arrow keys on, Up walks the hero forward and Right turns them, the view with
/// them; with them off, the arrows do nothing.
/// </summary>
public partial class SelfTest
{
    async Task ViewTest()
    {
        var p = main.PlayerNode;
        await Frames(10);
        var (wasFirst, wasArrows) = (Player.FirstPersonWanted, Player.ArrowSteer);
        (Player.FirstPersonWanted, Player.ArrowSteer) = (false, false);
        await Teleport(new Vector3(-30, 0, 40));
        await Frames(5);
        var behind = p.ViewForTest.Arm;
        Check(!p.InFirstPerson && behind > 3, $"to begin with, the view's from behind the shoulder ({behind:0.0} m back)");

        // In to the hero's eyes.
        main.ToggleViewForTest();
        await Frames(10);
        var eyes = p.GlobalPosition + Vector3.Up * 1.6f;
        Check(p.InFirstPerson && p.ViewForTest.Arm == 0 && p.Camera.GlobalPosition.DistanceTo(eyes) < 0.6f, $"F4: through the hero's own eyes ({p.Camera.GlobalPosition.DistanceTo(eyes):0.00} m from them)");
        var meshes = p.Figure.FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>().ToList();
        Check(p.ViewForTest.Hidden > 0 && meshes.All(m => m.CastShadow == GeometryInstance3D.ShadowCastingSetting.ShadowsOnly), $"their own body's out of their sight, its shadow left ({p.ViewForTest.Hidden} of {meshes.Count} meshes)");
        p.Look(new Vector2(0, -3));
        await Frames(3);
        Check(-p.Camera.GlobalBasis.Z.Y > 0.9f, $"and they can look right up ({-p.Camera.GlobalBasis.Z.Y:0.00})");
        p.Look(new Vector2(0, 1.3f));

        // A seat taken and left keeps it.
        var at = p.GlobalPosition;
        p.SitAt(() => at + Vector3.Up);
        await Frames(5);
        p.StandUp(at);
        await Frames(5);
        Check(p.InFirstPerson && p.ViewForTest.Arm == 0, "sit down and stand up again: still through their eyes");

        // And back out.
        main.ToggleViewForTest();
        await Frames(10);
        Check(!p.InFirstPerson && Mathf.Abs(p.ViewForTest.Arm - behind) < 0.01f && meshes.Where(IsInstanceValid).All(m => m.CastShadow != GeometryInstance3D.ShadowCastingSetting.ShadowsOnly),
            $"F4 again: back out behind the shoulder, the body seen ({p.ViewForTest.Arm:0.0} m back)");

        // The arrow keys, off: nothing.
        p.LookToward(0, 0);
        await Frames(5);
        var (from, yaw) = (p.GlobalPosition, p.Rotation.Y);
        Input.ActionPress("arrow_up");
        Input.ActionPress("arrow_right");
        await Frames(30);
        Check(p.GlobalPosition.DistanceTo(from) < 0.3f && Mathf.Abs(p.Rotation.Y - yaw) < 0.01f, "with the arrow keys off, they do nothing");
        Input.ActionRelease("arrow_up");
        Input.ActionRelease("arrow_right");

        // On: Right turns the hero and the view with them, Up walks them the way they face.
        Player.ArrowSteer = true;
        Input.ActionPress("arrow_right");
        await Frames(30);
        Input.ActionRelease("arrow_right");
        var turned = Mathf.AngleDifference(yaw, p.Rotation.Y);
        var looks = -p.Camera.GlobalBasis.Z;
        var faces = -p.GlobalBasis.Z;
        Check(turned < -0.5f && new Vector2(looks.X, looks.Z).Normalized().Dot(new Vector2(faces.X, faces.Z).Normalized()) > 0.99f, $"Right turns the hero to the right, and the view with them ({Mathf.RadToDeg(-turned):0} degrees)");
        from = p.GlobalPosition;
        Input.ActionPress("arrow_up");
        await Frames(40);
        Input.ActionRelease("arrow_up");
        var went = p.GlobalPosition - from;
        Check(went.Length() > 1 && new Vector2(went.X, went.Z).Normalized().Dot(new Vector2(faces.X, faces.Z).Normalized()) > 0.95f, $"Up walks them the way they face ({went.Length():0.0} m)");
        from = p.GlobalPosition;
        Input.ActionPress("arrow_down");
        await Frames(30);
        Input.ActionRelease("arrow_down");
        went = p.GlobalPosition - from;
        Check(went.Length() > 0.5f && new Vector2(went.X, went.Z).Normalized().Dot(new Vector2(faces.X, faces.Z).Normalized()) < -0.9f, $"and Down walks them back ({went.Length():0.0} m)");
        await Frames(5);

        (Player.FirstPersonWanted, Player.ArrowSteer) = (wasFirst, wasArrows);
        await Frames(5);
    }
}
