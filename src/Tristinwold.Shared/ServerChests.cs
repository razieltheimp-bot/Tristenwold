using Tristinwold.Gameplay;

namespace Tristinwold.Shared;

/// <summary>
/// Breaking into another hero's chest (see <see cref="HeroChests"/>). The server has every chest as it stands, so it,
/// not the game that asks, works out what the haul is: a copy of what's in the chest, gear as its worth in crowns.
/// Nothing leaves the chest. The same hero gets nothing more from the same owner's chests within the hour, and the
/// owner is told who it was, now if they're on, or when they're next back.
/// </summary>
public sealed partial class ServerCore
{
    /// <summary>When each hero last broke into each owner's chests ("looter|owner"). Like a fall between heroes, once an hour.</summary>
    readonly Dictionary<string, DateTime> _chestsBroken = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The most word kept for one player while they're away.</summary>
    const int MostMail = 20;

    IReadOnlyList<Outgoing> BreakChest(string player, CityAction a)
    {
        if (a.Contract is not { Length: > 0 and <= 60 } owner || !HeroChests.IsPlace(a.Town)) return [];
        var place = a.Town!;
        var chest = City.ChestOf(owner, place);
        var called = HeroChests.Called(owner, place);
        if (!HeroChests.Forced(place)) return [new(player, new Notice(NoticeKind.World, $"{called} is iron-bound and bolted to her deck: it won't be forced. It opens for {owner} and whoever of theirs keeps her, and nobody else."))];
        if (chest is null || chest.Values.Sum() <= 0) return [new(player, new Notice(NoticeKind.World, $"You force {called}, and there's nothing in it worth the trouble."))];
        var now = _clock();
        var pair = $"{player}|{owner}";
        if (_chestsBroken.TryGetValue(pair, out var last) && now - last < SpoilsEvery)
        {
            var wait = (int)Math.Ceiling((SpoilsEvery - (now - last)).TotalMinutes);
            return [new(player, new Notice(NoticeKind.World, $"You've been at {owner}'s things too lately: there's nothing more to be had from them for {wait} minute{(wait == 1 ? "" : "s")}."))];
        }
        _chestsBroken[pair] = now;
        var haul = HeroChests.Copy(chest);
        static int Fair(int n) => Math.Clamp(n, 0, MostSpoil);
        var items = haul.Items.Take(500).Select(i => new SpoilItem(i.Id, Fair(i.N))).ToList();
        var told = $"{player} broke into your {HeroChests.Name(place)}{Where(place)}. Nothing's gone from it, but they've made off with the like of everything in it.";
        var outgoing = new List<Outgoing> { new(player, new HeroSpoils(HeroChests.SpoilsFrom(owner, place), items, 0, Fair(haul.GearCrowns), 0)) };
        var online = _online.FirstOrDefault(o => o.Equals(owner, StringComparison.OrdinalIgnoreCase));
        if (online is not null) outgoing.Add(new(online, new Notice(NoticeKind.World, told)));
        else
        {
            var mail = State.Mail.TryGetValue(owner, out var m) ? m : State.Mail[owner] = [];
            mail.Add(told);
            if (mail.Count > MostMail) mail.RemoveRange(0, mail.Count - MostMail);
            Dirty = true;
        }
        return outgoing;
    }

    static string Where(string place) => place switch
    {
        HeroChests.Home => " at home",
        HeroChests.Ship => " aboard your ship",
        HeroChests.Wagon => " on your wagon",
        _ => " in your colony",
    };

    /// <summary>What happened to a player's chests while they were away, told them now they're back.</summary>
    IEnumerable<Outgoing> MailFor(string player)
    {
        if (!State.Mail.Remove(player, out var mail)) return [];
        Dirty = true;
        return mail.Select(m => new Outgoing(player, new Notice(NoticeKind.World, m)));
    }
}
