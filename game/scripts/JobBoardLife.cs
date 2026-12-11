using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Shared;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The job board: a real board, at the Exchange and in every colony's yard, with every job that's wanted pinned to it
/// (see <see cref="BoardJob"/>). The town's trades put theirs up each day (things smithed, crafted and brewed; beasts
/// raised by hand; young ones caught alive; now and then a baby dragon), and any hero can pin up their own, in the
/// board's words or in theirs. A job's taken at the board and handed in at the board, and what's handed in waits there
/// for whoever asked. The artificers' orders left at the yards (a boiler, a lift, a skyboat) are on it too. It's the
/// city's, so on a server it's one board for everybody.
/// </summary>
public partial class Main
{
    /// <summary>The Exchange's board by the factor's desk: the town's job board.</summary>
    public static Vector3 JobBoardAt => FactorAt + new Vector3(-1.6f, 0, -1.6f);
    readonly Dictionary<string, (Node3D Root, Vector3 At)> _colonyJobBoards = [];
    /// <summary>Whether the server keeps the job board, and the shrines (see <see cref="Wire.BoardFeature"/>). With no server, the game keeps both itself.</summary>
    bool _serverBoard, _serverFaith;
    bool? _boardForced;
    bool BoardKept => _boardForced ?? (_client is null || _serverBoard);
    bool FaithsKept => _boardForced ?? (_client is null || _serverFaith);

    (string Verb, Action Act)? JobBoardAction(Vector3 pos)
    {
        bool Near(Vector3 at) => new Vector2(at.X - pos.X, at.Z - pos.Z).Length() < 3.4f;
        if (_indoors is not null || _cave is not null) return null;
        return Near(JobBoardAt) || _colonyJobBoards.Values.Any(b => Near(b.At)) ? ("read the job board", ShowJobBoard) : null;
    }

    static string JobLine(BoardJob j) => JobBoard.Describe(j);

    /// <summary>The items in the hero's pack that answer a job for a made thing: plain ones first, then ones they forged themselves.</summary>
    List<string> JobGoods(BoardJob j)
    {
        var ids = new List<string>();
        foreach (var (item, n) in _player.Pack.Contents.Where(c => c.Item.Id == j.Want || Forging.BaseOf(c.Item.Id) == j.Want).OrderBy(c => c.Item.Id == j.Want ? 0 : 1).ToList())
            for (var i = 0; i < n && ids.Count < j.N; i++) ids.Add(item.Id);
        return ids;
    }

    /// <summary>Whether the hero could hand a job in this minute.</summary>
    bool CanHandIn(BoardJob j) => j.Kind switch
    {
        BoardKind.Make => JobGoods(j).Count >= j.N,
        BoardKind.Grown or BoardKind.Young => _bonds.Any(b => JobBoard.Answers(j, b)),
        _ => true,
    };

    public void ShowJobBoard()
    {
        if (!BoardKept)
        {
            _hud.Talk("Job Board", "Old notices, curling at the corners. This world's server is an older one and doesn't keep the board yet: once it's brought up to date, the town's jobs go up here, and yours can too.", ("Leave it.", _hud.EndTalk));
            return;
        }
        var me = _player.Company;
        var options = new List<(string, Action)>();
        var mine = _city.Jobs.Where(j => !j.Npc && j.Owner == me).ToList();
        var taken = _city.Jobs.Where(j => j.TakenBy == me).ToList();
        foreach (var j in mine)
        {
            if (j.Kind == BoardKind.Request && j.Done && !j.Settled)
            {
                options.Add(($"{j.TakenBy} says it's done: {JobLine(j)}. It is: let them have the {j.Pay} crowns", () => { DoCity(CityAction.JobSettle(j.Id)); Sound.Ui("coin"); Save(); ShowJobBoard(); }));
                options.Add(($"It isn't done: put it back up ({JobLine(j)})", () => { DoCity(CityAction.JobRefuse(j.Id)); ShowJobBoard(); }));
            }
            else if (j.Done && j.Kind != BoardKind.Request) options.Add(($"Collect what {j.TakenBy} handed in: {JobLine(j)}", () => CollectJob(j)));
            else if (!j.Done) options.Add(($"Take down my notice: {JobLine(j)} ({j.Pay} crowns back)", () => TakeDownJob(j)));
        }
        foreach (var j in taken)
        {
            if (j.Settled) options.Add(($"Take your pay from {j.Owner}: {j.Pay} crowns, for {JobLine(j)}", () => PaidJob(j)));
            else if (!j.Done)
            {
                options.Add(($"Hand in: {JobLine(j)}, for {j.Owner} ({j.Pay} crowns){(CanHandIn(j) ? "" : " - not yet")}", () => HandIn(j)));
                options.Add(($"Give it up: {JobLine(j)}", () => { DoCity(CityAction.JobDrop(j.Id, me)); Save(); ShowJobBoard(); }));
            }
        }
        foreach (var j in _city.Jobs.Where(j => j.TakenBy is null && !j.Done && j.Owner != me).OrderByDescending(j => j.Pay).Take(16).ToList())
            options.Add(($"{j.Owner}: {JobLine(j)}. {j.Pay} crowns", () => LookAtJob(j)));
        if (Artificer)
            foreach (var o in _city.Orders.Values.Where(o => o.FittedBy is null && o.Owner != me && CanFit(o.Work)).Take(6).ToList())
                options.Add(($"{o.Owner}'s order at the yard: fit {Engines.Works[o.Work].Name}. {o.Pay} crowns (the makings are left with it)", () => FitFromBoard(o)));
        options.Add(("Pin up a notice of your own", PostJobMenu));
        options.Add(("Leave it.", _hud.EndTalk));
        _hud.Talk("Job Board", JobBoardText(), [.. options]);
    }

    /// <summary>What the board says at a glance: how much is up, and where the hero's own business on it stands.</summary>
    public string JobBoardText()
    {
        var me = _player.Company;
        var open = _city.Jobs.Count(j => j.TakenBy is null && !j.Done && j.Owner != me);
        var lines = new List<string> { open == 0 ? "Nothing's wanted that somebody hasn't taken already. Come back tomorrow, or pin up your own." : $"{open} notice{(open == 1 ? "" : "s")} up. Take one down, do it, and hand it in here: whoever asked collects it from the board." };
        foreach (var j in _city.Jobs.Where(j => !j.Npc && j.Owner == me))
            lines.Add(j switch
            {
                { Settled: true } => $"Yours: {JobLine(j)}. Done by {j.TakenBy}, and their pay's waiting for them.",
                { Done: true, Kind: BoardKind.Request } => $"Yours: {JobLine(j)}. {j.TakenBy} says it's done: is it?",
                { Done: true } => $"Yours: {JobLine(j)}. {j.TakenBy} has handed it in: collect it.",
                { TakenBy: { } by } => $"Yours: {JobLine(j)}. {by} has taken it.",
                _ => $"Yours: {JobLine(j)}, {j.Pay} crowns. Nobody's taken it yet.",
            });
        foreach (var j in _city.Jobs.Where(j => j.TakenBy == me && j.Done && !j.Settled && j.Kind == BoardKind.Request))
            lines.Add($"You've told {j.Owner} it's done: {JobLine(j)}. The {j.Pay} crowns are yours when they agree.");
        return string.Join("\n", lines);
    }

    void LookAtJob(BoardJob j)
    {
        var me = _player.Company;
        var how = j.Kind switch
        {
            BoardKind.Make => $"Made at a forge, a bench or a kit (or found, or bought: nobody asks). You've {JobGoods(j).Count} of the {j.N}.",
            BoardKind.Grown => $"A beast of your own company, raised till it's full grown, and handed over for good.{(CanHandIn(j) ? " You've one that would do." : "")}",
            BoardKind.Young => $"Tame a young one in the wilds (E beside it, with its kin dealt with and meat in your pack), bring it here while it's still young, and hand it over for good.{(CanHandIn(j) ? " You've one that would do." : "")}",
            _ => $"In {j.Owner}'s own words. Do it, tell the board, and {j.Owner} says whether it's done before the pay's yours.",
        };
        var options = new List<(string, Action)>();
        if (j.Kind != BoardKind.Request && CanHandIn(j)) options.Add(("Hand it in now", () => HandIn(j)));
        options.Add(("Take it", () =>
        {
            DoCity(CityAction.JobTake(j.Id, me));
            if (_city.JobOf(j.Id)?.TakenBy == me) { Sound.Ui("quest", -6); _hud.Toast($"Taken: {JobLine(j)}, for {j.Owner}. Hand it in at any job board.", 6); }
            else { Sound.Ui("error"); _hud.Toast($"You've {JobBoard.MostTaken} jobs off the board already. Hand one in, or give one up.", 6); }
            Save();
            ShowJobBoard();
        }));
        options.Add(("Back", ShowJobBoard));
        _hud.Talk("Job Board", $"{j.Owner} wants {JobLine(j)}, and pays {j.Pay} crowns. {how}", [.. options]);
    }

    /// <summary>A job handed in at the board: the goods (or the beast) go to whoever asked, and the pay's the hero's.</summary>
    void HandIn(BoardJob j, Bond? chosen = null)
    {
        var me = _player.Company;
        switch (j.Kind)
        {
            case BoardKind.Make:
            {
                var goods = JobGoods(j);
                if (goods.Count < j.N) { Sound.Ui("error"); _hud.Toast($"{j.Owner} wants {j.N}, and you've {goods.Count}.", 5); ShowJobBoard(); return; }
                foreach (var id in goods) _player.Pack.Take(id);
                DoCity(CityAction.JobDone(j.Id, me, goods));
                break;
            }
            case BoardKind.Grown or BoardKind.Young:
            {
                var fit = _bonds.Where(b => JobBoard.Answers(j, b)).ToList();
                if (fit.Count == 0)
                {
                    Sound.Ui("error");
                    _hud.Toast(j.Kind == BoardKind.Grown ? $"You've no full-grown {JobBoard.BeastName(j.Want)} in your company." : $"You've no young {JobBoard.BeastName(j.Want)} in your company: one that's grown won't do.", 6);
                    ShowJobBoard();
                    return;
                }
                if (chosen is null && fit.Count > 1)
                {
                    _hud.Talk("Job Board", $"Which goes to {j.Owner}? It's for good.", [.. fit.Select(b => ($"{b.Name}, level {b.Level}", (Action)(() => HandIn(j, b)))), ("Back", ShowJobBoard)]);
                    return;
                }
                var beast = chosen ?? fit[0];
                if (beast.Role == BondRole.Dragon && beast == Dragon && _saga.Stage is SagaStage.Raising or SagaStage.Knighted)
                {
                    Sound.Ui("error");
                    _hud.Toast($"{beast.Name} hatched in your hands, and Ser Aldric would never forgive it. Only a dragon caught wild goes to the board.", 7);
                    ShowJobBoard();
                    return;
                }
                if (BodyOf(beast) is { } body)
                {
                    if (_player.Mount == body) { Sound.Ui("error"); _hud.Toast($"Get down off {beast.Name} first.", 5); ShowJobBoard(); return; }
                    _companions.Remove(body);
                    body.QueueFree();
                }
                foreach (var slot in beast.Gear.Keys.ToList()) Kit.TakeBack(beast, _player.Pack, slot);
                _bonds.Remove(beast);
                DoCity(CityAction.JobBeastDone(j.Id, me, beast.KindId, beast.Level, beast.Name));
                _hud.Log($"{beast.Name} went to {j.Owner}, off the job board.");
                break;
            }
            default:
                DoCity(CityAction.JobDone(j.Id, me));
                Sound.Ui("quest", -6);
                _hud.Toast($"{j.Owner} will be told you say it's done. The {j.Pay} crowns are yours when they agree: take them here.", 7);
                Save();
                ShowJobBoard();
                return;
        }
        _player.Crowns += j.Pay;
        GainXp(15 + j.Pay / 20);
        Sound.Ui("coin");
        _hud.Toast($"Handed in: {JobLine(j)}. {j.Pay} crowns from {j.Owner}.", 6);
        Save();
        ShowJobBoard();
    }

    /// <summary>What was handed in for the hero's own notice: into their pack, or to their side.</summary>
    void CollectJob(BoardJob j)
    {
        if (j.Kind == BoardKind.Make)
        {
            var given = j.Given.Count > 0 ? j.Given : [.. Enumerable.Repeat(j.Want, j.N)];
            foreach (var id in given) _player.Pack.Add(id);
            _hud.Toast($"Collected: {JobLine(j)}, from {j.TakenBy}.", 6);
        }
        else
        {
            var kind = j.Beast.Length > 0 ? j.Beast : j.Want;
            var beast = Adopt(kind, JobBoard.IsDragon(kind) || j.Want == JobBoard.AnyDragon, _player.GlobalPosition + Vector3.Back * 2, Math.Max(1, j.Level));
            if (j.BeastName.Length > 0) Rename(beast, j.BeastName);
            _hud.Toast($"{beast.Name} is yours: {JobLine(j)}, from {j.TakenBy}.{(beast.Following ? "" : $" No room at your side: they wait at {WaitsAt}.")}", 7);
        }
        DoCity(CityAction.JobClose(j.Id));
        Sound.Ui("quest", -6);
        Save();
        ShowJobBoard();
    }

    void TakeDownJob(BoardJob j)
    {
        DoCity(CityAction.JobClose(j.Id));
        _player.Crowns += j.Pay;
        _hud.Toast($"Your notice comes down{(j.Pay > 0 ? $", and the {j.Pay} crowns left with it come back" : "")}.", 5);
        Save();
        ShowJobBoard();
    }

    /// <summary>Whoever asked has agreed it's done: the pay left with the notice is the hero's.</summary>
    void PaidJob(BoardJob j)
    {
        DoCity(CityAction.JobClose(j.Id));
        _player.Crowns += j.Pay;
        GainXp(15 + j.Pay / 20);
        Sound.Ui("coin");
        _hud.Toast($"{j.Pay} crowns from {j.Owner}, for {JobLine(j)}.", 6);
        Save();
        ShowJobBoard();
    }

    /// <summary>An artificer's order left at a yard, done from the board: the work goes to whoever left it, and the pay to the hero.</summary>
    void FitFromBoard(WorkOrder o)
    {
        DoCity(CityAction.OrderFit(o.Key, _player.Company, _player.Hero.Level));
        _player.Crowns += o.Pay;
        GainXp(30 + 5 * _player.Hero.Level);
        Sound.Ui("anvil");
        _hud.Toast($"{o.Owner}'s order is done: {Engines.Works[o.Work].Name}. {(o.Pay > 0 ? $"{o.Pay} crowns, as they promised." : "They'll owe you a drink.")}", 6);
        Save();
        ShowJobBoard();
    }

    // ---- pinning one up ----

    void PostJobMenu()
    {
        if (_city.Jobs.Count(j => !j.Npc && j.Owner == _player.Company) >= JobBoard.MostPosted)
        {
            _hud.Talk("Job Board", $"You've {JobBoard.MostPosted} notices up already, and the board's only so big. Take one down first.", ("Back", ShowJobBoard));
            return;
        }
        _hud.Talk("Job Board", "What do you want done? You leave the pay with the notice; whoever does it hands it in here, and you collect it here.",
            ("Something smithed", () => PickMake(Job.Smithing)),
            ("Something crafted", () => PickMake(Job.Crafting)),
            ("A potion, a salve or a brew", () => PickMake(Job.Herbalism)),
            ("Something cooked", () => PickMake(Job.Cooking)),
            ("A full-grown beast, raised by hand", () => PickBeast(BoardKind.Grown)),
            ("A young beast, caught alive", () => PickBeast(BoardKind.Young)),
            ("A baby dragon, caught alive", () => PickPay("a baby dragon, caught alive", JobBoard.DragonPay, pay => CityAction.JobBeast(_player.Company, BoardKind.Young, JobBoard.AnyDragon, pay))),
            ("Something else: write it yourself", AskJobWords),
            ("Back", ShowJobBoard));
    }

    void PickMake(Job job)
    {
        var makes = JobBoard.Makes(job).OrderBy(i => i.Name).ToList();
        _hud.Talk("Job Board", $"Which? ({JobBoard.TradeName(job)})",
            [.. makes.Select(i => ($"{i.Name} (worth about {_city.Price(i)})", (Action)(() => PickCount(i)))), ("Back", PostJobMenu)]);
    }

    void PickCount(Item item) => _hud.Talk("Job Board", $"How many {item.Name}?",
        [.. new[] { 1, 2, 3, 5, 10 }.Select(n => ($"{n}", (Action)(() => PickPay($"{(n > 1 ? $"{n} x " : "")}{item.Name}", _city.Price(item) * n, pay => CityAction.JobMake(_player.Company, item.Id, n, pay))))), ("Back", PostJobMenu)]);

    void PickBeast(BoardKind kind)
    {
        var beasts = Menagerie.Stock.Select(o => o.KindId).Append("wild_horse").Where(k => JobBoard.Beast(kind, k)).OrderBy(JobBoard.BeastName).ToList();
        _hud.Talk("Job Board", kind == BoardKind.Grown ? "Which beast, full grown?" : "Which beast, young and caught alive?",
            [.. beasts.Select(k => (JobBoard.BeastName(k), (Action)(() => PickPay(kind == BoardKind.Grown ? $"a full-grown {JobBoard.BeastName(k)}" : $"a young {JobBoard.BeastName(k)}", JobBoard.BeastPay(kind, k), pay => CityAction.JobBeast(_player.Company, kind, k, pay))))), ("Back", PostJobMenu)]);
    }

    /// <summary>What the hero will pay, left with the notice: about what it's worth, or more for it done sooner.</summary>
    void PickPay(string what, int worth, Func<int, CityAction> notice, int[]? choices = null)
    {
        static int Round(double crowns) => Math.Clamp((int)Math.Round(crowns / 5) * 5, 5, JobBoard.MostPay);
        var pays = (choices ?? [Round(worth * 0.75), Round(worth), Round(worth * 1.5), Round(worth * 2.5)]).Distinct().ToList();
        _hud.Talk("Job Board", $"What will you pay for {what}? It's left with the notice (you've {_player.Crowns} crowns), and comes back if you take the notice down.",
            [.. pays.Select(pay => ($"{pay} crowns", (Action)(() => PinUp(what, pay, notice(pay))))), ("Back", PostJobMenu)]);
    }

    void PinUp(string what, int pay, CityAction notice)
    {
        if (_player.Crowns < pay) { Sound.Ui("error"); _hud.Toast($"You've {_player.Crowns} crowns, and that's {pay}.", 5); return; }
        var before = _city.NextJob;
        DoCity(notice);
        if (_city.NextJob == before) { Sound.Ui("error"); _hud.Toast("The board won't take that notice.", 5); ShowJobBoard(); return; }
        _player.Crowns -= pay;
        Sound.Ui("quest", -6);
        _hud.Toast($"Pinned up: {what}, for {pay} crowns. Whoever does it hands it in at a job board, and you collect it at one.", 7);
        Save();
        ShowJobBoard();
    }

    /// <summary>A notice in the hero's own words.</summary>
    void AskJobWords()
    {
        var box = new LineEdit { PlaceholderText = "What do you want done?", MaxLength = JobBoard.MostWords, CustomMinimumSize = new Vector2(520, 0) };
        void Done()
        {
            var words = JobBoard.Tidy(box.Text);
            if (words.Length < 3) { Sound.Ui("error"); return; }
            PickPay($"\"{words}\"", 100, pay => CityAction.JobAsk(_player.Company, words, pay), [25, 100, 250, 500, 1000]);
        }
        box.TextSubmitted += _ => Done();
        _hud.Talk("Job Board", "Write what you want done, in your own words: anything at all. Whoever takes it tells the board when it's done, and you say whether it is before they're paid. "
            + "If it's something the game can't do yet, it's passed on to whoever runs this world as well, as something that's been asked for.",
            ("Pin it up", Done), ("Back", PostJobMenu));
        _hud.AddToTalk(box);
        box.GrabFocus();
    }

    /// <summary>The jobs the hero has off the board, for the quests and news.</summary>
    IEnumerable<string> JobLines()
    {
        var me = _player.Company;
        foreach (var j in _city.Jobs.Where(j => j.TakenBy == me))
            yield return j.Settled ? $"Job done: {j.Pay} crowns from {j.Owner} are waiting at the job board"
                : j.Done ? $"Job: {j.Owner} has yet to say it's done ({JobLine(j)})"
                : $"Job: {JobLine(j)}, for {j.Owner}. {j.Pay} crowns: hand it in at a job board{(CanHandIn(j) && j.Kind != BoardKind.Request ? " (you have it)" : "")}";
        foreach (var j in _city.Jobs.Where(j => !j.Npc && j.Owner == me && j.Done && !j.Settled))
            yield return j.Kind == BoardKind.Request ? $"Your notice: {j.TakenBy} says it's done. Say so at the job board" : $"Your notice: {j.TakenBy} has handed it in. Collect it at the job board";
    }

    /// <summary>For the self-test.</summary>
    public string? JobBoardVerbForTest => JobBoardAction(_player.GlobalPosition)?.Verb;
    public void HandInForTest(BoardJob j) => HandIn(j);
    public void CollectJobForTest(BoardJob j) => CollectJob(j);
    public void PinUpForTest(int pay, CityAction notice) => PinUp("it", pay, notice);
    public void PaidJobForTest(BoardJob j) => PaidJob(j);
    public IReadOnlyList<string> JobLinesForTest => [.. JobLines()];
    public int ColonyJobBoardsForTest => _colonyJobBoards.Count;
    public void BoardKeptForTest(bool? kept) => _boardForced = kept;
}
