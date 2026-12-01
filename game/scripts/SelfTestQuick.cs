using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Shared;

namespace Tristinwold.Game;

/// <summary>
/// The quieter screen (--quick-only): a limit break is a small, half seen-through line over the chat and a line on the
/// chat log; a short word shows at the left while a long one goes only to the Chronicle, with a count of what's waiting
/// that clears when the journal's opened; and the gold bar over the quick keys fills as the hero earns experience.
/// </summary>
public partial class SelfTest
{
    /// <summary>Waits so many seconds by the clock on the wall, whole frames at a time (a timer's own count can run ahead on a loaded machine).</summary>
    async Task Seconds(double seconds)
    {
        var until = Time.GetTicksMsec() + (ulong)(seconds * 1000);
        while (Time.GetTicksMsec() < until) await Ticks(1);
    }

    async Task QuickTest()
    {
        var (p, hud) = (main.PlayerNode, main.HudNode);
        await Ticks(5);
        if (hud.WindowOpen) hud.ToggleWindow();

        // A limit break: small, half seen-through, just over the chat at the bottom left, and on the chat log.
        var began = Time.GetTicksMsec();
        hud.LimitBanner("Meteor", "Fire from the sky on all about.", new Color("#ff6a2a"));
        var line = hud.LimitLineForTest; // as it's put up, before a frame passes (a loaded machine's frame can outlast it)
        var chat = hud.ChatRectForTest;
        // Watched frame by frame till it's gone: how solid it ever got, and how long it stayed.
        var brightest = 0f;
        while (hud.LimitLineForTest is { } up && Time.GetTicksMsec() - began < 15000)
        {
            brightest = Math.Max(brightest, up.Alpha);
            await Ticks(1);
        }
        var stayed = (Time.GetTicksMsec() - began) / 1000.0;
        Check(line is { Largest: <= 22, Alpha: 0 } && hud.LimitLinePeak is > 0.2f and <= 0.6f && brightest <= hud.LimitLinePeak + 0.01f,
            $"a limit break's line is small, fades in, and is half seen-through at its brightest ({line}, made {hud.LimitLinePeak:0.00}, seen at most {brightest:0.00})");
        Check(hud.LimitLineForTest is null && stayed is > 2 and < 10, $"and gone again in about three seconds ({stayed:0.0}s)");
        var where = line!.Value.Where;
        Check(where.End.Y <= chat.Position.Y + 1 && where.Position.Y > chat.Position.Y - 90 && Math.Abs(where.Position.X - chat.Position.X) < 2 && where.Size.Y < 80,
            $"and sits just over the chat at the bottom left (line {where}, chat {chat})");
        Check(line.Value.Text.Contains("Meteor") && line.Value.Text.Contains("LIMIT BREAK"), $"it names the break ({line.Value.Text})");
        Check(hud.ChatPageText.Contains("Limit break: Meteor."), "and it's put on the chat log");
        Check(!hud.ChatShowing, $"without opening the chat over the game ({hud.ChatStateForTest})");

        // A short word shows a moment; a long one goes only to the journal, counted.
        hud.OpenJournal();
        await Ticks(2);
        hud.ToggleWindow();
        await Ticks(2);
        Check(hud.Unread == 0 && !hud.NewsMarkShowing, $"nothing waiting in the journal to begin with ({hud.NewsMarkText})");
        const string longWord = "Word from the shared world: Ronacse's banners have been seen on the north road, and the gate guards at Hollowheart are doubled.";
        var t0 = Time.GetTicksMsec();
        hud.Toast("You pick up 3 iron ore.");
        hud.Toast(longWord);
        var shown = hud.ToastText;
        await Ticks(2);
        Check(shown.Contains("You pick up 3 iron ore.") && !shown.Contains("Ronacse") && !hud.ToastText.Contains("Ronacse"),
            $"a short word shows at the left, a long one doesn't (at once: {shown}; {Time.GetTicksMsec() - t0} ms on: {hud.ToastText})");
        Check(hud.Heard("You pick up 3 iron ore.") && hud.Heard("Ronacse's banners"), $"both are in the Chronicle ({hud.Recent(3)})");
        Check(hud.Unread == 1 && hud.NewsMarkShowing && hud.NewsMarkText.Contains("journal") && hud.NewsMarkText.Contains('1'), $"and the screen says one thing's waiting in the journal ({hud.NewsMarkText})");

        main.HandleForTest(new Notice(NoticeKind.World, "Mira has founded a hall."));
        main.HandleForTest(new Notice(NoticeKind.Vann, "The keys are under the third stone.", "Vann"));
        await Ticks(2);
        Check(!hud.ToastText.Contains("Mira has founded") && !hud.ToastText.Contains("third stone") && hud.Heard("Mira has founded a hall.") && hud.Heard("third stone"),
            $"news from the shared world, short or not, goes only to the Chronicle ({hud.ToastText})");
        Check(hud.Unread == 3 && hud.NewsMarkText.Contains('3'), $"and is counted ({hud.NewsMarkText})");
        main.HandleForTest(new Notice(NoticeKind.Error, "That isn't yours to take, and the guards are watching who tries."));
        Check(hud.ToastText.Contains("isn't yours to take"), $"a thing gone wrong still shows a moment ({hud.ToastText})");

        hud.Toast("One.");
        hud.Toast("Two.");
        hud.Toast("Three.");
        shown = hud.ToastText;
        Check(shown.Split('\n').Length <= 2 && shown.Contains("Three.") && !shown.Contains("One."), $"no more than two lines at once ({shown})");
        await Seconds(4.5);
        await Ticks(2);
        Check(hud.ToastText.Length == 0, $"and they're gone in a few seconds ({hud.ToastText})");

        hud.OpenJournal();
        await Ticks(2);
        Check(hud.Unread == 0 && !hud.NewsMarkShowing, $"opening the journal clears the count ({hud.NewsMarkText})");
        hud.ToggleWindow();
        await Ticks(2);
        Check(!hud.NewsMarkShowing, "and it stays cleared after");

        // The experience bar over the quick keys.
        p.Hero.Xp = 0;
        await Ticks(3);
        var need = Hero.XpToNext(p.Hero.Level);
        Check(hud.XpBarShowing && hud.XpFill == 0 && hud.XpText == $"Level {p.Hero.Level}: 0 / {need}", $"a gold bar over the quick keys, empty at the start of a level ({hud.XpText}, fill {hud.XpFill}, showing {hud.XpBarShowing})");
        var (bar, keys) = (hud.XpBarRect, hud.QuickKeysRect);
        Check(bar.End.Y <= keys.Position.Y && bar.End.Y >= keys.Position.Y - 8 && Math.Abs(bar.Size.X - keys.Size.X) < 2 && Math.Abs(bar.Position.X - keys.Position.X) < 2 && bar.Size.Y <= 14,
            $"right over the quick keys, thin, and as wide ({bar} over {keys})");
        main.GainXp(need / 4);
        await Ticks(3);
        Check(p.Hero.Xp > 0 && Math.Abs(hud.XpFill - (float)p.Hero.Xp / need) < 0.01f && hud.XpText == $"Level {p.Hero.Level}: {p.Hero.Xp} / {need}",
            $"it fills as experience comes in ({hud.XpText}, fill {hud.XpFill:0.000}, hero {p.Hero.Xp}/{need})");
        var level = p.Hero.Level;
        p.Hero.Xp = need - 1;
        await Ticks(2);
        Check(hud.XpFill > 0.95f, $"nearly full just short of a level ({hud.XpFill:0.000})");
        p.Hero.Gain(1);
        await Ticks(3);
        Check(p.Hero.Level == level + 1 && hud.XpFill == 0 && hud.XpText == $"Level {level + 1}: 0 / {Hero.XpToNext(level + 1)}", $"and empty again on a new level ({hud.XpText}, fill {hud.XpFill})");

        // On a touch screen, the quick keys are two rows: the bar's over them, as wide.
        hud.TouchEnabled = true;
        await Ticks(4);
        (bar, keys) = (hud.XpBarRect, hud.QuickKeysRect);
        Check(hud.XpBarShowing && bar.End.Y <= keys.Position.Y && bar.End.Y >= keys.Position.Y - 8 && Math.Abs(bar.Size.X - keys.Size.X) < 2, $"on a touch screen too ({bar} over {keys})");
        hud.TouchEnabled = false;
        await Ticks(2);
    }
}
