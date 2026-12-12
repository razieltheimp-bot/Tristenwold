using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The top of the legion's ladder, and its reach into the land above (see <see cref="Hells"/>).
///
/// A captain of the Regent's legions has a platoon of demons of their own: six of them, formed up behind the hero in
/// the Hells when they call for it, at full strength again on every level, and theirs to take into a muster in place
/// of the legion's blades.
///
/// And anyone who carries the brand can ask Muster-Captain Vhorr to be sent up with the raids on the land above (see
/// <see cref="DemonRaids"/>): the one that's up, or every one that goes. Where the raid breaks the surface, its demons
/// know the brand; the town's militia comes out to hold the mine, and when the last of it is down the town is the
/// raid's. Marching with it, the town burns. A captain has the raid to lead: its demons follow them, their platoon
/// comes up with them, and what's done with the town is theirs to say (burn it, bleed it of a tithe and leave it
/// standing, or march the raid home). Tristinwold hears who marched, as it hears who rides with the clans.
/// </summary>
public partial class Main
{
    const string Militia = "militia";
    readonly List<Enemy> _hellPlatoon = [];
    readonly List<Enemy> _raidMilitia = [];
    bool _platoonRaised, _legionRaid;

    static readonly string[] PlatoonKinds = ["demon_grunt", "hellhound", "demon_grunt", "dire_imp", "hellhound", "imp"];

    // ---- the platoon ----

    /// <summary>A captain's platoon, formed up round a spot: at the hero's back from then on, and fighting what they fight.</summary>
    void RaisePlatoon(Vector3 about, double danger, string faction, bool surface)
    {
        DismissPlatoon();
        for (var i = 0; i < Hells.PlatoonSize; i++)
        {
            var kind = PlatoonKinds[i % PlatoonKinds.Length];
            var a = i * Mathf.Tau / Hells.PlatoonSize;
            var spot = about + new Vector3(Mathf.Cos(a) * 3.5f, 0, Mathf.Sin(a) * 3.5f);
            spot.Y = surface ? City.FloorAt(spot) + 0.5f : about.Y + 0.4f;
            var e = Enemy.Create(Bestiary.Get(kind), spot, danger, look: kind == "demon_grunt" ? kind : null);
            (e.Leader, e.Faction, e.Roam) = (_player, faction, 10);
            e.Stats.Name = $"Platoon {e.Kind.Name.ToLowerInvariant()}";
            AddEnemy(e);
            e.RefreshPlate();
            _hellPlatoon.Add(e);
        }
    }

    /// <summary>The platoon stood down: back to the line.</summary>
    void DismissPlatoon()
    {
        foreach (var e in _hellPlatoon.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead)) e.QueueFree();
        _hellPlatoon.Clear();
    }

    bool PlatoonUp => _hellPlatoon.Any(e => IsInstanceValid(e) && e.State != EnemyState.Dead);

    void PlatoonOrder(bool @out)
    {
        var book = _standing.Hells;
        _hud.EndTalk();
        Hells.Platoon(book, @out);
        if (@out) _platoonRaised = false; // (they fall in at the next moment: see TendHellStanding)
        else DismissPlatoon();
        Sound.Ui("equip", -6);
        _hud.Toast(@out ? "Your platoon falls in behind you: six of the legion's own." : "Your platoon goes back to the line. It's there when you call.", 6);
        Save();
    }

    // ---- what Vhorr has for the sworn ----

    /// <summary>What the muster-captain can be asked by one who carries the brand, past the musters: a captain's platoon, and the raids on the land above.</summary>
    IEnumerable<(string, Action)> LegionWays(HellsBook book)
    {
        if (Hells.Captain(book))
            yield return book.PlatoonOut
                ? ("Stand my platoon down.", () => PlatoonOrder(false))
                : ("Form up my platoon.", () => PlatoonOrder(true));
        var captain = Hells.Captain(book);
        if (_city.Demons is not { } r)
        {
            if (book.Raid.Length > 0 && book.Raid != Hells.EveryRaid) Hells.RaidOver(book);
            yield return ("What of the land above?", () => _hud.Talk(CaptainName, "\"Nothing's up just now. The raids go up the mines every few days: through the dwarves' city in the Trenches first, then out of the mine and at the nearest town."
                + (captain ? " When the next goes, it's yours to lead, captain." : " When one's up, ask me, and you'll go with it. Make captain, and you'd lead it.") + "\"", [.. StandingOrders(book), ("Back.", CaptainTalk)]));
            yield break;
        }
        if (book.Raid.Length > 0 && book.Raid != Hells.EveryRaid && book.Raid != r.Id) Hells.RaidOver(book); // (the one they were sent on is over)
        if (Hells.OnRaid(book, r.Id))
        {
            yield return (captain ? "Where's my raid?" : "Where's the raid?", () => _hud.Talk(CaptainName, $"\"{WhereRaid(r)}{(captain ? $" Your orders stand: {OrderSaid(book.RaidOrder, r.TownName)}." : "")}\"", ("Back.", CaptainTalk)));
            if (captain)
            {
                yield return ($"Change my orders for {r.TownName}.", () => RaidOrders(r, Hells.EveryRaid == book.Raid));
                yield return ("Call the raid off. March them home.", () => _hud.Talk(CaptainName, $"\"A captain can. The Regent's legions don't forgive one who does: you'd be thought the worse of in all nine. And {r.TownName} would stand.\"", ("March them home.", () => CallRaidOff(r)), ("No.", CaptainTalk)));
            }
            yield return ("Take me off the raids.", () => { Hells.RaidOver(book); Save(); _hud.Talk(CaptainName, "\"Then stay down here, where it's warm.\"", ("Back.", CaptainTalk)); });
            yield break;
        }
        if (captain)
            yield return ($"Give me the raid on {r.TownName}.", () => RaidOrders(r, every: false));
        else
            yield return ($"Send me up with the raid on {r.TownName}.", () => JoinLegionRaid(r, RaidEnd.Burned, every: false));
        foreach (var o in StandingOrders(book)) yield return o;
    }

    IEnumerable<(string, Action)> StandingOrders(HellsBook book)
    {
        if (book.Raid == Hells.EveryRaid)
            yield return ("Take me off the raids. (end standing orders)", () => { Hells.RaidOver(book); Save(); _hud.Talk(CaptainName, "\"Struck from the raid rolls. Ask when you want back on.\"", ("Back.", CaptainTalk)); });
        else
            yield return (Hells.Captain(book) ? "Give me every raid that goes up. (standing orders)" : "Send me with every raid that goes up. (standing orders)", () =>
            {
                if (Hells.Captain(book) && _city.Demons is { } r) { RaidOrders(r, every: true); return; }
                JoinLegionRaid(_city.Demons, Hells.Captain(book) ? book.RaidOrder : RaidEnd.Burned, every: true);
            });
    }

    static string OrderSaid(RaidEnd order, string town) => order == RaidEnd.Tithed ? $"a tithe out of {town}, and it's left standing" : $"{town} burns";

    string WhereRaid(DemonRaid r) => r.Surfaced
        ? $"They're out of {r.MineName} and making for {r.TownName}. Get up there, to the mouth of the mine. They'll know the brand, and the militia of {r.TownName} will be out to hold it."
        : $"They're in {r.City}, the dwarves' city under {r.MineName}, and they'll break the surface there within the day. Be at the mouth of the mine when they do.";

    /// <summary>A captain says what's done with the town before they go.</summary>
    void RaidOrders(DemonRaid r, bool every) =>
        _hud.Talk(CaptainName, $"\"It's yours, captain. Its demons will follow you, and your platoon goes up with you if it's formed. What's to be done with {r.TownName} when its militia's down?\"",
            ("Burn it.", () => JoinLegionRaid(r, RaidEnd.Burned, every)),
            ("Take a tithe, and leave it standing.", () => JoinLegionRaid(r, RaidEnd.Tithed, every)),
            ("Not now.", CaptainTalk));

    void JoinLegionRaid(DemonRaid? r, RaidEnd order, bool every)
    {
        var book = _standing.Hells;
        if (!Hells.JoinRaid(book, every ? Hells.EveryRaid : r?.Id ?? "", order)) { _hud.EndTalk(); return; }
        Sound.Ui("quest", -4);
        Save();
        var orders = Hells.Captain(book) ? $" Your orders: {(r is null ? (order == RaidEnd.Tithed ? "a tithe, and the town left standing" : "the town burns") : OrderSaid(book.RaidOrder, r.TownName))}." : "";
        _hud.Talk(CaptainName, r is null
            ? $"\"Standing orders, then. When the next raid goes up, you're {(Hells.Captain(book) ? "at its head" : "with it")}.{orders} Listen for word of it.\""
            : $"\"{(every ? "Standing orders, then: this one and every one after. " : "")}{WhereRaid(r)}{orders}\"", ("Go.", _hud.EndTalk));
        if (r is not null) _hud.Log($"Sent up with the legion's raid out of {r.MineName}, on {r.TownName}.");
    }

    /// <summary>A captain marches the raid home: the town stands, and the Hells think the worse of them for it.</summary>
    void CallRaidOff(DemonRaid r)
    {
        var book = _standing.Hells;
        _hud.EndTalk();
        if (!Hells.Captain(book) || !Hells.OnRaid(book, r.Id)) return;
        Hells.RaidDone(book, RaidEnd.CalledOff);
        DoCity(CityAction.RaidEnded(r.Id, _player.Company, true));
        ClearRaidBand();
        _hud.Banner("THE RAID IS CALLED OFF", $"On your word the demons under {r.MineName} turn round and go back down. {r.TownName} will never know how near it came. The legions know: you're {Hells.Standing(book)}.", 9);
        _hud.Log($"Called off the legion's raid on {r.TownName}.");
        Save();
    }

    // ---- the raid, where it breaks the surface ----

    /// <summary>Whether the raid's demons take the hero for one of their own: sent up with it, and still carrying the brand.</summary>
    bool OnLegionRaid(DemonRaid r) => Hells.OnRaid(_standing.Hells, r.Id) && !Hells.Hunted(_standing.Hells);

    /// <summary>The raid's demons under the ground (in the mine, in the dwarves' city) let one of their own by.</summary>
    void RaidKnowsTheBrand(IEnumerable<Enemy> horde)
    {
        if (_city.Demons is not { } r || !OnLegionRaid(r)) return;
        foreach (var e in horde.Where(e => e.Faction == Hell)) e.Peaceable = true;
        _hud.Toast("The raid knows the brand on your hand. Its demons let you by.", 6);
    }

    /// <summary>
    /// The band at the mine mouth is the hero's own side: kin, and after the militia. A captain's follow them, and their
    /// platoon comes up with them. The town's militia comes out to hold the mine.
    /// </summary>
    void MusterLegionRaid(DemonRaid r, Vector3 at, int level)
    {
        var book = _standing.Hells;
        var captain = Hells.Captain(book);
        _legionRaid = true;
        foreach (var e in _raidBand)
        {
            (e.Kin, e.Peaceable, e.Foe) = (true, true, Militia);
            if (captain) e.Leader = _player;
            e.RefreshPlate();
        }
        var platoon = captain && book.PlatoonOut;
        if (platoon) RaisePlatoon(_player.GlobalPosition, Northwood.DangerFor(level), Hell, surface: true);
        // The militia: out from the town's side of the mine, more of them when there's a platoon to meet.
        var town = r.Town == ReputationBook.Capital ? Vector3.Zero : _world.Find(r.Town) is { } s ? new Vector3((float)s.X, 0, (float)s.Z) : at + Vector3.Right * 100;
        var toTown = (town - at) with { Y = 0 };
        var dir = toTown.Length() > 1 ? toTown.Normalized() : Vector3.Right;
        var side = new Vector3(-dir.Z, 0, dir.X);
        var count = platoon ? 12 : 8;
        for (var i = 0; i < count; i++)
        {
            var spot = at + dir * (30 + i / 4 * 3) + side * ((i % 4 - 1.5f) * 3);
            var g = Enemy.Create(Bestiary.Get("watchman"), spot with { Y = City.FloorAt(spot) + 0.5f }, Northwood.DangerFor(i == 0 ? level + 4 : level + 1), look: GuardLook(r.Town));
            (g.Faction, g.Foe, g.Roam) = (Militia, Hell, 24);
            g.Stats.Name = i == 0 ? $"Serjeant of the {r.TownName} militia" : $"Militia of {r.TownName}";
            AddEnemy(g);
            g.RefreshPlate();
            if (i % 4 == 0) g.Provoke(_player); // a few make straight for the one with the brand; the rest take on the raid
            _raidMilitia.Add(g);
        }
        Sound.Ui("quest", -3);
        _hud.Log(captain ? $"At the head of the legion's raid out of {r.MineName}: the militia of {r.TownName} is out to hold the mine." : $"In the line of the legion's raid out of {r.MineName}: the militia of {r.TownName} is out to hold the mine.");
        _hud.Banner(captain ? "YOUR RAID" : "THE LEGION'S RAID", captain
            ? $"The demons out of {r.MineName} see the brand and fall in behind you{(platoon ? ", your platoon with them" : "")}. The militia of {r.TownName} is out to hold the mine. Your orders: {OrderSaid(book.RaidOrder, r.TownName)}."
            : $"The demons out of {r.MineName} see the brand on your hand, and make room in the line. The militia of {r.TownName} is out to hold the mine. Break it, and the town is the raid's.", 10);
    }

    /// <summary>The legion's raid with the hero in it: won when the last of the militia is down.</summary>
    void TendLegionRaid(DemonRaid r)
    {
        if (_raidMilitia.Any(e => IsInstanceValid(e) && e.State != EnemyState.Dead)) return; // (the fallen are cleared away in their own time)
        var book = _standing.Hells;
        if (!Hells.OnRaid(book, r.Id)) { ClearRaidBand(); return; } // (struck off, or taken off it, in the middle of it)
        var how = Hells.Captain(book) ? book.RaidOrder : RaidEnd.Burned;
        var (pay, promoted) = Hells.RaidDone(book, how);
        DoCity(CityAction.RaidEnded(r.Id, _player.Company, how != RaidEnd.Burned));
        var tithe = 0;
        if (how == RaidEnd.Tithed)
        {
            tithe = 400 + 60 * _player.Hero.Level;
            _player.Crowns += tithe;
            if (_trade.Towns.TryGetValue(r.Town, out var m)) { m.Plundered(_city.Day); Report(CityAction.Plundered(m.Id)); }
        }
        _standing.Evil(6, $"marched on {r.TownName} with the legions of the Hells");
        var seen = _standing.Caught(Standing.RaidSeen, Standing.RaidBounty, _lootRng, sure: CaughtSure);
        GainXp(160 + 25 * _player.Hero.Level);
        Sound.Ui("coin", -2);
        var known = seen ? $" Somebody knew your face: {Standing.RaidBounty} more crowns on your head in Tristinwold ({_standing.Bounty} in all)." : " Nobody who saw your face lived to say so.";
        _hud.Banner(how == RaidEnd.Tithed ? "THE TITHE IS TAKEN" : $"{r.TownName.ToUpperInvariant()} BURNS", how == RaidEnd.Tithed
            ? $"The militia's down, and {r.TownName} pays to be left standing: {tithe:N0} crowns to you, {pay:N0} Demi-crowns from the legion. On your word the raid goes back down {r.MineName}.{known}"
            : $"The militia's down, and the raid goes through {r.TownName} like fire. The legion's pay: {pay:N0} Demi-crowns.{known}", 11);
        _hud.Log(how == RaidEnd.Tithed ? $"Led the legion's raid on {r.TownName} and took its tithe: {tithe:N0} crowns, {pay:N0} Demi-crowns." : $"Marched with the legion's raid on {r.TownName}: {pay:N0} Demi-crowns.");
        if (promoted is { } rank)
        {
            _hud.Toast($"Word comes up from Vhorr: you're {Hells.RankTitle(rank)}.", 8);
            _hud.Log($"Raised in the legion: {Hells.RankTitle(rank)}.");
        }
        ClearRaidBand();
        Save();
    }

    /// <summary>The legion's side of a raid band put away with it: the militia's dead lie where they fell, the platoon goes home.</summary>
    void ClearLegionRaid()
    {
        foreach (var e in _raidMilitia.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead)) e.QueueFree();
        _raidMilitia.Clear();
        if (_legionRaid) DismissPlatoon();
        _legionRaid = false;
    }

    // ---- for the self-test ----
    public IReadOnlyList<Enemy> HellPlatoonForTest => _hellPlatoon;
    public IReadOnlyList<Enemy> RaidMilitiaForTest => _raidMilitia;
    public bool LegionRaidForTest => _legionRaid;
    public void TendSurfaceRaidForTest() => TendSurfaceRaid();
    public void CaptainTalkForTest() => CaptainTalk();
}
