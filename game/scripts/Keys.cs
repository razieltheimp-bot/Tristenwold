using Godot;

namespace Tristinwold.Game;

/// <summary>
/// The game's keys, quiet while the player is typing (the chat line, a name): Godot still counts a key pressed into a
/// text box as the action it's bound to, so without this, typing "jump" would open the journal and walk the hero. The
/// frame a line is sent or put away is quiet too, so the Enter that sends it doesn't open the chat again.
/// </summary>
public static class Keys
{
    static ulong _quietThrough;

    /// <summary>Whether a text box has the keyboard.</summary>
    public static bool Typing => (Engine.GetMainLoop() as SceneTree)?.Root?.GuiGetFocusOwner() is LineEdit or TextEdit;

    /// <summary>This frame and the next go quiet: a line was just sent, or put away.</summary>
    public static void Hush() => _quietThrough = Engine.GetProcessFrames() + 1;

    static bool Quiet => Typing || Engine.GetProcessFrames() <= _quietThrough;

    public static bool Pressed(StringName action) => !Quiet && Input.IsActionJustPressed(action);
    public static bool Held(StringName action) => !Quiet && Input.IsActionPressed(action);
    public static Vector2 Vector(StringName left, StringName right, StringName forward, StringName back) =>
        Quiet ? Vector2.Zero : Input.GetVector(left, right, forward, back);
}
