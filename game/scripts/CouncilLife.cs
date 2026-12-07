using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// A place's council, seen from the street: who sits on it, how a hero wins a seat by the good they've done there, how
/// they talk the others into a raid, and what's theirs to do when they're the only one left at the table.
/// </summary>
public partial class Main
{
    TownCouncil CouncilThere(Person person) => _city.CouncilOf(person.Npc.HomeId);

    /// <summary>What a councillor, or the council's clerk, can be asked.</summary>
    IEnumerable<(string, Action)> CouncilTalk(Person person)
    {
        if (!TownCouncils.IsMember(person.Npc.Id)) yield break;
        var town = person.Npc.HomeId;
        var name = person.Npc.HomeName;
        var council = _city.CouncilOf(town);
        var me = _player.Company;
        yield return ("Who sits on the council here?", () => Say(person, CouncilSays(town, name, council)));
        foreach (var o in TableTalk(person, town, name)) yield return o;
        if (council.Ruler == me) yield break;
        if (!council.Heroes.Contains(me))
            yield return ("I'd like to speak to the council about joining it.", () => AskForSeat(person, town, name));
        if (person.Npc.Id.EndsWith(TownCouncils.ClerkId) || !council.Members.ContainsKey(person.Npc.Id)) yield break;
        yield return ($"Draw on {person.Npc.First}, to the death.", () => CouncilBlood(person, town, name));
    }

    /// <summary>
    /// What a hero at a council's table can do there: collect what it voted them; rule it, if they're the last at it (the
    /// purse, the raiders); or put motions and vote, if they share it. A councillor or the clerk offers it, and so does a
    /// colony's reeve, for the colony's own council.
    /// </summary>
    IEnumerable<(string, Action)> TableTalk(Person person, string town, string name)
    {
        var council = _city.CouncilOf(town);
        var me = _player.Company;
        if (council.Owed.GetValueOrDefault(me) is > 0 and var owed)
            yield return ($"Collect what the council voted you ({owed} crowns).", () => CollectOwed(person, town));
        if (council.Heroes.Contains(me) && council.Warlord is null)
        {
            if (_player.Crowns >= 100) yield return ($"Pay crowns into {(council.Colony ? "the colony's" : "the town's")} till ({_city.TillOf(town):N0} in it; you have {_player.Crowns:N0}).", () => PayTill(person, town, name));
            yield return ("What could this council stand behind, past the edge of the map?", () => Say(person, _city.BeyondFor(me).Said()));
        }
        if (council.Ruler == me)
        {
            yield return ($"Open {(council.Colony ? "the colony's" : "the town's")} purse ({council.Purse} crowns).", () => TakePurse(person, town));
            yield return ("Send out raiders.", () => ChooseRaid(person, town, name, sure: true));
            yield break;
        }
        if (!_city.MayPropose(town, me)) yield break;
        foreach (var m in council.Motions.Where(m => !(m.Kind == MotionKind.Unseat && m.Target == me)).ToList())
            yield return ($"Vote on {(m.By == me ? "your" : m.By + "'s")} motion to {_city.Said(m)}{(m.Votes.TryGetValue(me, out var mine) ? $" (you voted {(mine ? "for" : "against")})" : "")}.", () => VoteOn(person, town, m.Id));
        yield return ("I want the council to send out raiders.", () => ChooseRaid(person, town, name, sure: false));
        yield return ("Put a motion to the council.", () => ChooseMotion(person, town, name));
    }

    string CouncilSays(string town, string name, TownCouncil council)
    {
        var seats = council.Living.Concat(council.Heroes).Concat(council.Warlord is { } w ? [w.Name] : []).ToList();
        var who = council.Ruler is { } ruler ? $"{ruler} rules {name} now: the only one of the council left."
            : council.Warlord is { Rules: true } master ? $"{master.Name} rules {name} now. The rest of the council are dead, one after another, and nobody says how.{(master.Against is { } hero ? $" It says it came for {hero}." : "")}"
            : seats.Count == 0 ? $"The council of {name} is an empty table."
            : $"The council of {name}: {string.Join(", ", seats)}.{(council.Warlord is { } schemer ? $" {schemer.Name} is new to the table, and councillors keep dying since it came." : "")}";
        var holds = council.Holds.Count > 0 ? $" It holds {string.Join(", ", council.Holds.Select(h => _city.CouncilOf(h).Name is { Length: > 0 } n ? n : h))}." : "";
        var over = _city.Councils.FirstOrDefault(c => c.Value.Holds.Contains(town)) is { Value: not null } lord ? $" It answers to {lord.Value.Name}." : "";
        var motions = council.Motions.Count == 0 ? "" : $" Before it: {string.Join("; ", council.Motions.Select(m => $"{m.By}'s motion to {_city.Said(m)} ({Tally(council, m)})"))}.";
        var name_ = council.Standing <= CityEconomy.BadName ? " Its neighbours are talking of what to do about it." : council.Standing < 0 ? " Its name is none too good with its neighbours." : "";
        return who + holds + over + motions + name_;
    }

    /// <summary>How a vote stands, and how long it has left.</summary>
    static string Tally(TownCouncil council, Motion m)
    {
        var heroes = m.Votes.Where(v => !(m.Kind == MotionKind.Unseat && m.Target == v.Key) && council.Heroes.Contains(v.Key)).ToList();
        var (yes, no) = (heroes.Count(v => v.Value) + m.CouncilYes, heroes.Count(v => !v.Value) + m.CouncilNo);
        var waiting = council.Heroes.Count(h => !m.Votes.ContainsKey(h) && !(m.Kind == MotionKind.Unseat && m.Target == h));
        return $"{yes} for, {no} against{(waiting > 0 ? $", {waiting} still to vote" : "")}, about {Math.Max(1, (int)Math.Ceiling(m.SecondsLeft / 60))} min left";
    }

    /// <summary>The motion a hero has open in front of them, for Vann to know what he's voting on.</summary>
    public (string Town, int Id)? VotingOn { get; private set; }

    void VoteOn(Person person, string town, int id)
    {
        var council = _city.CouncilOf(town);
        if (council.Motions.FirstOrDefault(m => m.Id == id) is not { } m) { Say(person, "That's been settled already."); return; }
        VotingOn = (town, id);
        void Cast(bool yes)
        {
            VotingOn = null;
            DoCity(CityAction.CouncilVote(town, _player.Company, id, yes, Repute.Town(town)));
            Save();
            Say(person, council.Motions.Any(o => o.Id == id) ? $"Your vote's written down. ({Tally(council, m)}.)" : _city.News.LastOrDefault() ?? "It's settled.");
        }
        _hud.Talk($"{m.By}'s motion", $"To {_city.Said(m)}. {Tally(council, m)}. A tie goes the way of whoever the town thinks best of.",
        [
            ("Vote for it.", () => Cast(true)),
            ("Vote against it.", () => Cast(false)),
            ("Leave it for now.", () => { VotingOn = null; Say(person, "As you say."); }),
        ]);
    }

    /// <summary>What a hero at the table can put to it, besides a raid.</summary>
    void ChooseMotion(Person person, string town, string name)
    {
        var council = _city.CouncilOf(town);
        var me = _player.Company;
        var options = new List<(string, Action)>();
        if (council.Purse > 0)
        {
            options.Add(($"Share out the purse ({council.Purse} crowns) among the heroes at the table.", () => Put(person, town, MotionKind.SharePurse, "")));
            options.Add(($"Spend the purse on {name}: mend it, build, fill its stores.", () => Put(person, town, MotionKind.Spend, "")));
            foreach (var h in council.Heroes)
                options.Add(($"Pay the purse to {(h == me ? "you" : h)}.", () => Put(person, town, MotionKind.PayPurse, h)));
        }
        foreach (var held in council.Holds.Order(StringComparer.Ordinal))
            options.Add(($"Set {(_city.CouncilOf(held).Name is { Length: > 0 } n ? n : _trade.Towns.GetValueOrDefault(held)?.Name ?? held)} free.", () => Put(person, town, MotionKind.Free, held)));
        foreach (var h in council.Heroes.Where(h => h != me))
            options.Add(($"Vote {h} off the council.", () => Put(person, town, MotionKind.Unseat, h)));
        options.Add(("Not now.", () => Say(person, "As you say.")));
        _hud.Talk($"The council of {name}", "Every hero at the table votes, and every councillor left. It's open for a day, about ten minutes, or until everyone's voted. Putting a hero off the table takes two votes in three.", [.. options]);
    }

    void Put(Person person, string town, MotionKind kind, string target, RaidAim aim = RaidAim.Supplies)
    {
        var news = _city.News.Count;
        if (_city.CouncilOf(town).Motions.Count >= CityEconomy.MostMotions) { Say(person, "There's enough before the council already. Let it settle some of that first."); return; }
        DoCity(CityAction.CouncilMotion(town, _player.Company, kind, target, aim, Repute.Town(town)));
        Save();
        var told = _city.News.Skip(news).ToList();
        Say(person, told.Count switch { 0 => "The council won't hear it, not like that.", 1 => $"It's before the council now. The others have a day to vote.", _ => string.Join(" ", told.Skip(1)) });
    }

    void CollectOwed(Person person, string town)
    {
        var owed = _city.CouncilOf(town).Owed.GetValueOrDefault(_player.Company);
        if (owed <= 0) return;
        _player.Crowns += owed;
        DoCity(CityAction.CouncilCollect(town, _player.Company));
        Sound.Ui("coin");
        Save();
        Say(person, $"{owed} crowns, as the council voted. I've written it down, as I write everything down.");
    }

    /// <summary>The seat taken: in the city, on the server, and (on a shared world) in the hero's own save, since the server's city may yet come in without it.</summary>
    void TakeSeat(string town, string name)
    {
        if (_client is not null) _pursuits.Seats.Taken(town, name, SharedWorld);
        DoCity(CityAction.CouncilSeat(town, _player.Company));
    }

    public void TakeSeatForTest(string town) => TakeSeat(town, _city.NameOfTown(town));

    /// <summary>A hero asks for a seat: they have to be well thought of to be heard, and to have done enough good here to be given one.</summary>
    void AskForSeat(Person person, string town, string name)
    {
        if (_city.CouncilOf(town).Warlord is { } lord) { Say(person, $"Not while {lord.Name} sits at the table. It doesn't share. Ask again when it's gone, if you're brave enough to make it go."); return; }
        var heard = Repute.Town(town);
        if (heard < CityEconomy.SpeakAt) { Say(person, $"With respect, nobody in {name} knows enough about you to hear you out."); return; }
        if (Repute.Own(town) < CityEconomy.SeatAt) { Say(person, $"They've heard good of you. But the council wants to see it done here, in {name}, not told about from the road. Do more good here, and ask again."); return; }
        TakeSeat(town, name);
        Spread($"council|{town}", $"has taken a seat on the council of {name}", false);
        Repute.Deed(2, town);
        Sound.Ui("quest");
        Save();
        Say(person, $"It's agreed. There's a seat for you at the table in {name}. Try not to break it.");
    }

    /// <summary>Crowns out of the hero's own purse and into the council's: a city's undertakings (see Beyond) want a hundred thousand in the till.</summary>
    void PayTill(Person person, string town, string name)
    {
        var options = new[] { 1_000, 10_000, 50_000 }.Where(n => _player.Crowns >= n).Select(n => ($"{n:N0} crowns", (Action)(() => Pay(n)))).ToList();
        options.Add(($"All of it ({_player.Crowns:N0} crowns)", () => Pay(_player.Crowns)));
        options.Add(("Not today.", () => Say(person, "The ledger will be here.")));
        _hud.Talk(person.Npc.Name, $"Into {name}'s till, then. How much? There's {_city.TillOf(town):N0} in it; the great undertakings want {Beyond.TillNeeded:N0}.", [.. options]);

        void Pay(int crowns)
        {
            crowns = Math.Min(Math.Min(crowns, _player.Crowns), Beyond.MostPaid);
            if (crowns <= 0) { Say(person, "With what?"); return; }
            _player.Crowns -= crowns;
            DoCity(CityAction.CouncilPay(town, _player.Company, crowns));
            Sound.Ui("coin");
            Save();
            Say(person, $"{crowns:N0} crowns, entered. {name}'s till stands at {_city.TillOf(town):N0}.");
        }
    }

    void TakePurse(Person person, string town)
    {
        var purse = _city.CouncilOf(town).Purse;
        if (purse <= 0) { Say(person, "There's nothing in it. Yet."); return; }
        _player.Crowns += purse;
        DoCity(CityAction.CouncilPurse(town, _player.Company));
        Sound.Ui("coin");
        Save();
        Say(person, $"{purse} crowns. I've written it down, as I write everything down.");
    }

    /// <summary>Where to send raiders, and what for. A ruler just gives the word; a seat at the table has to carry the others.</summary>
    void ChooseRaid(Person person, string town, string name, bool sure)
    {
        if (!_city.MayRaid(town)) { Say(person, $"They've not long been out. Nobody's going back on the road for {_city.RaidWait(town)} day{(_city.RaidWait(town) == 1 ? "" : "s")} yet (a day's ten minutes)."); return; }
        // A colony that's never raided is left alone; the first raiders it sends make it fair game.
        if (_city.CouncilOf(town) is { Colony: true, Raider: false })
        {
            _hud.Talk($"The raiders of {name}", $"Nobody has ever raided {name}, because {name} has never raided anybody. Send raiders out once, and it's fair game from then on: towns, and the deviants that sit at their tables, can come for it, its stores, its till, the place itself.",
            [
                ($"Raise them anyway.", () => PickRaid(person, town, name, sure)),
                ("Leave it be.", () => Say(person, "As you say. Quiet's worth something.")),
            ]);
            return;
        }
        PickRaid(person, town, name, sure);
    }

    void PickRaid(Person person, string town, string name, bool sure)
    {
        var options = _city.Neighbours(town).Take(6).Select(id =>
        {
            var there = _city.PlaceCalled(id);
            return ($"Raid {there}", (Action)(() => RaidFor(person, town, name, id, there, sure)));
        }).ToList();
        options.Add(("Not today.", () => Say(person, "As you say.")));
        _hud.Talk($"The raiders of {name}", "Towns remember who raided them, and a bad enough name brings the neighbours down on you together. What happened shows in the journal, under Councils.", [.. options]);
    }

    void RaidFor(Person person, string town, string name, string on, string there, bool sure)
    {
        (string, Action) Aim(string text, RaidAim aim) => (text, () =>
        {
            // A seat at the table puts it to a vote.
            if (!sure) { Put(person, town, MotionKind.Raid, on, aim); return; }
            var news = _city.News.Count;
            DoCity(CityAction.TownRaid(town, on, aim, _player.Company));
            if (!Settling.IsColony(on)) Repute.Deed(-3, on);
            Save();
            Say(person, _city.News.Count > news ? _city.News[^1] : "They can't go. Not there, not now.");
        });
        _hud.Talk($"Raid {there}", "What for?",
        [
            Aim("Their stores: bring back what we can carry.", RaidAim.Supplies),
            Aim("A tribute: they trade on our terms.", RaidAim.Trade),
            Aim("The place itself: it answers to us now.", RaidAim.Land),
            ("Leave it.", () => Say(person, "As you say.")),
        ]);
    }

    // ---- the Councils page ----------------------------------------------------------------------------------------------

    /// <summary>
    /// The journal's Councils page: every council this hero rules or sits on (their colonies' too), and every one a
    /// deviant threw them off. For each, its purse, when its raiders can go out again, what it holds and who pays it, who
    /// it answers to, its name with its neighbours, what's before it, and how its last raids went.
    /// </summary>
    public List<(string Head, string Body, IReadOnlyList<(string Label, Action Act)> Votes)> CouncilsPage()
    {
        var me = _player.Company;
        var rows = new List<(string, string, IReadOnlyList<(string, Action)>)>();
        string Called(string id) => _city.PlaceCalled(id);
        foreach (var (town, c) in _city.Councils.Where(c => c.Value.Heroes.Contains(me)).OrderBy(c => c.Value.Colony ? 0 : 1).ThenBy(c => Called(c.Key), StringComparer.Ordinal))
        {
            var name = Called(town);
            var others = c.Heroes.Where(h => h != me).ToList();
            var head = c.Ruler == me ? $"{name}: you rule it" : $"{name}: you sit on its council, with {string.Join(", ", others.Concat(c.Living).DefaultIfEmpty("nobody"))}";
            if (c.Warlord is { } lord) head += $" (and {lord.Name}, a deviant)";
            var lines = new List<string> { TownSays(town, c), $"Purse: {c.Purse} crowns{(c.Owed.GetValueOrDefault(me) is > 0 and var owed ? $"; {owed} voted you, waiting to be collected there" : "")}." };
            var wait = _city.RaidWait(town);
            lines.Add(wait == 0 ? "Its raiders are ready to go out." : $"Its raiders are back on the road in {wait} day{(wait == 1 ? "" : "s")} (about {wait * 10} min).");
            if (c.Holds.Count > 0) lines.Add($"Holds {string.Join(", ", c.Holds.Select(Called).Order())}: each pays it a quarter of what it earns.");
            if (c.Tribute.Count > 0) lines.Add($"Paid tribute by {string.Join(", ", c.Tribute.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => $"{Called(t.Key)} ({Math.Max(0, t.Value - _city.Day)} days left)"))}.");
            if (_city.Overlord(town) is { } over) lines.Add($"Answers to {Called(over)}, which takes a quarter of what it earns. Beat {Called(over)} in a raid to be out from under it.");
            if (_city.TributeTo(town) is { } payee) lines.Add($"Pays tribute to {Called(payee)}.");
            if (c.Colony) lines.Add(c.Raider ? "It has sent raiders out, so it's fair game: towns and deviants can raid it." : "It has never sent raiders out, so nobody raids it.");
            lines.Add(c.Standing <= CityEconomy.BadName ? "Its name is mud: its neighbours are talking of banding together against it."
                : c.Standing < 0 ? $"Its name with its neighbours is poor ({c.Standing:0.0}); quiet weeks mend it." : "Its name with its neighbours is sound.");
            var votes = new List<(string, Action)>();
            foreach (var m in c.Motions)
            {
                var mine = m.Votes.TryGetValue(me, out var v) ? v ? " You voted for it." : " You voted against it." : " You haven't voted.";
                lines.Add($"Before its council: {(m.By == me ? "your" : m.By + "'s")} motion to {_city.Said(m)} ({Tally(c, m)}).{(m.Kind == MotionKind.Unseat && m.Target == me ? " It's about you, so you've no vote on it." : mine)}");
                if (m.Kind == MotionKind.Unseat && m.Target == me) continue;
                var id = m.Id;
                if (!m.Votes.TryGetValue(me, out var was) || !was) votes.Add(($"Vote for {(m.By == me ? "your" : m.By + "'s")} motion to {_city.Said(m)} ({name})", () => VoteFromAfar(town, id, true)));
                if (!m.Votes.TryGetValue(me, out was) || was) votes.Add(($"Vote against {(m.By == me ? "your" : m.By + "'s")} motion to {_city.Said(m)} ({name})", () => VoteFromAfar(town, id, false)));
            }
            if (c.Raids.Count > 0) lines.Add("Raids:\n   " + string.Join("\n   ", c.Raids.AsEnumerable().Reverse()));
            else lines.Add("No raids yet, sent or suffered.");
            rows.Add((head, string.Join("\n", lines), votes));
        }
        foreach (var (lordTown, lord) in _city.WarlordTowns)
            foreach (var on in lord.Thrown.Keys.Concat(lord.Ousted.Keys).Distinct().Where(t => lord.ThrownOff(t).Contains(me)).Order(StringComparer.Ordinal))
                rows.Add(($"{Called(on)}: thrown off its council", $"{lord.Name}, who rules {Called(lordTown)}, took {Called(on)} and threw you off its council. Your seat's yours again when {lord.Name} falls, or {Called(on)} gets out from under {Called(lordTown)}.", []));
        return rows;
    }

    /// <summary>What a town is, how it's doing, and what it thinks of this hero.</summary>
    string TownSays(string town, TownCouncil c)
    {
        var what = town == CityEconomy.Capital ? "Tristinwold, the capital."
            : _world.Find(town) is { } s ? $"{s.Name}, {(s.IsCity ? s.Epithet : s.What)}."
            : _city.ColonyAt(town) is { } colony ? $"{colony.Name}, your colony: {colony.Members} settler{(colony.Members == 1 ? "" : "s")}, {colony.Guards} guard{(colony.Guards == 1 ? "" : "s")}, {colony.Till} crowns in its till."
            : $"{_city.PlaceCalled(town)}.";
        var p = _city.Prosperity(town);
        var trade = p >= 0.5 ? "Trade is booming" : p >= 0.15 ? "Trade is good" : p > -0.15 ? "Trade is getting by" : p > -0.5 ? "Trade is struggling" : "Trade is dying";
        var fabric = _city.FabricOf(town);
        var homes = fabric.Burnt > 0 || fabric.Derelict > 0 ? $"; {(fabric.Burnt > 0 ? $"{fabric.Burnt} burned home{(fabric.Burnt == 1 ? "" : "s")}" : "")}{(fabric.Burnt > 0 && fabric.Derelict > 0 ? " and " : "")}{(fabric.Derelict > 0 ? $"{fabric.Derelict} left empty" : "")}" : "";
        var you = c.Colony ? "" : $" What it thinks of you: {ReputationBook.Number(Repute.Town(town))} of 5.";
        return $"{what} {trade}{homes}.{you}";
    }

    /// <summary>A vote cast from the Towns page, wherever the hero is: word goes to the council like any other.</summary>
    void VoteFromAfar(string town, int id, bool yes)
    {
        var council = _city.CouncilOf(town);
        if (council.Motions.FirstOrDefault(m => m.Id == id) is not { } m) { _hud.Toast("That's been settled already.", 4); _hud.ShowCouncils(CouncilsPage(), force: true); return; }
        var news = _city.News.Count;
        DoCity(CityAction.CouncilVote(town, _player.Company, id, yes, Repute.Town(town)));
        Save();
        _hud.Toast(council.Motions.Any(o => o.Id == id)
            ? $"Your vote's sent to {_city.PlaceCalled(town)}: {(yes ? "for" : "against")} the motion to {_city.Said(m)} ({Tally(council, m)})."
            : _city.News.Count > news ? _city.News[^1] : "It's settled.", 8);
        _hud.ShowCouncils(CouncilsPage(), force: true);
    }

    /// <summary>For the self-test: the Councils page drawn as it stands.</summary>
    public void ShowCouncilsForTest() => _hud.ShowCouncils(CouncilsPage());

    /// <summary>The places this hero's councils have to do with, for the map: "rule" or "seat" for their own, "held" for what those hold.</summary>
    IEnumerable<(double X, double Z, string Kind)> Holdings()
    {
        var me = _player.Company;
        foreach (var (town, c) in _city.Councils.Where(c => c.Value.Heroes.Contains(me)))
        {
            if (!c.Colony && PlaceAt(town) is { } at) yield return (at.X, at.Z, c.Ruler == me ? "rule" : "seat");
            foreach (var held in c.Holds) if (PlaceAt(held) is { } h) yield return (h.X, h.Z, "held");
        }
    }

    (double X, double Z)? PlaceAt(string town) =>
        town == CityEconomy.Capital ? (0, 0) : _world.Find(town) is { } s ? (s.X, s.Z) : _city.ColonyAt(town) is { } colony ? (colony.X, colony.Z) : null;

    /// <summary>A councillor can be killed like anyone. The town doesn't forget it.</summary>
    void CouncilBlood(Person person, string town, string name) =>
        _hud.Talk($"{person.Npc.Name}, of the council of {name}", $"Kill a councillor of {name}, here, in the open? Win or lose, the whole town will know.",
        [
            ("Do it.", () => StartBloodDuel(person, null)),
            ("No.", () => Say(person, "Was there something else?")),
        ]);

    /// <summary>A blood duel ended: a councillor beaten is dead, and a hero beaten limps away.</summary>
    void CouncilDuelOver(Enemy foe, Person rival, bool won)
    {
        var town = rival.Npc.HomeId;
        Repute.Deed(-6, town);
        Repute.Harmed(rival.Npc.Id, rival.Npc.Name);
        GetTree().CreateTimer(2.5).Timeout += () =>
        {
            if (IsInstanceValid(foe)) foe.QueueFree();
            if (!IsInstanceValid(rival)) return;
            if (won) rival.QueueFree();
            else { rival.Visible = true; rival.CollisionLayer = 1; }
        };
        if (!won)
        {
            _player.Stats.Heal(_player.Stats.MaxHealth * 0.3);
            _hud.Toast($"{rival.Npc.First} lets you live, and tells everyone.", 6);
            return;
        }
        DoCity(CityAction.CouncilFall(town, rival.Npc.Id));
        _hud.Toast(_city.CouncilOf(town).Ruler == _player.Company ? $"You're the last of the council left standing. {rival.Npc.HomeName} is yours." : $"{rival.Npc.Name} is dead.", 8);
    }
}
