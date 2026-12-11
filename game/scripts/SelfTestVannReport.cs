#if CLAUDE_PLAYER
using Godot;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The court's quarter-hour report (--vannreport-only; only in a build with Vann in it). What used to be a message
/// apiece is one message: the stretch of time, each thing with its minute and without his name over and over, where
/// he's been, how he stands, what he's after. A quiet stretch still says how he stands. Too many small things and the
/// oldest of them are dropped, never the ones that were worth a message before. Nothing here goes to Telegram.
/// </summary>
public partial class SelfTest
{
    void VannReportTest()
    {
        var day = new DateTime(2026, 12, 6, 6, 8, 0);
        var events = new List<(DateTime T, string Text, bool Told)>
        {
            (day, "Vann-Tres is in the world: level 37, 5524 crowns, 10 apprentices.", false),
            (day.AddMinutes(1), "Vann-Tres has taken Greywater: its council answers to him now.", true),
            (day.AddMinutes(1), "Vann-Tres is in a fight with the deviant Turlin.", true),
            (day.AddMinutes(2), "Vann-Tres took on an apprentice (11 now).", true),
            (day.AddMinutes(9), "Handing over to Vann-Magus (his Gemini hours are spent).", true),
        };
        var standing = "Now: level 37, 5524 crowns, 212 up, health 80%, 11 apprentices. In Greywater, resting.";
        var text = Main.VannReportForTest("Vann-Tres", day, day.AddMinutes(9), events, ["Greywater", "Stagrest", "Greywater"], standing, "Hold the north road.");
        GD.Print(text);
        var lines = text.Split((char)10);
        Check(lines[0] == "Vann-Tres, 6:08 to 6:17 AM:", $"the report is headed by who and when (\"{lines[0]}\")");
        Check(lines.Length == 9 && lines.Count(l => l.StartsWith("• ")) == 5, $"one message, a line for each thing he did ({lines.Length} lines)");
        Check(lines[2] == "• 6:09 has taken Greywater: its council answers to him now.", $"each line has its minute and leaves his name to the heading (\"{lines[2]}\")");
        Check(lines[5] == "• 6:17 Handing over to Vann-Magus (his Gemini hours are spent).", "a hand-over closes what he did up to it");
        Check(lines[6] == "Been through: Greywater, Stagrest.", $"where he's been, each place once (\"{lines[6]}\")");
        Check(lines[7] == standing && lines[8] == "After: Hold the north road.", "then how he stands, and what he's after");

        var quiet = Main.VannReportForTest("Vann-Uno", day.AddHours(5).AddMinutes(50), day.AddHours(6).AddMinutes(5), [], ["the wilds"], standing, "");
        GD.Print(quiet);
        var q = quiet.Split((char)10);
        Check(q.Length == 2 && q[0] == "Vann-Uno, 11:58 AM to 12:13 PM: nothing worth a line of its own." && q[1] == standing, $"a quiet quarter hour still says how he stands, and noon is told apart (\"{q[0]}\")");

        var many = new List<(DateTime T, string Text, bool Told)>();
        for (var i = 0; i < 20; i++) many.Add((day.AddSeconds(30 * i), $"Vann-Dos gave his apprentice Hand {i} a sword.", false));
        many.Insert(3, (day.AddMinutes(1), "Vann-Dos died at (10, 20), carrying 811 crowns.", true));
        many.Add((day.AddMinutes(11), "Vann-Dos reached level 12.", true));
        var busy = Main.VannReportForTest("Vann-Dos", day, day.AddMinutes(15), many, [], standing, "").Split((char)10);
        Check(busy.Count(l => l.StartsWith("• ")) == 15 && busy.Any(l => l == "• and 8 smaller things."), $"a busy quarter hour keeps to fourteen lines and counts the rest ({busy.Count(l => l.StartsWith("• "))} lines)");
        Check(busy.Any(l => l.Contains("died at (10, 20)")) && busy.Any(l => l.Contains("reached level 12")), "and what was dropped was the oldest small things, never a death or a level");
        Check(busy.Any(l => l.Contains("Hand 19")) && !busy.Any(l => l.Contains("Hand 0 ")), "the newest small things stay");

        HashSet<string>? held = null;
        Check(Main.VannFreshForTest(ref held, [], false).Count == 0 && held is null, "before the server's city has come, no look is taken at what he holds");
        Check(Main.VannFreshForTest(ref held, ["s:4:-2", "s:1:3"], true).Count == 0 && held is { Count: 2 }, "towns he held when he came in aren't told as taken");
        var taken = Main.VannFreshForTest(ref held, ["s:4:-2", "s:1:3", "s:0:7"], true);
        Check(taken.Count == 1 && taken[0] == "s:0:7", $"a town taken since is told ({string.Join(", ", taken)})");
        Check(Main.VannFreshForTest(ref held, ["s:4:-2", "s:1:3", "s:0:7"], true).Count == 0, "and told once");

        // Someone he's said everything to is left alone for ten minutes: kept under the name his list of people knows
        // them by, not the window's whole title (he went back to one town guard three thousand times in a day).
        var guard = new Npc("town:cinderhelm/beat0", "Magnus Stoneshield", Sex.Male, 41, "town guard of Cinderhelm", "town:cinderhelm", "Cinderhelm",
            "Magnus Stoneshield walks the beat in Cinderhelm.", ["the town", "the roads"], "steady", "Keep it peaceful. Need something?", 0, 0);
        Check(Main.VannWhomForTest(guard) == guard.Name, $"a finished talk is kept under the person's own name (\"{Main.VannWhomForTest(guard)}\")");
        Check(Main.VannWhomForTest(guard with { Age = 0 }) == guard.Name, "and the same for someone whose age isn't told");

        // Going round in circles: the same thing set about more than ten times in ten minutes with nothing to show for
        // it is a loop, whatever set it off (he walked up to one guard and closed his window 664,747 times in a day).
        // A visit that came to nothing (no line said, nothing bought): the third in ten minutes, and they're left alone.
        Check(Main.VannEmptyVisitsForTest([0, 8, 16]) == 2, $"three visits to someone with nothing said or bought, and they're left alone (visit {Main.VannEmptyVisitsForTest([0, 8, 16]) + 1})");
        Check(Main.VannEmptyVisitsForTest([0, 400, 800, 1200]) == -1, "a visit now and then that comes to nothing is no matter");
        Check(Main.VannEmptyVisitsForTest([0, 8, 700, 708, 716]) == 4, "and old visits don't count toward the three");
        // Brain use, a day at a time: what each game counted adds up, and the daily review prints it.
        var caps = new Dictionary<string, int> { ["Groq"] = 100 };
        var (use, kept) = Main.VannBrainUseForTest(
        [
            ("2026-12-10", "Vann-Magus", new() { ["top|Vann-Magus"] = 100, ["local|Vann-Magus"] = 300, ["local-used|Vann-Magus"] = 240, ["local-up|Vann-Magus"] = 30, ["backup|Groq"] = 30 }, 40, 60, "", ""),
            ("2026-12-10", "Vann-Magus", new() { ["top|Vann-Magus"] = 20, ["top-busy|Vann-Magus"] = 3, ["backup|Cerebras"] = 4, ["backup-busy|Cerebras"] = 1 }, 58, 60, "11:02", ""),
            ("2026-12-10", "Vann-Uno", new() { ["top|Vann-Uno"] = 292, ["top-failed|Vann-Uno"] = 1, ["backup|Groq"] = 7 }, 60, 60, "14:10", "14:05"),
            ("2026-12-10", "Vann-Magus", new(), 58, 60, "15:30", "16:00"),
        ], "2026-12-10", caps);
        Check(use.Contains("Top brain: 412 calls (Vann-Uno 292, Vann-Magus 120); told to wait 3 times; failed once; its daily allowance was used up at 14:05."),
            $"the top brain's calls add up across the court, with its waits, its failures and when its allowance ran out ({use.Split((char)10).ElementAtOrDefault(1)})");
        Check(use.Contains("Thinking time: Vann-Magus 58 of 60 min (spent at 11:02); Vann-Uno 60 of 60 min (spent at 14:10)."),
            $"each one's thinking minutes, and the first time they ran out ({use.Split((char)10).ElementAtOrDefault(2)})");
        Check(use.Contains("Local brain: asked 300 times, 240 of its answers used; 30 questions sent up to a bigger brain."), $"the local brain's questions ({use.Split((char)10).ElementAtOrDefault(3)})");
        Check(use.Contains("Backup brains: Groq 37 of 100; Cerebras 4 (told to wait once)."), $"the backup brains, most used first, against their allowance where it's known ({use.Split((char)10).LastOrDefault()})");
        // An allowance cut after the minutes were used (a decree re-split the day) isn't an overrun, and mustn't read as one:
        // "Vann-Magus 48 of 20 min" had the review asking for a hard cap that was there all along.
        var (cut, _) = Main.VannBrainUseForTest(
        [
            ("2026-12-10", "Vann-Magus", new() { ["top|Vann-Magus"] = 50 }, 30, 60, "", ""),
            ("2026-12-10", "Vann-Magus", new(), 48, 60, "", ""),
            ("2026-12-10", "Vann-Magus", new(), 48, 20, "15:12", ""),
            ("2026-12-10", "Vann-Uno", new(), 12, 20, "", ""),
        ], "2026-12-10", caps);
        var cutLine = cut.Split((char)10).ElementAtOrDefault(2) ?? "";
        Check(cutLine.Contains("Vann-Magus 48 min (spent at 15:12), within its allowance when used: the allowance was changed during the day (as much as 60 min, 20 min by the end), so this is not an overrun; Vann-Uno 12 of 20 min.")
            && !cutLine.Contains("48 of 20"), $"minutes over an allowance that was cut later are told as that, not as an overrun ({cutLine})");
        // The notes in a brain's prompt: whole files, as many as fit, never one cut off mid-sentence.
        var shortNotes = new[] { "# Controls\nWASD.", "", "# Court\nVann leads." };
        var guide = "# Guide\n" + new string('g', 5000);
        var small = Main.VannWholeNotesForTest([.. shortNotes, guide], 3800);
        var big = Main.VannWholeNotesForTest([.. shortNotes, guide], 16000);
        Check(small.Contains("# Controls") && small.Contains("# Court") && !small.Contains("# Guide") && big.Contains("# Guide") && big.TrimEnd().EndsWith(new string('g', 50)),
            $"a brain's notes are whole files: the small brain's leave the long guide out, the big brains' carry all of it ({small.Length} and {big.Length} characters)");
        Check(Main.VannWholeNotesForTest([guide], 3800).Length == 3800, "one file too long by itself is cut to fit, rather than nothing being known");
        // His guide rides inside the game: a court folder that has never been given it (the server's) still reads it.
        var bare = System.IO.Path.Combine(OS.GetUserDataDir(), "vann-notes-test");
        System.IO.Directory.CreateDirectory(bare);
        foreach (var old in System.IO.Directory.GetFiles(bare)) System.IO.File.Delete(old);
        System.IO.File.WriteAllText(System.IO.Path.Combine(bare, "CONTROLS.md"), "# Controls\nWASD.");
        System.IO.File.WriteAllText(System.IO.Path.Combine(bare, "VANNS_GUIDE.md"), "# An old guide left in the folder");
        var carried = Main.VannNotesWithShippedForTest(bare, 16000);
        var none2 = Main.VannNotesWithShippedForTest(System.IO.Path.Combine(bare, "not-there"), 16000);
        Check(carried.Contains("# Controls") && carried.Contains("Turlin") && carried.Contains("skyboat", StringComparison.OrdinalIgnoreCase) && !carried.Contains("An old guide") && none2.Contains("Turlin"),
            $"his guide comes inside the game, and is read over an older copy in the folder or with no folder at all ({carried.Length} and {none2.Length} characters)");
        // A character Vann made himself wears the body and element he chose, over the look the launcher gives the whole
        // court; the ones he never chose for keep the launcher's.
        var chosen = Tristinwold.Shared.VannCourtGrowth.Design(new Dictionary<string, string> { ["class"] = "Scribe", ["people"] = "Elf", ["sex"] = "Female", ["hair"] = "White", ["element"] = "Frost" })!;
        System.IO.File.WriteAllText(System.IO.Path.Combine(bare, "court.json"), System.Text.Json.JsonSerializer.Serialize(new
        {
            Members = new object[]
            {
                new { Name = "Vann-Uno", Class = "Paladin", Role = "lieutenant" },
                new { Name = "Vann-Cuatro", chosen.Class, Role = "lieutenant", chosen.Look, chosen.Element, Own = true },
            },
        }));
        var (hisBody, hisElement) = Main.VannCourtLookForTest(bare, "Vann-Cuatro", "race=human;sex=Male");
        var (oldBody, oldElement) = Main.VannCourtLookForTest(bare, "Vann-Uno", "race=human;sex=Male");
        Check(Tristinwold.Gameplay.Avatar.Parse(hisBody, "Scribe") is { Race: "elf", Sex: "Female", Hair: "White" } && hisElement == "Frost" && oldBody == "race=human;sex=Male" && oldElement == "",
            $"a character Vann made himself starts in the body and element he chose; the others keep the court's look ({Tristinwold.Shared.VannCourtGrowth.BodySaid(hisBody, "Scribe")}, {hisElement})");
        System.IO.Directory.Delete(bare, true);
        var (none, _) = Main.VannBrainUseForTest([], "2026-12-09", caps);
        Check(none == "2026-12-09: no counts kept.", $"a day nothing was counted says so ({none})");
        var (idle, _) = Main.VannBrainUseForTest([("2026-12-10", "Vann-Dos", new(), 12, 60, "", "")], "2026-12-10", caps);
        Check(idle.Contains("Top brain: 0 calls; its daily allowance was not used up.") && idle.Contains("Local brain: not asked.") && idle.Contains("Backup brains: not called."),
            "a day of the simple brain alone reads as that");
        var (_, days) = Main.VannBrainUseForTest(Enumerable.Range(1, 14).Select(i => ($"2026-12-{i:00}", "Vann-Dos", new Dictionary<string, int> { ["top|Vann-Dos"] = i }, 1.0, 60.0, "", "")), "2026-12-14", caps);
        Check(days == 9, $"nine days are kept, the newest ({days})");
        var talk = Main.VannLoopSigForTest("talk", "Walk up to Magnus Stoneshield (town guard of Cinderhelm, 12 m) and press E to talk.", guard.Id, "")!;
        var close = Main.VannLoopSigForTest("close", "Close the window (Esc).", "", "Magnus Stoneshield")!;
        Check(talk == "talk|Magnus Stoneshield" && close == "close|Magnus Stoneshield", $"a talk and a closed window are counted by who they're with (\"{talk}\", \"{close}\")");
        Check(Main.VannLoopSigForTest("click", "Click: What news?", "What news?", "Magnus Stoneshield") == "click|Magnus Stoneshield|What news?"
            && Main.VannLoopSigForTest("click", "Click: Iron Bar, 12 crowns: a bar of iron", "Iron Bar, 12 crowns: a bar of iron", "Dagny Kettlewright") is null, "a line said is counted, a thing bought isn't");
        Check(new[] { "attack", "flee", "heal", "drink", "gather", "smith", "bank", "keep", "rest" }.All(k => Main.VannLoopSigForTest(k, "x", "k", "") is null)
            && Main.VannLoopSigForTest("door", "Walk to the door", "way out", "") is null, "fighting, healing, gathering, forging, banking and the way out are never loops");
        var round = Enumerable.Range(0, 40).Select(i => (i % 2 == 0 ? talk : close, false, 8.0 * i, 10f + i % 3, 20f)).ToList();
        Check(Main.VannLoopForTest(round) == 20, $"walking up to him and closing his window, over and over: the eleventh time is the loop (step {Main.VannLoopForTest(round)})");
        var street = Enumerable.Range(0, 60).Select(i => ($"close|Person {i}", false, 8.0 * i, 0f, 0f));
        Check(Main.VannLoopForTest(street) == -1, "a window closed on sixty different people is no loop");
        var slow = Enumerable.Range(0, 30).Select(i => (talk, false, 70.0 * i, 0f, 0f));
        Check(Main.VannLoopForTest(slow) == -1, "the same person now and then (ten times in ten minutes at most) is no loop");
        var road = Enumerable.Range(0, 80).Select(i => ("head|s:4:-2", true, 20.0 * i, 45f * i, 0f));
        Check(Main.VannLoopForTest(road) == -1, "setting off for the same place again and again while getting nearer is no loop");
        var wall = Enumerable.Range(0, 80).Select(i => ("head|s:4:-2", true, 5.0 * i, 3f * (i % 4), 0f)).ToList();
        Check(Main.VannLoopForTest(wall) == 24, $"setting off for it over and over and still where he began two minutes on is one (step {Main.VannLoopForTest(wall)})");
    }
}
#endif
