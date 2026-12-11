using Tristinwold.Deviant;

namespace Tristinwold.Gameplay;

/// <summary>What a job on the board asks for.</summary>
public enum BoardKind
{
    /// <summary>Something made: smithed, crafted, brewed or cooked, so many of it.</summary>
    Make,
    /// <summary>A beast raised by hand till it's full grown.</summary>
    Grown,
    /// <summary>A young beast caught alive in the wilds and sent back (a baby dragon is one of these).</summary>
    Young,
    /// <summary>Anything else, in the asker's own words: the game can't tell when it's done, so the asker says.</summary>
    Request,
}

/// <summary>
/// A job on the job board: who wants what, and what they'll pay. Anyone can take it down off the board, do it, and
/// hand it in at the board; what's handed in waits there for whoever asked. The town's trades post them, and so can
/// any hero.
/// </summary>
public sealed class BoardJob
{
    public string Id { get; set; } = "";
    public BoardKind Kind { get; set; }
    /// <summary>Who asked: a hero's name, or one of the town's trades.</summary>
    public string Owner { get; set; } = "";
    /// <summary>One of the town's: paid from the town's purse on the spot, with nothing to collect.</summary>
    public bool Npc { get; set; }
    /// <summary>The item's id, or the beast's kind ("dragon" is any dragon).</summary>
    public string Want { get; set; } = "";
    public int N { get; set; } = 1;
    public int Pay { get; set; }
    /// <summary>A request's own words.</summary>
    public string Text { get; set; } = "";
    public string? TakenBy { get; set; }
    public int TakenDay { get; set; }
    /// <summary>Handed in (a request: whoever took it says it's done).</summary>
    public bool Done { get; set; }
    /// <summary>A request the asker's agreed is done: the pay's waiting at the board for whoever did it.</summary>
    public bool Settled { get; set; }
    /// <summary>What was handed in, for the asker to collect: the items' ids.</summary>
    public List<string> Given { get; set; } = [];
    /// <summary>The beast handed in: its kind, its level and its name.</summary>
    public string Beast { get; set; } = "";
    public int Level { get; set; }
    public string BeastName { get; set; } = "";
    public int Day { get; set; }
}

/// <summary>The job board's rules: what can be asked for, what a job's worth, and what answers one.</summary>
public static class JobBoard
{
    /// <summary>How many jobs a hero can have up at once, and how many they can have taken.</summary>
    public const int MostPosted = 4, MostTaken = 3;
    /// <summary>How many of the town's own jobs are up at a time, and how many days one stays.</summary>
    public const int TownJobs = 6, TownDays = 4;
    /// <summary>A job taken and not done is anyone's again after this many days; a hero's job nobody's done comes down after this many.</summary>
    public const int HeldDays = 3, HeroDays = 30;
    public const int MostPay = 5000, MostWords = 160;
    /// <summary>Any dragon's young: nobody's choosy.</summary>
    public const string AnyDragon = "dragon";
    public const int DragonPay = 2500;

    /// <summary>The trades a made thing can be asked of.</summary>
    public static readonly IReadOnlyList<Job> Trades = [Job.Smithing, Job.Crafting, Job.Herbalism, Job.Cooking];

    public static string TradeName(Job job) => job switch
    {
        Job.Smithing => "smithing",
        Job.Herbalism => "potion making",
        Job.Cooking => "cooking",
        _ => "crafting",
    };

    /// <summary>The trade that makes an item, if any does.</summary>
    public static Job? TradeOf(string item) => Recipes.All.FirstOrDefault(r => r.Makes == item && Trades.Contains(r.Job))?.Job;

    /// <summary>What can be asked for of a trade: everything it makes, each once.</summary>
    public static IEnumerable<Item> Makes(Job job) => Recipes.For(job).Select(r => r.Makes).Distinct().Select(Items.Get).OfType<Item>();

    public static bool IsDragon(string kind) => kind == AnyDragon || kind.StartsWith("dragon_", StringComparison.Ordinal);

    /// <summary>A beast that can be asked for: anything that can be raised (and "any dragon", young).</summary>
    public static bool Beast(BoardKind kind, string want) =>
        want == AnyDragon ? kind == BoardKind.Young : Taming.Tameable(want) && (kind == BoardKind.Young || !IsDragon(want));

    public static string BeastName(string want) => want == AnyDragon ? "Dragon" : Bestiary.All.FirstOrDefault(k => k.Id == want)?.Name ?? want;

    /// <summary>What a beast is worth: grown, the years in it; young, the catching of it.</summary>
    public static int BeastPay(BoardKind kind, string want)
    {
        if (IsDragon(want)) return DragonPay;
        var young = Menagerie.Stock.FirstOrDefault(o => o.KindId == want)?.BasePrice ?? 150;
        return kind == BoardKind.Grown ? Math.Min(MostPay, young * 4) : Math.Max(30, young * 6 / 5);
    }

    /// <summary>One of the company answers a job: the right beast, grown or young as asked, and a beast (never one of the hero's people).</summary>
    public static bool Answers(BoardJob job, Bond b)
    {
        if (b.Role is not (BondRole.Pet or BondRole.Dragon) || b.Undead) return false;
        if (job.Want == AnyDragon ? b.Role != BondRole.Dragon : b.KindId != job.Want) return false;
        return job.Kind switch { BoardKind.Grown => b.Growth >= 1, BoardKind.Young => b.Growth < 1, _ => false };
    }

    /// <summary>A job in a line, as the board has it.</summary>
    public static string Describe(BoardJob j) => j.Kind switch
    {
        BoardKind.Make => $"{(j.N > 1 ? $"{j.N} x " : "")}{Items.Get(j.Want)?.Name ?? j.Want}, {TradeName(TradeOf(j.Want) ?? Job.Crafting)}",
        BoardKind.Grown => $"a full-grown {BeastName(j.Want)}, raised by hand",
        BoardKind.Young => j.Want == AnyDragon ? "a baby dragon, caught alive" : $"a young {BeastName(j.Want)}, caught alive",
        _ => $"\"{j.Text}\"",
    };

    /// <summary>A hero's own words for the board, tidied: one line, not too long.</summary>
    public static string Tidy(string? words)
    {
        var t = new string([.. (words ?? "").Where(c => !char.IsControl(c))]).Trim();
        return t.Length > MostWords ? t[..MostWords] : t;
    }
}

public sealed partial class CityEconomy
{
    /// <summary>The job board: every job that's up, taken or waiting to be collected.</summary>
    public List<BoardJob> Jobs { get; set; } = [];
    public int NextJob { get; set; }

    public BoardJob? JobOf(string? id) => Jobs.FirstOrDefault(j => j.Id == id);

    // Jobs on the board: put up, taken down to do, handed in, and collected.
    static string KindWord(BoardKind kind) => kind.ToString().ToLowerInvariant();

    /// <summary>
    /// Who may do what to the board: a job goes up in its asker's own name; it's taken, dropped and handed in by whoever
    /// says they are; and only its asker settles, refuses or takes it down (whoever did a settled request takes the pay).
    /// </summary>
    public bool JobActionAllowed(string player, CityAction a) => a.Kind switch
    {
        "job_post" => a.Contract == player,
        "job_take" or "job_drop" or "job_done" => a.Item == player,
        "job_settle" or "job_refuse" => JobOf(a.Contract)?.Owner == player,
        "job_close" => JobOf(a.Contract) is { } j && (j.Owner == player && !j.Npc || j.Settled && j.TakenBy == player),
        _ => true,
    };

    bool JobAct(CityAction a)
    {
        switch (a.Kind)
        {
            case "job_post" when a.Contract is { Length: > 0 and <= 60 } owner && Enum.TryParse<BoardKind>(a.Town, true, out var kind) && Enum.IsDefined(kind):
            {
                if (Jobs.Count(j => !j.Npc && j.Owner == owner) >= JobBoard.MostPosted) return false;
                var job = new BoardJob { Id = $"j{++NextJob}", Kind = kind, Owner = owner, Pay = Math.Clamp(a.Crowns, 0, JobBoard.MostPay), Day = Day };
                switch (kind)
                {
                    case BoardKind.Make when a.Item is { } item && JobBoard.TradeOf(item) is not null: (job.Want, job.N) = (item, Math.Clamp(a.N, 1, 20)); break;
                    case BoardKind.Grown or BoardKind.Young when a.Item is { } beast && JobBoard.Beast(kind, beast): job.Want = beast; break;
                    case BoardKind.Request when JobBoard.Tidy(a.Items?.FirstOrDefault()) is { Length: >= 3 } words: job.Text = words; break;
                    default: return false;
                }
                Jobs.Add(job);
                News.Add($"A new notice on the job board, from {owner}: {JobBoard.Describe(job)}, for {job.Pay} crowns.");
                return true;
            }
            case "job_take" when JobOf(a.Contract) is { TakenBy: null, Done: false } open && a.Item is { Length: > 0 and <= 60 } by && by != open.Owner:
                if (Jobs.Count(j => j.TakenBy == by && !j.Done) >= JobBoard.MostTaken) return false;
                (open.TakenBy, open.TakenDay) = (by, Day);
                return true;
            case "job_drop" when JobOf(a.Contract) is { Done: false } held && held.TakenBy == a.Item && a.Item is not null:
                held.TakenBy = null;
                return true;
            case "job_done" when JobOf(a.Contract) is { Done: false } job && a.Item is { Length: > 0 and <= 60 } doer && doer != job.Owner && (job.TakenBy is null || job.TakenBy == doer):
                (job.TakenBy, job.Done) = (doer, true);
                if (job.Kind == BoardKind.Make) job.Given = [.. (a.Items ?? []).Take(job.N)];
                if (job.Kind is BoardKind.Grown or BoardKind.Young) (job.Beast, job.Level, job.BeastName) = (a.Town is { Length: > 0 and <= 40 } k ? k : job.Want, Math.Clamp(a.N, 1, 60), JobBoard.Tidy(a.Items?.FirstOrDefault()) is { Length: > 0 and <= 24 } n ? n : "");
                if (job.Kind != BoardKind.Request) News.Add($"{doer} has done {job.Owner}'s job off the board: {JobBoard.Describe(job)}.");
                if (job.Npc) Jobs.Remove(job); // the town's own: paid on the spot, and nothing to collect
                return true;
            case "job_settle" when JobOf(a.Contract) is { Kind: BoardKind.Request, Done: true, Settled: false } asked:
                asked.Settled = true;
                News.Add($"{asked.TakenBy} has done what {asked.Owner} asked on the job board, and {asked.Owner} says so.");
                return true;
            case "job_refuse" when JobOf(a.Contract) is { Kind: BoardKind.Request, Done: true, Settled: false } refused:
                (refused.Done, refused.TakenBy) = (false, null);
                return true;
            case "job_close" when JobOf(a.Contract) is { } closed: return Jobs.Remove(closed);
        }
        return false;
    }

    /// <summary>
    /// A new day on the board: the town's stale notices come down and fresh ones go up (a smith's, an apothecary's, a
    /// crafter's, and the beast-buyers'), a job somebody took and never did is anyone's again, and a hero's notice
    /// nobody ever answered comes down at last.
    /// </summary>
    public void PostJobs(Rng rng)
    {
        Jobs.RemoveAll(j => j.Npc && Day - j.Day > JobBoard.TownDays);
        Jobs.RemoveAll(j => !j.Npc && !j.Done && j.TakenBy is null && Day - j.Day > JobBoard.HeroDays);
        foreach (var j in Jobs.Where(j => j is { Done: false, TakenBy: not null } && Day - j.TakenDay > JobBoard.HeldDays)) j.TakenBy = null;
        (BoardKind Kind, Job? Trade, string Owner)[] askers =
        [
            (BoardKind.Make, Job.Smithing, "the Smiths of Anvil Row"), (BoardKind.Make, Job.Herbalism, "the Apothecaries"), (BoardKind.Make, Job.Crafting, "the Outfitters"),
            (BoardKind.Grown, null, "Wren's Menagerie"), (BoardKind.Young, null, "Wren's Menagerie"), (BoardKind.Young, null, "the Crown's Beastmaster"),
        ];
        foreach (var (kind, trade, owner) in askers)
        {
            if (Jobs.Count(j => j.Npc) >= JobBoard.TownJobs) break;
            if (Jobs.Any(j => j.Npc && j.Owner == owner && j.Kind == kind)) continue;
            var job = new BoardJob { Id = $"j{++NextJob}", Kind = kind, Owner = owner, Npc = true, Day = Day };
            if (trade is { } t)
            {
                var makes = JobBoard.Makes(t).Where(i => i.Value > 0).ToList();
                if (makes.Count == 0) continue;
                var item = makes[rng.Next(makes.Count)];
                job.Want = item.Id;
                job.N = item.Value >= 120 ? 1 : item.Value >= 40 ? 2 : 3 + rng.Next(3);
                job.Pay = Math.Clamp((int)Math.Round(Price(item) * job.N * 1.5 / 5) * 5, 10, JobBoard.MostPay);
            }
            else if (owner.StartsWith("the Crown", StringComparison.Ordinal))
            {
                if (!rng.Chance(0.5)) continue; // a dragon's young isn't wanted every week
                (job.Want, job.Pay) = (JobBoard.AnyDragon, JobBoard.DragonPay);
            }
            else
            {
                var offer = Menagerie.Stock[rng.Next(Menagerie.Stock.Count)];
                (job.Want, job.Pay) = (offer.KindId, JobBoard.BeastPay(kind, offer.KindId));
            }
            Jobs.Add(job);
        }
    }
}
