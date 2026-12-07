using Godot;

namespace Tristinwold.Game;

/// <summary>
/// How the hero is seen and steered, as the player set it (both off unless asked for). First person: the camera
/// comes in to the hero's own eyes, at whatever height they stand just now (a tall race, a golem worn, a bear's
/// shape), and their own body is hidden from them, though it still casts its shadow; their hands, and whatever's in
/// them, are held up in their sight instead (see PlayerHands); on a mount, or sat at a wheel, the view is as it always was. Arrow keys: Up and Down walk forward and back, and Left and Right turn the hero,
/// the view turning with them; W, A, S, D and the mouse go on working beside them.
/// </summary>
public partial class Player
{
    /// <summary>The player asked for first person (the start screen's setting, or F4 in the game).</summary>
    public static bool FirstPersonWanted { get; set; }
    /// <summary>The arrow keys walk and turn the hero.</summary>
    public static bool ArrowSteer { get; set; }
    /// <summary>How fast Left and Right turn the hero, in radians a second.</summary>
    public const float ArrowTurn = 2.4f;

    bool _firstPerson;
    (float Length, Vector3 At) _thirdArm = (5, new Vector3(Shoulder, 0, 0));
    Node? _unseen;
    double _unseenIn;
    readonly Dictionary<GeometryInstance3D, GeometryInstance3D.ShadowCastingSetting> _shadowsWere = [];

    /// <summary>Through the hero's own eyes just now.</summary>
    public bool InFirstPerson => _firstPerson;

    /// <summary>Each frame: the arrows' turn, and the view in to the hero's eyes or back out behind them.</summary>
    void TendView(double delta)
    {
        if (ArrowSteer && !Scripted && !Keys.Typing && GetViewport()?.GuiGetFocusOwner() is not BaseButton)
        {
            var turn = (Keys.Held("arrow_right") ? 1 : 0) - (Keys.Held("arrow_left") ? 1 : 0);
            if (turn != 0) Look(new Vector2(turn * ArrowTurn * (float)delta, 0));
        }
        if (Seat is not null) return; // sat at a wheel or on a box, they see through their own eyes already
        var want = FirstPersonWanted && Mount is null && !Downed;
        if (want)
        {
            // Anything that set the arm's length since (a golem put on, a shape taken) is what to go back out to.
            if (_arm.SpringLength > 0) _thirdArm = (_arm.SpringLength, _arm.Position);
            (_arm.SpringLength, _arm.Position) = (0, Vector3.Zero);
            _firstPerson = true;
            if (_unseen != Figure || (_unseenIn -= delta) <= 0) Unsee();
        }
        else if (_firstPerson)
        {
            _firstPerson = false;
            (_arm.SpringLength, _arm.Position) = _thirdArm;
            See();
        }
    }

    /// <summary>The hero's own body out of their sight, its shadow left on the ground (and anything put in its hands since).</summary>
    void Unsee()
    {
        if (_unseen != Figure) _shadowsWere.Clear();
        _unseen = Figure;
        _unseenIn = 0.5;
        foreach (var mesh in Figure.FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>())
        {
            if (mesh.CastShadow == GeometryInstance3D.ShadowCastingSetting.ShadowsOnly) continue;
            _shadowsWere[mesh] = mesh.CastShadow;
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
        }
    }

    void See()
    {
        foreach (var (mesh, was) in _shadowsWere)
            if (IsInstanceValid(mesh)) mesh.CastShadow = was;
        _shadowsWere.Clear();
        _unseen = null;
    }

    /// <summary>Into first person or out of it (F4, or the phone's button).</summary>
    public void ToggleFirstPerson() => FirstPersonWanted = !FirstPersonWanted;

    /// <summary>The arm's length just now, and how many of the body's meshes are hidden (for the self-test).</summary>
    public (float Arm, int Hidden) ViewForTest => (_arm.SpringLength, _shadowsWere.Count(m => IsInstanceValid(m.Key) && m.Key.CastShadow == GeometryInstance3D.ShadowCastingSetting.ShadowsOnly));
    public void TendViewForTest(double delta) => TendView(delta);
}
