using Godot;

namespace Tristinwold.Game;

/// <summary>
/// Shooting and casting at range: a quick click fires at once at whatever's nearest ahead, as fast as the move comes
/// ready again; holding the button down brings up a crosshair (the view closing in a little), marks the foe under it,
/// and letting go fires at that one, so a hero can pick the archer out of a crowd of wolves. Up-close moves fire on
/// the press as they always have.
/// </summary>
public partial class Player
{
    /// <summary>How long a press is held before it's aiming rather than a quick shot.</summary>
    public const double AimAfter = 0.25;

    /// <summary>How far off the crosshair a foe may stand and still be the one aimed at, in degrees.</summary>
    const float AimCone = 9;

    /// <summary>Holding a ranged move down: the crosshair is up.</summary>
    public bool Aiming { get; private set; }

    /// <summary>The foe under the crosshair while aiming; the next ranged move goes to them.</summary>
    public Enemy? Aimed { get; private set; }

    readonly Dictionary<string, double> _heldSince = [];
    readonly HashSet<string> _seenUp = [];
    CanvasLayer? _crosshair;
    Label3D? _aimMark;

    /// <summary>Whether a button's move is shot or cast from afar (a bow, a bolt of fire), and so can be aimed.</summary>
    public bool RangedMove(string action) => action switch
    {
        "attack" => Mount is null && _elemental is null && !(_merged > Now && _possessing) && Class.Primary.Range > 6,
        "spell" => Class.Signature.Range > 6,
        _ => false,
    };

    /// <summary>The two attack buttons, each frame the hero is free to act, then the crosshair.</summary>
    void Triggers(double delta)
    {
        // Typing, or back from a while of not being asked (a talk, a menu): nothing held carries over to fire on its own.
        if (Keys.Typing || Engine.GetPhysicsFrames() > _tended + 3) { _heldSince.Clear(); _seenUp.Clear(); Aiming = false; }
        Trigger("attack", Swing); // up close on the press; at range a quick click shoots, a held one aims
        Trigger("spell", Cast);
        TendAim(delta);
    }

    /// <summary>The move on one button: fired on the press, or (at range) on a quick release, or aimed while held.</summary>
    void Trigger(string action, Func<bool> fire)
    {
        if (!RangedMove(action))
        {
            _heldSince.Remove(action);
            if (Keys.Pressed(action)) fire();
            return;
        }
        // Down, having been seen up: a press begins (so a button still held from a talk or a menu never fires on its own).
        var down = Keys.Held(action);
        if (down && !_heldSince.ContainsKey(action) && _seenUp.Contains(action)) _heldSince[action] = Now;
        if (down) _seenUp.Remove(action); else _seenUp.Add(action);
        if (!_heldSince.TryGetValue(action, out var since)) return;
        if (down)
        {
            if (Now - since >= AimAfter) Aiming = true;
            return;
        }
        // Let go: a quick click shoots at the nearest ahead, a held one at the foe under the crosshair.
        _heldSince.Remove(action);
        var aimed = Aiming ? Aimed : null;
        if (_heldSince.Count == 0) Aiming = false;
        _shootAt = aimed;
        fire();
        _shootAt = null;
    }

    Enemy? _shootAt;
    ulong _tended;

    /// <summary>Who a move at range goes to: the foe aimed at if they're still there and in reach, else the nearest ahead.</summary>
    Enemy? Target(double range, float cone)
    {
        if (range > 6 && _shootAt is { } aim && IsInstanceValid(aim) && aim.State != EnemyState.Dead && aim.GlobalPosition.DistanceTo(GlobalPosition) <= range + 2)
            return aim;
        return InFront(range, cone).FirstOrDefault();
    }

    /// <summary>Each frame: who's under the crosshair, the crosshair itself and the mark over them.</summary>
    void TendAim(double delta)
    {
        _tended = Engine.GetPhysicsFrames();
        if (Downed || _heldSince.Count == 0) Aiming = false;
        Aimed = Aiming ? UnderCrosshair() : null;
        if ((Aiming || _firstPerson) && _crosshair is null) AddChild(_crosshair = Crosshair());
        if (_crosshair is not null) _crosshair.Visible = Aiming || _firstPerson; // through their own eyes, it's always up
        if (Aimed is { } foe)
        {
            if (_aimMark is null || !IsInstanceValid(_aimMark))
            {
                _aimMark = new Label3D
                {
                    Text = "▼", FontSize = 64, OutlineSize = 12, PixelSize = 0.006f, Modulate = new Color("#ff5a3a"), OutlineModulate = new Color("#2a0a04"),
                    Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, RenderPriority = 12,
                };
                GetParent().AddChild(_aimMark);
            }
            _aimMark.Visible = true;
            _aimMark.GlobalPosition = foe.GlobalPosition + Vector3.Up * (TopOf(foe) + 0.35f + 0.08f * Mathf.Sin((float)Now * 6));
        }
        else if (_aimMark is not null && IsInstanceValid(_aimMark)) _aimMark.Visible = false;
    }

    /// <summary>How tall a foe stands, near enough (for where the mark floats and where a shot aims).</summary>
    static float TopOf(Enemy e) => Math.Max(0.8f, Models.Bounds(e.Figure).End.Y);

    /// <summary>The foe nearest the middle of the view, within reach of the move and a few degrees of the crosshair.</summary>
    Enemy? UnderCrosshair()
    {
        if (!IsInstanceValid(Camera)) return null;
        var eye = Camera.GlobalPosition;
        var look = -Camera.GlobalBasis.Z;
        var reach = Math.Max(Class.Primary.Range, Class.Signature.Range) + 2;
        Enemy? best = null;
        var bestAngle = AimCone;
        foreach (var e in Foes())
        {
            if (e.GlobalPosition.DistanceTo(GlobalPosition) > reach) continue;
            var chest = e.GlobalPosition + Vector3.Up * Math.Max(0.5f, e.Figure.Scale.Y * 0.8f);
            // How far off the crosshair, less how much of the view it fills: a bear is easier to land on than a rat.
            var off = Mathf.RadToDeg(look.AngleTo((chest - eye).Normalized())) - Mathf.RadToDeg(Mathf.Atan2(e.Figure.Scale.X * 0.6f, Math.Max(1, chest.DistanceTo(eye))));
            if (off < bestAngle) { best = e; bestAngle = off; }
        }
        return best;
    }

    static CanvasLayer Crosshair()
    {
        var layer = new CanvasLayer { Layer = 5, Name = "Crosshair" };
        var mid = new CenterContainer { AnchorRight = 1, AnchorBottom = 1, MouseFilter = Control.MouseFilterEnum.Ignore };
        mid.AddChild(new Label
        {
            Text = "+", MouseFilter = Control.MouseFilterEnum.Ignore,
            LabelSettings = new LabelSettings { FontSize = 40, FontColor = new Color(1, 0.95f, 0.85f, 0.9f), OutlineSize = 6, OutlineColor = new Color(0, 0, 0, 0.7f) },
        });
        layer.AddChild(mid);
        return layer;
    }

    public void AimForTest(Enemy? at) { Aiming = at is not null; Aimed = at; }

    /// <summary>Fires a move as a released aim would, at <paramref name="at"/> (the self-test).</summary>
    public bool ShootAtForTest(Enemy at, bool spell = false)
    {
        _shootAt = at;
        try { return spell ? Cast() : Swing(); }
        finally { _shootAt = null; }
    }
}
