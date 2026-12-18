using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Shared;

namespace Tristinwold.Game;

/// <summary>
/// The hero's own shrines on the shared world, and the faith they follow, kept (see <see cref="ShrineBook"/>) the way
/// their halls and colonies are (see HallKeeping): the city is the server's, and whatever it sends replaces ours, so a
/// shrine raised a moment before the server's next word, one that never got to it (a dropped link), or one it lost (a
/// restart from an older save) would simply vanish, and the crowns it cost with it. Each time the server's city comes
/// in, anything of the hero's it's missing is held up here and sent again; what the server won't take at all is paid
/// back. And the things a hero can join at any place another hero controls: their faith or cult, and their guild.
/// </summary>
public partial class Main
{
    /// <summary>When each shrine last went to the server (by where it stands), and when the hero last joined a faith.</summary>
    readonly Dictionary<string, double> _shrineSentAt = [];
    double _faithJoinedAt = double.MinValue;
    /// <summary>Whether the server puts a lost shrine back as it stood (see <see cref="Wire.FaithKeepFeature"/>); an older one has it raised again.</summary>
    bool _serverFaithKeep;
    /// <summary>The numbers shrines held up from the hero's own record go by, till the server's word gives them theirs: nothing done at one would reach the server.</summary>
    const int HeldShrine = 1_000_000;

    static string ShrineSpot(double x, double z) => $"{x:0.0}|{z:0.0}";

    bool ShrineOnItsWay(Shrine s) =>
        _shrineSentAt.TryGetValue(ShrineSpot(s.X, s.Z), out var at) && _clock - at < HallWait
        || _unshared.Any(a => a.Kind is "faith_found" or "faith_restore" && ShrineSpot(a.X, a.Z) == ShrineSpot(s.X, s.Z));

    /// <summary>One of the hero's shrines the server's city hasn't got, stood back up in ours from the hero's own record.</summary>
    void HoldShrineUp(Shrine s)
    {
        var held = ShrineBook.Copy(s);
        held.Id = HeldShrine + _city.Shrines.Count(o => o.Id >= HeldShrine);
        _city.Shrines.Add(held);
        _city.Faithful.TryAdd(s.Owner, CityEconomy.FaithKey(held));
    }

    /// <summary>With the server's city just in: the hero's own shrines looked for in it, and anything missing held up and sent again, or paid back; and their faith kept.</summary>
    void KeepOwnShrines()
    {
        var me = _player.Company;
        var book = _pursuits.Shrines;
        var changed = false;
        foreach (var (own, fate) in book.Check(_city, me, ShrineOnItsWay))
        {
            var s = own.Shrine;
            switch (fate)
            {
                case ShrineFate.Waiting: // the server's word was older than the raising: it stays up meanwhile
                    HoldShrineUp(s);
                    break;
                case ShrineFate.Refound or ShrineFate.Restore:
                    HoldShrineUp(s);
                    SendCity(fate == ShrineFate.Restore && _serverFaithKeep ? CityAction.FaithRestore(ShrineBook.Copy(s)) : CityAction.FaithFound(s.Owner, s.Hero, s.Faith, s.To, s.Cult, s.X, s.Z));
                    if (fate == ShrineFate.Restore && own.Tries == 1) _hud.Log($"Your shrine to {s.Faith} had gone from the shared world. It's being put back up as you left it.");
                    break;
                case ShrineFate.Refused:
                    _player.Crowns += own.Paid;
                    var said = $"Your shrine to {s.Faith} never took with the rest of the world: the server wouldn't have it there.{(own.Paid > 0 ? $" The {own.Paid} crowns it cost are back in your purse." : "")}";
                    _hud.Toast(said, 12);
                    _hud.Log(said);
                    changed = true;
                    break;
                case ShrineFate.Gone:
                    _hud.Log($"Your shrine to {s.Faith} is gone from the shared world, and it won't go back up where it stood.");
                    changed = true;
                    break;
            }
        }
        var joining = _clock - _faithJoinedAt < HallWait || _unshared.Any(a => a.Kind == "faith_join" && a.Item == me);
        var followed = book.Follows;
        switch (book.CheckFollowing(_city, me, joining))
        {
            case ShrineBook.Following.Rejoin when followed is not null && _city.ShrinesOf(followed).FirstOrDefault(s => s.Id < HeldShrine) is { } at:
                SendCity(CityAction.FaithJoin(at.Id, me)); // the server's lost our name from its faithful: said again
                _faithJoinedAt = _clock;
                break;
            case ShrineBook.Following.Forgotten when followed is not null:
                _hud.Log($"{Faiths.NameOf(followed)} is gone from the shared world: you follow nothing now.");
                changed = true;
                break;
        }
        if (changed)
        {
            TendShrines();
            Save();
        }
    }

    /// <summary>Why nobody will take the hero in yet, if they won't: a faith, a cult and another hero's guild all want someone who's made a name.</summary>
    string? TooGreenToJoin => _player.Hero.Level < Faiths.JoinLevel ? $"Nobody takes in a beginner. Make a name first (level {Faiths.JoinLevel}; you're level {_player.Hero.Level})." : null;

    /// <summary>The hero put down as one of a faith, at any of its shrines or anywhere its founder holds.</summary>
    bool JoinFaith(Shrine s)
    {
        var me = _player.Company;
        if (TooGreenToJoin is { } green) { Sound.Ui("error"); _hud.Toast(green, 6); return false; }
        if (_city.Shrines.Any(o => o.Owner.Equals(me, StringComparison.OrdinalIgnoreCase) && CityEconomy.FaithKey(o) != CityEconomy.FaithKey(s))) { Sound.Ui("error"); _hud.Toast("You've a faith of your own to keep.", 5); return false; }
        DoCity(CityAction.FaithJoin(s.Id, me));
        if (!_city.Follows(me, s)) { Sound.Ui("error"); return false; }
        (_pursuits.Shrines.Follows, _pursuits.Shrines.FollowTries, _faithJoinedAt) = (CityEconomy.FaithKey(s), 0, _clock);
        Sound.Ui("quest", -6);
        _hud.Toast($"You kneel, and get up one of {s.Faith}. Its blessing's yours at any of its shrines, once a day.", 7);
        Save();
        return true;
    }

    /// <summary>The hero put on a guild's rolls (or down as asking) from anywhere its founder holds, with no keeper to say so.</summary>
    void JoinGuildFromAfar(Hall h, Action back)
    {
        if (TooGreenToJoin is { } green) { Sound.Ui("error"); _hud.Toast(green, 6); return; }
        if (_city.GuildOf(Me) is not null || h.Guild.Count >= PlayerGuilds.MostOnRolls) { Sound.Ui("error"); _hud.Toast(h.Guild.Count >= PlayerGuilds.MostOnRolls ? $"The rolls of {h.Name} are full." : "You're in a guild already. Leave it first: the Guild page of your journal (J) will do it.", 6); return; }
        var open = h.Open;
        DoCity(CityAction.GuildJoin(h.Key, Me));
        Save();
        Sound.Ui("coin", -6);
        _hud.Toast(open ? $"Your name's on the rolls of {h.Name}. You pay half for what it does for heroes, there's a chest in its yard that's yours, and its chat is yours: start a line with /g."
            : $"Word goes to {h.Hero}. You'll hear when they've decided; the Guild page of your journal (J) says how it stands.", 9);
        back();
    }

    /// <summary>
    /// What a hero can join at any place another hero controls (a shrine, a hall, a colony, a house, a shop, a wagon, a
    /// ship): that hero's faith or cult, and their guild. <paramref name="faith"/> and <paramref name="guild"/> leave
    /// out whichever the place offers already.
    /// </summary>
    IEnumerable<(string, Action)> TheirsToJoin(string owner, Action back, bool faith = true, bool guild = true)
    {
        if (_client is null || owner.Length == 0 || owner.Equals(Me, StringComparison.OrdinalIgnoreCase)) yield break;
        if (faith && FaithsKept && _city.FaithFoundedBy(owner) is { Id: < HeldShrine } s && !_city.Follows(Me, s)
            && !_city.Shrines.Any(o => o.Owner.Equals(Me, StringComparison.OrdinalIgnoreCase)))
        {
            var other = _city.Faithful.TryGetValue(Me, out var key) ? Faiths.NameOf(key) : null;
            yield return (other is null ? $"Join {s.Faith}, {s.Hero}'s {Faiths.What(s)}" : $"Leave {other}, and join {s.Faith}, {s.Hero}'s {Faiths.What(s)}", () => { if (JoinFaith(s)) back(); });
        }
        if (guild && _city.GuildOf(owner) is { } h && h.Owner.Equals(owner, StringComparison.OrdinalIgnoreCase) && _city.GuildOf(Me) is null
            && !h.Asking.Contains(Me, StringComparer.OrdinalIgnoreCase))
            yield return (h.Open ? $"Join {h.Name}, {h.Hero}'s guild" : $"Ask {h.Hero} to let me join {h.Name}, their guild", () => JoinGuildFromAfar(h, back));
    }

    /// <summary>The faiths of the land, the most looked-to first: every religion, and a cult only to its own.</summary>
    void FaithsOfTheLand(Action back)
    {
        var me = _player.Company;
        var mine = _city.Faithful.GetValueOrDefault(me);
        var lines = _city.Shrines.GroupBy(CityEconomy.FaithKey).Where(g => !g.First().Cult || g.Key == mine).OrderByDescending(g => _city.InfluenceOf(g.Key)).ThenBy(g => g.First().Faith).Take(12).Select(g =>
        {
            var (s, god) = (g.First(), _city.Deified(g.Key));
            return $"{s.Faith}{(s.Cult ? " (a cult)" : "")}, founded by {s.Hero}{(god ? ", a god among the living" : "")}: {Faiths.Standing(_city.InfluenceOf(g.Key), god)}, influence {_city.InfluenceOf(g.Key)} ({_city.FlockOf(g.Key)} of the country people, {_city.HeroesOf(g.Key)} heroes, {g.Count()} shrine{(g.Count() == 1 ? "" : "s")}).{(g.Key == mine ? " Yours." : "")}";
        }).ToList();
        _hud.Talk("The faiths of the land",
            (lines.Count == 0 ? "Nobody's raised a shrine to anything, that anyone will admit to." : string.Join("\n", lines))
            + $"\n\nA faith's influence is its country people, {Faiths.HeroSway} more for every hero who follows it, and {Faiths.ShrineSway} for every shrine. The more it has, the stronger its blessing. A founder with {Faiths.GodFlock} of the country people and {Faiths.GodHeroes} heroes on their knees to them is a god.",
            ("Back", back));
    }

    public ShrineBook OwnShrinesForTest => _pursuits.Shrines;
    /// <summary>For the self-test: as if every shrine had gone to the server long ago; and whether the server knows how to put one back.</summary>
    public void OverdueShrinesForTest() { foreach (var key in _shrineSentAt.Keys.ToList()) _shrineSentAt[key] = double.MinValue; _faithJoinedAt = double.MinValue; }
    public void ServerFaithKeepForTest(bool knows) => _serverFaithKeep = knows;
    public IReadOnlyList<string> TheirsToJoinForTest(string owner) => [.. TheirsToJoin(owner, () => { }).Select(o => o.Item1)];
    public void JoinTheirsForTest(string owner, string starts) => TheirsToJoin(owner, () => { }).FirstOrDefault(o => o.Item1.StartsWith(starts)).Item2?.Invoke();
}
