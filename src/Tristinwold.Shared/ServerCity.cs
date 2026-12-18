using Tristinwold.Gameplay;

namespace Tristinwold.Shared;

/// <summary>
/// The city everyone shares: one Tristinwold economy on the server. Every company's sales, purchases, deliveries
/// and gifts are done to it, its days turn over while anyone is playing (ten minutes a day, as in a game on its
/// own), and every game gets the city as it stands, at most once a second.
/// </summary>
public sealed partial class ServerCore
{
    bool _cityChanged;
    DateTime _cityClock = DateTime.MinValue;

    public CityEconomy City => State.City ??= CityEconomy.Start(_rng.NextULong());

    CitySnapshot CityMessage() => new(City, State.CitySeconds);

    IReadOnlyList<Outgoing> OnCityTrade(string player, CityTrade t)
    {
        var news = City.News.Count;
        // Only a living deviant can take a town, under its own name and kind, and only one too strong for the hero it was set on.
        if (t.Action is { Kind: "assault_begin" } begin)
        {
            if (begin.Assault is not { } a || !Guid.TryParse(a.By, out var id) || World.Find(id) is not { Alive: true } dev
                || !State.Groups.TryGetValue(player, out var g) || g.Level > 0 && !World.Outclasses(dev, g.Level)) return [];
            t = t with { Action = begin with { Assault = new Assault { Town = a.Town, By = a.By, Name = dev.FullName, Kind = dev.BaseForm ?? dev.Kind, Level = dev.Level, Rank = (int)dev.Rank } } };
        }
        // A hero's chests and shops are their own: nobody else fills, empties or shuts them. Breaking into one is another matter.
        if (!CityEconomy.ChestActionAllowed(player, t.Action)) return [Refused(player, "That isn't yours.")];
        if (t.Action.Kind == "chest_break") return BreakChest(player, t.Action);
        // A guild's rolls are its founder's to keep: anyone joins, asks or leaves only for themselves.
        var guild = t.Action.Kind.StartsWith("guild_", StringComparison.Ordinal);
        if (guild && !City.GuildActionAllowed(player, t.Action)) return [Refused(player, "Only the hall's founder can do that.")];
        // A notice on the job board is its asker's, and a job's done by whoever says they are.
        if (t.Action.Kind.StartsWith("job_", StringComparison.Ordinal) && !City.JobActionAllowed(player, t.Action)) return [Refused(player, "That notice isn't yours.")];
        // A shrine's its founder's to pull down and collect from; everyone joins, leaves, prays and gives in their own name.
        if (t.Action.Kind.StartsWith("faith_", StringComparison.Ordinal) && !City.FaithActionAllowed(player, t.Action)) return [Refused(player, "That shrine isn't yours.")];
        // Nobody's taken into a faith, a cult or another hero's guild before they've made a name (when the server knows their level).
        if (t.Action.Kind is "faith_join" or "guild_join" && LevelOf(player) is > 0 and < Faiths.JoinLevel)
            return [Refused(player, $"Nobody takes in a beginner. Come back at level {Faiths.JoinLevel}.")];
        // What a hero asks for in their own words is kept for whoever runs the world to read, too: the game can't always do it yet.
        if (t.Action is { Kind: "job_post", Town: nameof(BoardKind.Request) } asked && JobBoard.Tidy(asked.Items?.FirstOrDefault()) is { Length: >= 3 } words)
        {
            State.Asks.Add($"day {City.Day}, {player}: {words} ({Math.Clamp(asked.Crowns, 0, JobBoard.MostPay)} crowns)");
            if (State.Asks.Count > 300) State.Asks.RemoveRange(0, State.Asks.Count - 300);
            Dirty = true;
        }
        // A hall goes back up as it stood only for its own founder.
        if (t.Action is { Kind: "hall_restore", Hall: { } restored } && !restored.Owner.Equals(player, StringComparison.OrdinalIgnoreCase)) return [Refused(player, "That isn't yours.")];
        // Who stands watch at a hall is its founder's to say.
        if (t.Action is { Kind: "hall_watch", Contract: { } watched } && !(City.Halls.TryGetValue(watched, out var kept) && kept.Owner.Equals(player, StringComparison.OrdinalIgnoreCase)))
            return [Refused(player, "That isn't yours.")];
        // A hall that won't stand where it was founded: its founder hears why, rather than seeing it simply vanish.
        var founding = t.Action.Kind is "hall_found" or "hall_restore" ? City.WhyNoHall(t.Action) : null;
        // And a shrine the same: raised here in the founder's game, and refused there, it would vanish with what it cost and no word why.
        var raising = t.Action.Kind is "faith_found" or "faith_restore" ? City.WhyNoShrine(t.Action) : null;
        var shrines = City.NextShrine;
        City.Apply(t.Action);
        _cityChanged = true;
        if (raising is not null && City.NextShrine == shrines) return [Refused(player, $"Your shrine couldn't be raised there. {raising}")];
        if (founding is not null && t.Action.Hall is { } unbuilt && (t.Action.Contract is not { } key || !City.Halls.ContainsKey(key)))
            return [Refused(player, $"{unbuilt.Name} couldn't be founded there. {founding}")];
        // A gift that finishes the works is news for everybody else (the giver's game has already said so).
        var outgoing = City.News.Skip(news).Select(n => new Outgoing(null, new Notice(NoticeKind.World, $"In Tristinwold: {n}"), Except: player)).ToList();
        if (guild) outgoing.AddRange(GuildWord(player, t.Action));
        return outgoing;
    }

    /// <summary>The city's clock, and its news; and the city as it stands to every game, when it's changed.</summary>
    double _storeSeconds;
    const double StoreEvery = 30;

    IReadOnlyList<Outgoing> TickCity()
    {
        var now = _clock();
        var roster = new List<Outgoing>();
        // The city only lives while someone's in it, and a stalled server doesn't run the days on in a rush.
        if (_cityClock != DateTime.MinValue)
        {
            var passed = Math.Clamp((now - _cityClock).TotalSeconds, 0, 60);
            if (_online.Count > 0) State.CitySeconds += passed;
            // Heroes' homes don't wait for anyone: their people work, and their shops serve, as long as the server's up.
            if ((_storeSeconds += passed) >= StoreEvery)
            {
                City.TendStores(_storeSeconds);
                City.TendHalls(_storeSeconds);
                City.TendKorrin();
                City.TendRaid();
                if (City.TendMotions(_storeSeconds)) _cityChanged = true;
                // The strong go for the strong: past every hero playing, Ronacse and the worst deviants come for the towns.
                var heard = City.News.Count;
                var sacked = City.TendAssaults(StrongestOnline(),
                    World.Living.Select(n => new AssaultCandidate(n.Id.ToString(), n.FullName, n.BaseForm ?? n.Kind, n.Level, (int)n.Rank, Tristinwold.Deviant.DeviantWorld.Might(n))).ToList());
                roster.AddRange(City.News.Skip(heard).Select(n => new Outgoing(null, new Notice(NoticeKind.World, n))));
                var grown = new List<Tristinwold.Deviant.WorldEvent>();
                foreach (var a in sacked)
                    if (Guid.TryParse(a.By, out var id)) grown.AddRange(World.Empower(id, 10, "It sacked a town, and nobody could stop it."));
                if (sacked.Count > 0) roster.AddRange(WorldChanged(grown));
                // The named deviants on the roster can sit at a council's table, and come for the heroes who rule one.
                var schemed = City.TendWarlords(World.Living.Select(Warlords.From).ToList());
                _storeSeconds = 0;
                _cityChanged = City.Stores.Count + City.Halls.Count > 0 || City.Assaults.Count > 0 || sacked.Count > 0 || schemed || _cityChanged;
            }
        }
        _cityClock = now;
        var news = City.Advance(State.CitySeconds);
        if (news.Count == 0 && !_cityChanged) return roster;
        _cityChanged = false;
        Dirty = true;
        return [.. roster, new(null, CityMessage()), .. news.Select(n => new Outgoing(null, new Notice(NoticeKind.World, $"In Tristinwold: {n}")))];
    }
}
