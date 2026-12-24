using System.Text;
using Tristinwold.Deviant;

namespace Tristinwold.Shared;

public sealed class ServerOptions
{
    public string Password { get; init; } = "";
    /// <summary>When false, only the DM console can close contracts. With no DM, players close their own.</summary>
    public bool PlayersFinishContracts { get; init; } = true;
    /// <summary>Chance that Vann intercepts a dead drop.</summary>
    public double InterceptChance { get; init; } = 0.25;
    /// <summary>How long after a group leaves an area another arriving group still finds its tracks.</summary>
    public TimeSpan NearMissWindow { get; init; } = TimeSpan.FromMinutes(3);
    /// <summary>Chance that two groups in the same place get pulled apart by a time-skip.</summary>
    public double RewindChance { get; init; } = 0.35;
    public int CoppersPerCrown { get; init; } = 100;

    /// <summary>Vann plays himself: forges notes, posts rival jobs, spreads rumours, steers each company.</summary>
    public bool VannEnabled { get; init; } = true;
    /// <summary>Average real minutes between Vann's unprompted schemes.</summary>
    public double VannMinutesBetweenSchemes { get; init; } = 6;
    public double ForgeChance { get; init; } = 0.2;
    public double RivalJobChance { get; init; } = 0.4;
    /// <summary>Contracts a company finishes before the Saved Man shows them who he is.</summary>
    public int ContractsBeforeReveal { get; init; } = 3;
    /// <summary>When two companies with hidden Keystones share a place and no time-skip pulls them apart.</summary>
    public double KeystoneMeetChance { get; init; } = 0.5;
}

/// <summary>
/// A message for one player, or for everyone (To = null) except perhaps one. When Scene is
/// set the message is one of Vann's lines and a voice may rewrite its text before it's sent.
/// </summary>
public sealed record Outgoing(string? To, Message Message, string? Except = null, VannScene? Scene = null);

/// <summary>
/// The shared-world rules, with no networking in it: connections hand it messages and send
/// whatever it returns. Not thread-safe: the server calls it under one lock.
/// </summary>
public sealed partial class ServerCore
{
    readonly ServerOptions _options;
    readonly Func<DateTime> _clock;
    readonly Rng _rng;
    readonly HashSet<string> _online = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, (string Area, DateTime Left)> _lastLeft = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Where each player online was last seen (not saved: it means nothing once they're gone).</summary>
    readonly Dictionary<string, Moved> _sights = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>When each winner last had spoils from each loser ("winner|loser"): once an hour, so friends can't farm each other.</summary>
    readonly Dictionary<string, DateTime> _spoiled = new(StringComparer.OrdinalIgnoreCase);

    public CampaignState State { get; }
    public DeviantWorld World { get; private set; }
    /// <summary>Set whenever something worth saving changed.</summary>
    public bool Dirty { get; set; }

    public ServerCore(CampaignState state, ServerOptions? options = null, ulong seed = 0, Func<DateTime>? clock = null)
    {
        State = state;
        _options = options ?? new ServerOptions();
        _clock = clock ?? (() => DateTime.UtcNow);
        _rng = new Rng(seed == 0 ? (ulong)DateTime.UtcNow.Ticks : seed);
        World = state.DeviantWorldJson is { } json ? DeviantWorld.FromJson(json) : new DeviantWorld(_rng.NextULong());
    }

    public IEnumerable<string> Online => _online;

    /// <summary>The most of a hero's company that other games are told about.</summary>
    public const int MostFollowers = 10;

    // ---- Connections --------------------------------------------------------------------------

    public bool PasswordOk(string password) => _options.Password.Length == 0 || password == _options.Password;

    /// <summary>Has anyone played under this name in this campaign?</summary>
    public bool Known(string name) => State.Groups.ContainsKey(name.Trim());

    public IReadOnlyList<Outgoing> Connect(Hello hello)
    {
        var name = hello.Player.Trim();
        if (hello.ProtocolVersion != Wire.ProtocolVersion)
            return [new(name, new Rejected(Wire.Mismatch(Wire.ProtocolVersion, hello.ProtocolVersion)))];
        if (_options.Password.Length > 0 && hello.Password != _options.Password)
            return [new(name, new Rejected("Wrong password."))];
        if (name.Length is 0 or > 24)
            return [new(name, new Rejected("Pick a player name of 1-24 characters."))];
        // Still online from an older session (the game closed or lost its connection before the server noticed): this login
        // takes its place rather than being turned away. The host closes the old one.
        var again = _online.Contains(name);

        if (!State.Groups.TryGetValue(name, out var group))
            State.Groups[name] = group = new Group { Player = name };
        if (hello.Party.Count > 0) group.Party = [.. hello.Party];
        // Every table has one Keystone, and nobody knows who until the DM says so.
        if (group.Keystone is null && group.Party.Count > 0) group.Keystone = _rng.Pick(group.Party);
        group.LastSeen = _clock();
        _online.Add(name);
        KnowsChat(name, hello);
        KnowsDeviants(name, hello);
        KnowsCreatures(name, hello);
        KnowsFoes(name, hello);
        KnowsVessels(name, hello);
        Dirty = true;
        var asleep = State.Sleepers.ContainsKey(name);
        var away = WakeUp(name);

        var outgoing = new List<Outgoing>
        {
            new(name, new Welcome(name, State.Campaign, [.. State.Flags, Wire.ChatFeature, Wire.BoardFeature, Wire.FaithFeature, Wire.FaithKeepFeature, Wire.BigMessagesFeature, Wire.ChestFeature, Wire.MoreChestsFeature, Wire.HallFeature, Wire.ManyHallsFeature, Wire.RideFeature, Wire.DeviantsFeature, Wire.CreaturesFeature, Wire.FoesFeature, Wire.VesselsFeature])),
            new(name, new DeviantSnapshot(World.ToJson())),
            new(name, new Board(PublicBoard())),
            new(name, CityMessage()),
            new(null, RosterMessage()),
        };
        if (!again) outgoing.Add(new(null, new Notice(NoticeKind.World, $"{name}'s company has arrived in Tristinwold."), Except: name));
        // Everyone already out there, where they were last seen, so the newcomer sees them at once.
        foreach (var (other, where) in _sights)
            if (!other.Equals(name, StringComparison.OrdinalIgnoreCase)) outgoing.Add(new(name, new Seen(other, where)));
        // Everyone who's gone, asleep where they left; and if this one was asleep too, they're up now (and told what they missed).
        outgoing.Add(new(asleep ? null : name, SleepersMessage()));
        if (away is not null) outgoing.Add(new(name, away));
        if (ChatFor(name) is { } said) outgoing.Add(said); // what's been said lately
        if (CreaturesFor(name) is { } wounded) outgoing.Add(new(name, wounded)); // the wild's creatures hurt or dead just now
        if (VesselsFor(name) is { } vessels) outgoing.Add(new(name, vessels)); // everyone's boats and aircraft, where they lie
        outgoing.AddRange(MailFor(name)); // whose chests they broke into while this hero was away
        return outgoing;
    }

    public IReadOnlyList<Outgoing> Disconnect(string player)
    {
        if (!_online.Remove(player)) return [];
        _chatters.Remove(player);
        ForgetDeviants(player);
        _creatureKnowers.Remove(player);
        _foeKnowers.Remove(player);
        var vessels = LeaveVesselsOf(player); // one they'd taken lies where they were last seen
        FallAsleep(player);
        _sights.Remove(player);
        if (State.Groups.TryGetValue(player, out var g) && g.Area.Length > 0) _lastLeft[player] = (g.Area, _clock());
        return [new(null, RosterMessage()), new(null, SleepersMessage()), .. vessels];
    }

    // ---- Player messages ------------------------------------------------------------------------

    public IReadOnlyList<Outgoing> Handle(string player, Message message)
    {
        if (!_online.Contains(player) || !State.Groups.TryGetValue(player, out var group)) return [];
        group.LastSeen = _clock();
        return message switch
        {
            Presence p => OnPresence(group, p),
            ReportBattle r => OnBattle(player, r.Report),
            Rested => AdvanceDay($"{player}'s company rests. A day passes in Tristinwold."),
            ClaimContract c => OnClaim(group, c.ContractId),
            AbandonContract a => OnAbandon(group, a.ContractId),
            FinishContract f when _options.PlayersFinishContracts => OnPlayerFinish(group, f.ContractId),
            FinishContract => [new(player, new Notice(NoticeKind.Error, "The DM closes contracts in this campaign. Tell them you're done."))],
            LeaveDrop d => OnDrop(group, d),
            Say s => OnSay(player, s),
            Whisper w => OnWhisper(player, w),
            GuildSay g => OnGuildSay(player, g),
            EncounterStarted e => OnEncounter(player, e),
            CityTrade t => OnCityTrade(player, t),
            Moved m => OnMoved(player, m),
            StrikeHero s => OnStrikeHero(player, s),
            HeroFell f => OnHeroFell(player, f),
            SleepSpot s => OnSleepSpot(player, s),
            StrikeDeviant s => OnStrikeDeviant(player, s),
            DeviantRoams r => OnDeviantRoams(player, r),
            StrikeCreature s => OnStrikeCreature(player, s),
            StrikeFoe s => OnStrikeFoe(player, s),
            VesselAt v => OnVesselAt(player, v),
            VesselGone v => OnVesselGone(player, v),
            TakeVessel v => OnTakeVessel(player, v),
            LeaveVessel v => OnLeaveVessel(player, v),
            CallVessel v => OnCallVessel(player, v),
            VesselSeen v => OnVesselSeen(player, v),
            _ => [],
        };
    }

    /// <summary>A hero moved: everyone else sees where. Nothing is saved; a position is stale the moment it's sent.</summary>
    IReadOnlyList<Outgoing> OnMoved(string player, Moved m)
    {
        var where = m with
        {
            Look = Clip(m.Look, 40), Avatar = m.Avatar is null ? null : Clip(m.Avatar, 400), Name = Clip(m.Name, 40), Clip = m.Clip is null ? null : Clip(m.Clip, 40), Gear = m.Gear is null ? null : Clip(m.Gear, 1200),
            Followers = m.Followers?.Take(MostFollowers).Select(f => f with { Name = Clip(f.Name, 40), Look = Clip(f.Look, 60), Gear = f.Gear is null ? null : Clip(f.Gear, 300), Kind = f.Kind is null ? null : Clip(f.Kind, 60), Level = Math.Clamp(f.Level, 0, 99) }).ToList(),
            Ride = m.Ride is not { Kind: not null } r ? null : r with { Kind = Clip(r.Kind, 60), Name = r.Name is null ? null : Clip(r.Name, 40), Size = float.IsFinite(r.Size) ? Math.Clamp(r.Size, 0.1f, 20f) : 1 },
        };
        where = where with { Foes = Tidy(player, m.Foes) };
        _sights[player] = where with { Foes = null }; // a newcomer is told where they are, not a fight that's moved on
        if (where.Foes is not null) return [.. SeenWithFoes(player, where), .. VesselCarried(player, where)];
        return [new(null, new Seen(player, where), Except: player), .. VesselCarried(player, where)];
    }

    /// <summary>The most one blow between heroes may do, and the most of anything one fall may hand over.</summary>
    public const double MostBlow = 1_000_000;
    public const int MostSpoil = 10_000_000;
    /// <summary>How long before beating the same hero again pays again.</summary>
    public static readonly TimeSpan SpoilsEvery = TimeSpan.FromHours(1);

    /// <summary>A hero struck another: the blow goes to the one it landed on, whose game decides what it does.</summary>
    IReadOnlyList<Outgoing> OnStrikeHero(string player, StrikeHero s)
    {
        if (!double.IsFinite(s.Damage) || s.Damage <= 0 || s.Target is null) return [];
        var target = _online.FirstOrDefault(o => o.Equals(s.Target.Trim(), StringComparison.OrdinalIgnoreCase));
        if (target is null) return StrikeSleeper(player, s); // gone: their hero's asleep, if it's anywhere
        if (target.Equals(player, StringComparison.OrdinalIgnoreCase)) return [];
        return [new(target, new HeroStruck(player, Math.Min(s.Damage, MostBlow), s.Kind, s.Attack, s.Crit))];
    }

    /// <summary>A hero went down to another: the winner is told what's theirs for it.</summary>
    IReadOnlyList<Outgoing> OnHeroFell(string player, HeroFell f)
    {
        var killer = _online.FirstOrDefault(o => o.Equals(f.Killer?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (killer is null || killer.Equals(player, StringComparison.OrdinalIgnoreCase)) return [];
        var now = _clock();
        var pair = $"{killer}|{player}";
        if (_spoiled.TryGetValue(pair, out var last) && now - last < SpoilsEvery)
        {
            var wait = (int)Math.Ceiling((SpoilsEvery - (now - last)).TotalMinutes);
            return
            [
                new(killer, new Notice(NoticeKind.World, $"You've beaten {player} again, but there's nothing more to win from them for {wait} minute{(wait == 1 ? "" : "s")}.")),
                new(killer, new HeroSpoils(player, [], 0, 0, 0, LevelOf(player), Again: true)), // still a fall: murder is murder, the hour or no
                new(null, new Notice(NoticeKind.World, $"{killer} has cut down {player}."), Except: killer),
            ];
        }
        _spoiled[pair] = now;
        static int Fair(int n) => Math.Clamp(n, 0, MostSpoil);
        var items = (f.Items ?? []).Where(i => !string.IsNullOrWhiteSpace(i.Id) && i.N > 0).Take(500)
            .Select(i => new SpoilItem(Clip(i.Id, 80), Fair(i.N))).ToList();
        return
        [
            new(killer, new HeroSpoils(player, items, Fair(f.Crowns), Fair(f.GearCrowns), Fair(f.Bounty), LevelOf(player))),
            new(null, new Notice(NoticeKind.World, $"{killer} has cut down {player}{(f.Bounty > 0 ? $", and collects the {Fair(f.Bounty)} crowns on {player}'s head" : "")}."), Except: killer),
        ];
    }

    /// <summary>The highest level a game can claim for its hero.</summary>
    const int MostLevel = 1000;

    /// <summary>A hero's level, as their game last said it (0 if it never has).</summary>
    int LevelOf(string player) => State.Groups.TryGetValue(player, out var g) ? Math.Clamp(g.Level, 0, MostLevel) : 0;

    /// <summary>The strongest hero playing now, by what their games have said (0 if none has).</summary>
    int StrongestOnline() => State.Groups.Values.Where(g => _online.Contains(g.Player)).Select(g => g.Level).DefaultIfEmpty(0).Max();

    IReadOnlyList<Outgoing> OnPresence(Group group, Presence p)
    {
        if (p.Level is > 0 and <= MostLevel) group.Level = p.Level.Value;
        var area = State.Place(Clip(p.Area, 80));
        if (p.Party.Count > 0) group.Party = [.. p.Party.Take(3)];
        if (area == group.Area) return [new(null, RosterMessage())];

        var now = _clock();
        if (group.Area.Length > 0) _lastLeft[group.Player] = (group.Area, now);
        group.Area = area;
        Dirty = true;

        var outgoing = new List<Outgoing> { new(null, RosterMessage()) };

        var notes = State.Drops
            .Where(d => d.Area == area && !d.Intercepted && !d.From.Equals(group.Player, StringComparison.OrdinalIgnoreCase))
            .Select(d => new DeadDropView(d.From, d.Text, d.Day)).ToList();
        if (notes.Count > 0) outgoing.Add(new(group.Player, new Drops(area, notes)));

        // Near misses: the groups share a city but Vann keeps them from meeting.
        foreach (var other in State.Groups.Values.Where(g => g != group && _online.Contains(g.Player) && g.Area == area))
        {
            // Vann can't always stop it: if two hidden Keystones slip through, time stops.
            if (!_rng.Chance(_options.RewindChance) && _rng.Chance(_options.KeystoneMeetChance) && KeystonesMeet(group, other, area) is { Count: > 0 } meeting)
            {
                outgoing.AddRange(meeting);
                continue;
            }
            outgoing.Add(new(group.Player, new Notice(NoticeKind.NearMiss, $"{other.Player}'s company is in {area} too. Look about for them.")));
            outgoing.Add(new(other.Player, new Notice(NoticeKind.NearMiss, $"{group.Player}'s company has come to {area}.")));
        }
        foreach (var (who, (leftArea, when)) in _lastLeft)
        {
            if (leftArea != area || who.Equals(group.Player, StringComparison.OrdinalIgnoreCase) || now - when > _options.NearMissWindow) continue;
            if (State.Groups.TryGetValue(who, out var g) && g.Area == area) continue; // already reported above
            outgoing.Add(new(group.Player, new Notice(NoticeKind.NearMiss,
                $"Fresh tracks in {area}: {who}'s company was here only minutes ago.")));
        }
        return outgoing;
    }

    IReadOnlyList<Outgoing> OnBattle(string player, BattleReport report)
    {
        // Each table only speaks for itself, and what a hero dropped is kept within reason.
        var sane = report with { Players = [player], AreaId = State.Place(Clip(report.AreaId, 80)), Dropped = Sane(report.Dropped), Who = report.Who is null ? null : Clip(report.Who, 140) };
        foreach (var e in sane.Enemies) if (e.DeviantId is { } fought) _planted.Remove(fought); // that fight's over: it's free again
        var events = World.RecordBattle(sane);
        // What the deviants did is talked of where it happened.
        foreach (var r in DeviantRumours(events, sane)) _cityChanged |= City.Heard(r);
        var outgoing = WorldChanged(events).ToList();
        foreach (var r in World.TakeRecovered()) // what the deviants they brought down were carrying, to whoever's report it was
            outgoing.Add(new(player, new HoardRecovered(r.Name, r.Hoard.Crowns, r.Hoard.Items)));
        return outgoing;
    }

    /// <summary>The most kinds of goods, and of any one, a hero can drop in one fall.</summary>
    const int MostDroppedKinds = 200, MostDroppedEach = 100_000;

    /// <summary>A dropped hoard as the server will keep it: no negatives, nothing absurd, short names.</summary>
    static Hoard? Sane(Hoard? h)
    {
        if (h is null) return null;
        var items = h.Items.Where(kv => kv.Value > 0 && !string.IsNullOrWhiteSpace(kv.Key) && kv.Key.Length <= 64).Take(MostDroppedKinds)
            .ToDictionary(kv => kv.Key, kv => Math.Min(kv.Value, MostDroppedEach));
        var sane = new Hoard { Crowns = Math.Clamp(h.Crowns, 0, MostSpoil), Items = items };
        return sane.Empty ? null : sane;
    }

    IReadOnlyList<Outgoing> OnEncounter(string player, EncounterStarted e)
    {
        var level = e.Level is > 0 and <= MostLevel ? e.Level : null;
        if (level is { } l && State.Groups.TryGetValue(player, out var group)) group.Level = l;
        var spawns = World.PlanEncounter(State.Place(Clip(e.Area, 80)), e.Enemies.Take(32).ToList(), [player], level, n => BusyElsewhere(n.Id, player));
        if (spawns.Count == 0) return [];
        foreach (var s in spawns) _planted[s.DeviantId] = (player, _clock());
        Dirty = true; // the plan used the world's dice
        return [new(player, new DeviantAppears(spawns))];
    }

    public IReadOnlyList<Outgoing> AdvanceDay(string announcement)
    {
        var events = World.AdvanceDay();
        var outgoing = new List<Outgoing> { new(null, new Notice(NoticeKind.World, announcement)) };
        outgoing.AddRange(WorldChanged(events));
        return outgoing;
    }

    IReadOnlyList<Outgoing> WorldChanged(IReadOnlyList<WorldEvent> events)
    {
        State.DeviantWorldJson = World.ToJson();
        Dirty = true;
        var outgoing = new List<Outgoing> { new(null, new DeviantSnapshot(State.DeviantWorldJson)) };
        if (events.Count > 0) outgoing.Add(new(null, new DeviantEvents(events)));
        return outgoing;
    }

    IReadOnlyList<Outgoing> OnClaim(Group group, string id)
    {
        var contract = Find(id);
        if (contract is null) return [Error(group.Player, "No such contract.")];
        if (contract.Status != ContractStatus.Open)
            return [Error(group.Player, $"\"{contract.Title}\" is already taken{(contract.ClaimedBy is null ? "" : $" by {contract.ClaimedBy}")}.")];
        contract.Status = ContractStatus.Claimed;
        contract.ClaimedBy = group.Player;
        Dirty = true;
        return
        [
            new(null, new Board(PublicBoard())),
            new(null, new Notice(NoticeKind.Contract, $"{group.Player}'s company took the contract \"{contract.Title}\".")),
            .. PostRivalJob(group, contract),
        ];
    }

    IReadOnlyList<Outgoing> OnAbandon(Group group, string id)
    {
        var contract = Find(id);
        if (contract is null || contract.Status != ContractStatus.Claimed || contract.ClaimedBy != group.Player)
            return [Error(group.Player, "You haven't claimed that contract.")];
        contract.Status = ContractStatus.Open;
        contract.ClaimedBy = null;
        Dirty = true;
        return
        [
            new(null, new Board(PublicBoard())),
            new(null, new Notice(NoticeKind.Contract, $"\"{contract.Title}\" is back on the board.")),
        ];
    }

    IReadOnlyList<Outgoing> OnPlayerFinish(Group group, string id)
    {
        var contract = Find(id);
        if (contract is null || contract.Status != ContractStatus.Claimed || contract.ClaimedBy != group.Player)
            return [Error(group.Player, "You haven't claimed that contract.")];
        return Complete(contract).Outgoing;
    }

    /// <summary>Closes a contract and pays the group that held it. The DM sees who became Vann.</summary>
    public (IReadOnlyList<Outgoing> Outgoing, string DmNote) Complete(Contract contract)
    {
        var player = contract.ClaimedBy;
        contract.Status = ContractStatus.Done;
        contract.FinishedBy = player;
        Dirty = true;
        var outgoing = new List<Outgoing>
        {
            new(null, new Board(PublicBoard())),
            new(null, new Notice(NoticeKind.Contract, $"\"{contract.Title}\" is done{(player is null ? "" : $", thanks to {player}'s company")}.")),
        };
        var note = $"\"{contract.Title}\" closed.";
        if (player is not null && State.Groups.TryGetValue(player, out var group))
        {
            group.ContractsDone++;
            outgoing.Add(new(player, new Reward(contract.Id, contract.Pay * _options.CoppersPerCrown)));
            // Vann's rule: the first person a table saves is Vann, whoever it was.
            var firstRescue = group.SavedMan is null && contract.InDanger is not null;
            if (firstRescue)
            {
                group.SavedMan = contract.InDanger;
                note += $" {player}'s table saved {contract.InDanger}: that is their Vann.";
            }
            outgoing.AddRange(AfterContract(group, firstRescue));
        }
        return (outgoing, note);
    }

    IReadOnlyList<Outgoing> OnDrop(Group group, LeaveDrop d)
    {
        var text = Clip(d.Text, 600);
        if (text.Length == 0) return [];
        var area = State.Place(Clip(d.Area, 80));
        var forged = ForgeNote(group);
        var drop = new DeadDrop
        {
            Area = area, From = group.Player, Day = World.Day,
            Text = forged ?? text,
            Original = forged is null ? null : text,
            Intercepted = forged is null && _rng.Chance(_options.InterceptChance),
        };
        State.Drops.Add(drop);
        Dirty = true;

        var outgoing = new List<Outgoing> { new(group.Player, new Notice(NoticeKind.World, $"You leave a note hidden in {area}.")) };
        if (!drop.Intercepted)
        {
            foreach (var other in State.Groups.Values.Where(g => g != group && _online.Contains(g.Player) && g.Area == area))
                outgoing.Add(new(other.Player, new Drops(area, [new DeadDropView(drop.From, drop.Text, drop.Day)])));
        }
        return outgoing;
    }

    // ---- DM console ------------------------------------------------------------------------------

    public const string DmHelp = """
        who                        groups, areas, keystones, who their Vann is
        board                      contracts with their secrets
        post <id> <pay> <title>    pin a new contract
        asks                       what players have asked for on the job board in their own words
        done <id>                  close a contract and pay whoever holds it
        reopen <id>                put a contract back on the board
        say <text>                 announce to every table (it goes on the world chat, from the server)
        chat [n]                   the last n lines of chat (20 if not given), and who's muted
        mute <player> [minutes]    nothing they say on chat goes out for a while (30 minutes if not given)
        unmute <player>            let them talk again
        tell <player> <text>       whisper to one table
        keystone <player> [name]   reveal that table's Keystone (or set it to <name>)
        flag <name> | unflag <name>   world consequences shared by every table
        drops                      list dead drops (* = intercepted by Vann, ~ = forged)
        release <n>                let intercepted drop n reach its area
        day                        advance the world one day
        deviants                    living deviants
        save                       save now
        """;

    public (string Reply, IReadOnlyList<Outgoing> Outgoing) Dm(string line)
    {
        var parts = line.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return ("", []);
        var rest = parts.Length > 1 ? parts[1].Trim() : "";
        string Arg(int i) => rest.Split(' ', StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(i) ?? "";
        string After(int i) => string.Join(' ', rest.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(i));

        switch (parts[0].ToLowerInvariant())
        {
            case "help": return (DmHelp, []);
            case "who":
            {
                var sb = new StringBuilder();
                foreach (var g in State.Groups.Values)
                    sb.AppendLine($"{g.Player} [{(_online.Contains(g.Player) ? "online" : "offline")}] in {Or(g.Area, "?")}: " +
                        $"{string.Join(", ", g.Party)} | keystone {Or(g.Keystone, "?")}{(g.KeystoneRevealed ? " (revealed)" : "")} | " +
                        $"saved man: {Or(g.SavedMan, "none yet")} | contracts done {g.ContractsDone}");
                return (sb.Length == 0 ? "No groups yet." : sb.ToString().TrimEnd(), []);
            }
            case "board":
                return (string.Join('\n', State.Contracts.Select(c =>
                    $"[{c.Id}] {c.Status}{(c.ClaimedBy is null ? "" : $" ({c.ClaimedBy})")} {c.Title} - {c.Pay} gp, {c.PostedBy}. Secret: {Or(c.Secret, "-")}")), []);
            case "asks":
                return (State.Asks.Count == 0 ? "Nobody's asked for anything in their own words yet." : string.Join('\n', State.Asks), []);
            case "post":
            {
                if (!int.TryParse(Arg(1), out var pay) || Arg(0).Length == 0 || After(2).Length == 0)
                    return ("usage: post <id> <pay> <title>", []);
                if (Find(Arg(0)) is not null) return ($"A contract with id {Arg(0)} already exists.", []);
                State.Contracts.Add(new Contract { Id = Arg(0), Title = After(2), PostedBy = "The DM", Pay = pay });
                Dirty = true;
                return ("Posted.", [new(null, new Board(PublicBoard())), new(null, new Notice(NoticeKind.Contract, $"New on the board: \"{After(2)}\" ({pay} gp)."))]);
            }
            case "done":
            {
                if (Find(Arg(0)) is not { } c) return ("No such contract.", []);
                var (outgoing, note) = Complete(c);
                return (note, outgoing);
            }
            case "reopen":
            {
                if (Find(Arg(0)) is not { } c) return ("No such contract.", []);
                c.Status = ContractStatus.Open;
                c.ClaimedBy = c.FinishedBy = null;
                Dirty = true;
                return ("Reopened.", [new(null, new Board(PublicBoard()))]);
            }
            case "say":
                return rest.Length == 0 ? ("usage: say <text>", []) : ("Sent.", ServerSays(rest));
            case "tell":
                return State.Groups.ContainsKey(Arg(0))
                    ? ("Sent.", [new(Arg(0), new Notice(NoticeKind.Dm, After(1), "DM"))])
                    : ("No such player.", []);
            case "keystone":
            {
                if (!State.Groups.TryGetValue(Arg(0), out var g)) return ("No such player.", []);
                if (After(1).Length > 0) g.Keystone = After(1);
                if (g.Keystone is null) return ("That table has no party yet.", []);
                g.KeystoneRevealed = true;
                Dirty = true;
                return ($"{g.Player}'s Keystone is {g.Keystone}.", [new(null, new KeystoneRevealed(g.Player, g.Keystone))]);
            }
            case "flag":
                if (rest.Length == 0) return (string.Join(", ", State.Flags), []);
                State.Flags.Add(rest);
                Dirty = true;
                return ($"Flag set: {rest}", []);
            case "unflag":
                Dirty |= State.Flags.Remove(rest);
                return ($"Flag cleared: {rest}", []);
            case "drops":
                return (string.Join('\n', State.Drops.Select((d, i) =>
                    $"{i}{(d.Intercepted ? "*" : d.Original is null ? " " : "~")} day {d.Day} {d.Area} from {d.From}: {d.Text}{(d.Original is null ? "" : $"  [really: {d.Original}]")}")), []);
            case "release":
            {
                if (!int.TryParse(Arg(0), out var i) || i < 0 || i >= State.Drops.Count) return ("No such drop.", []);
                var d = State.Drops[i];
                d.Intercepted = false;
                Dirty = true;
                var outgoing = State.Groups.Values
                    .Where(g => _online.Contains(g.Player) && g.Area == d.Area && g.Player != d.From)
                    .Select(g => new Outgoing(g.Player, new Drops(d.Area, [new DeadDropView(d.From, d.Text, d.Day)])))
                    .ToList();
                return ("Released.", outgoing);
            }
            case "day":
                return ($"Day {World.Day + 1}.", AdvanceDay("A day passes in Tristinwold."));
            case "deviants":
                return (string.Join('\n', World.Living.OrderByDescending(n => n.Rank)
                    .Select(n => $"{n.Rank,-8} {n.FullName} ({n.Species}, Lv {n.Level}, power {n.Power}) home {Or(n.HomeArea, "?")}")), []);
            case "chat" or "mute" or "unmute":
                return ChatCommand(parts[0].ToLowerInvariant(), rest)!.Value;
            default:
                return ($"Unknown command. Try: help", []);
        }
    }

    // ---- Helpers -----------------------------------------------------------------------------

    Contract? Find(string id) => State.Contracts.FirstOrDefault(c => c.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    List<PublicContract> PublicBoard() => State.Contracts.Select(c => c.ToPublic()).ToList();

    Roster RosterMessage() => new(State.Groups.Values.Select(g => g.ToView(_online.Contains(g.Player))).ToList());

    static Outgoing Error(string player, string text) => new(player, new Notice(NoticeKind.Error, text));

    static string Clip(string s, int max) => s.Trim() is var t && t.Length > max ? t[..max] : s.Trim();

    static string Or(string? s, string fallback) => string.IsNullOrEmpty(s) ? fallback : s;
}
