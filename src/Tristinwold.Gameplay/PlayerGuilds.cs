namespace Tristinwold.Gameplay;

/// <summary>
/// Heroes' halls as guilds other heroes join: a monastery, a spire, a thieves' guild, any hall but a colony (a colony has
/// its council). Its founder is its guildmaster; anyone else may walk in and join, or ask, if the founder lets people
/// in only by their leave. A hero is in one guild at a time: the one they founded, or the one they joined. Those on the
/// rolls talk on its guild chat, pay half for what it does for heroes, and lend a hand at its work.
/// </summary>
public static class PlayerGuilds
{
    /// <summary>How many heroes a guild's rolls hold, its founder apart.</summary>
    public const int MostOnRolls = 24;

    /// <summary>Whether a hall can be a guild: every one but a colony.</summary>
    public static bool IsGuild(Hall h) => h.Kind != HallKind.Colony;

    /// <summary>Whether a hero's on a hall's rolls (its founder apart).</summary>
    public static bool OnRolls(Hall h, string who) => h.Guild.Contains(who, StringComparer.OrdinalIgnoreCase);

    /// <summary>What a hero pays for a hall's service: nothing if it's theirs, half if they're on its rolls.</summary>
    public static int PriceFor(Hall h, string who, int price) =>
        h.Owner.Equals(who, StringComparison.OrdinalIgnoreCase) ? 0 : OnRolls(h, who) ? price / 2 : price;

    /// <summary>Everyone in a guild, its founder first.</summary>
    public static IEnumerable<string> Everyone(Hall h) => h.Guild.Prepend(h.Owner);
}

public sealed partial class CityEconomy
{
    /// <summary>The guild a hero is in: the hall they founded (not a colony), or the one whose rolls they're on.</summary>
    public Hall? GuildOf(string who) =>
        Halls.Values.Where(PlayerGuilds.IsGuild).OrderBy(h => h.Founded).ThenBy(h => Math.Max(1, h.Number)).FirstOrDefault(h => h.Owner.Equals(who, StringComparison.OrdinalIgnoreCase))
        ?? Halls.Values.Where(PlayerGuilds.IsGuild).FirstOrDefault(h => PlayerGuilds.OnRolls(h, who));

    /// <summary>
    /// The hall a hero's guild talks under: its founder's first. A founder with several halls leads one guild across all
    /// of them, so whoever's on the rolls of any of them is heard by the rest.
    /// </summary>
    public Hall? GuildSeat(string who) => GuildOf(who) is { } h ? GuildOf(h.Owner) ?? h : null;

    /// <summary>Everyone in the guild that talks under a hall: its founder, then the rolls of every hall of theirs.</summary>
    public IEnumerable<string> GuildFolk(Hall seat) =>
        Halls.Values.Where(h => PlayerGuilds.IsGuild(h) && h.Owner.Equals(seat.Owner, StringComparison.OrdinalIgnoreCase)).OrderBy(h => h.Founded).ThenBy(h => Math.Max(1, h.Number))
            .SelectMany(h => h.Guild).Prepend(seat.Owner).Distinct(StringComparer.OrdinalIgnoreCase);

    /// <summary>The guild a hero has asked to join and waits on, if any.</summary>
    public Hall? AskingAt(string who) => Halls.Values.Where(PlayerGuilds.IsGuild).FirstOrDefault(h => h.Asking.Contains(who, StringComparer.OrdinalIgnoreCase));

    /// <summary>A hero off every guild's rolls and requests (but one hall's, if it's given).</summary>
    void LeaveGuilds(string who, string? but = null)
    {
        foreach (var (key, h) in Halls)
        {
            if (key == but) continue;
            h.Guild.RemoveAll(g => g.Equals(who, StringComparison.OrdinalIgnoreCase));
            h.Asking.RemoveAll(g => g.Equals(who, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// Whether a player may do this to a guild: join, ask or leave for themselves; let in, turn away or out, and open or
    /// shut the doors only as its founder. (The server checks every guild action against who sent it.)
    /// </summary>
    public bool GuildActionAllowed(string player, CityAction a)
    {
        if (a.Contract is not { } key || !Halls.TryGetValue(key, out var h)) return false;
        var founder = h.Owner.Equals(player, StringComparison.OrdinalIgnoreCase);
        var self = a.Item?.Trim().Equals(player, StringComparison.OrdinalIgnoreCase) == true;
        return a.Kind switch
        {
            "guild_join" => self,
            "guild_out" => self || founder,
            "guild_admit" or "guild_doors" => founder,
            _ => false,
        };
    }

    bool GuildAct(CityAction a)
    {
        if (a.Contract is not { } key || !Halls.TryGetValue(key, out var h) || !PlayerGuilds.IsGuild(h)) return false;
        var who = a.Item?.Trim() ?? "";
        switch (a.Kind)
        {
            case "guild_join" when who.Length is > 0 and <= 60 && !who.Equals(h.Owner, StringComparison.OrdinalIgnoreCase):
                if (PlayerGuilds.OnRolls(h, who) || GuildOf(who) is not null) return false; // one guild at a time: leave the other first
                if (h.Guild.Count >= PlayerGuilds.MostOnRolls) return false;
                LeaveGuilds(who); // asking anywhere else is over
                if (h.Open)
                {
                    h.Guild.Add(who);
                    News.Add($"{who} has joined {h.Name}.");
                }
                else h.Asking.Add(who);
                return true;
            case "guild_admit" when h.Asking.Contains(who, StringComparer.OrdinalIgnoreCase):
                h.Asking.RemoveAll(g => g.Equals(who, StringComparison.OrdinalIgnoreCase));
                if (GuildOf(who) is not null || h.Guild.Count >= PlayerGuilds.MostOnRolls) return true; // they're in a guild already, or there's no room
                h.Guild.Add(who);
                News.Add($"{h.Hero} has let {who} into {h.Name}.");
                return true;
            case "guild_out":
                return h.Guild.RemoveAll(g => g.Equals(who, StringComparison.OrdinalIgnoreCase)) + h.Asking.RemoveAll(g => g.Equals(who, StringComparison.OrdinalIgnoreCase)) > 0;
            case "guild_doors":
                h.Open = a.N == 1;
                return true;
        }
        return false;
    }
}
