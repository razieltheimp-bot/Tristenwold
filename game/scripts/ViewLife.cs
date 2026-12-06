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

    public void ToggleViewForTest() => ToggleView();
}
