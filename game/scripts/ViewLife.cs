using Godot;

namespace Tristinwold.Game;

/// <summary>Into first person and out of it from inside the game (F4, or the phone's View button); the choice is kept for next time.</summary>
public partial class Main
{
    void ToggleView()
    {
        _player.ToggleFirstPerson();
        StartScreen.Remember("firstPerson", Player.FirstPersonWanted ? "true" : "false");
        Sound.Ui("equip", -8);
        _hud.Toast(Player.FirstPersonWanted
            ? $"Through your own eyes.{(_player.Mount is not null ? " (Once you're off your mount.)" : "")}{(TouchMode ? "" : " F4 steps back out.")}"
            : "Back out behind your shoulder.", 4);
    }

    /// <summary>At a ship's wheel: through the hero's own eyes instead of from behind her stern (V at the wheel; remembered).</summary>
    public static bool HelmEyes { get; set; }

    /// <summary>V (or F4) at a ship's wheel: the hero's own eyes, or back out behind her stern.</summary>
    void ToggleHelmView()
    {
        HelmEyes = !HelmEyes;
        StartScreen.Remember("helmEyes", HelmEyes ? "true" : "false");
        _player.SeatView(HelmEyes ? null : OwnVessel.HelmView);
        if (_vessel is { } ship) _player.LookToward(ship.Rotation.Y, HelmEyes ? 0 : OwnVessel.HelmPitch);
        Sound.Ui("equip", -8);
        _hud.Toast(HelmEyes ? $"Through your own eyes, at her wheel.{(TouchMode ? "" : " V steps back out behind her.")}" : $"Back out behind her stern.{(TouchMode ? "" : " V for your own eyes.")}", 4);
    }

    public void ToggleViewForTest() => ToggleView();
    public void ToggleHelmViewForTest() => ToggleHelmView();
}
