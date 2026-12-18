using Godot;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

/// <summary>
/// Heroes' halls as guilds (see <see cref="PlayerGuilds"/>): at a hall, another hero can join (or ask, if its founder
/// lets people in only by their leave) and leave again; its founder keeps the rolls, lets people in, turns them away or
/// out, and opens or shuts the doors. The journal's Guild page says who's in it, who's on, who's asking, and has the
/// same buttons, so none of it waits on being at the hall.
/// </summary>
public partial class Main
{
    string Me => _player.Company;

    /// <summary>What a hall's keeper offers a hero about its guild: to join, to leave, and, for its founder, the rolls.</summary>
    IEnumerable<(string, Action)> GuildTalk(Person person, Hall h)
    {
        if (!PlayerGuilds.IsGuild(h) || _client is null) yield break; // a guild needs other heroes: on a server
        if (h.Owner == Me)
        {
            yield return ($"The guild's rolls ({h.Guild.Count} on them{(h.Asking.Count > 0 ? $", {h.Asking.Count} asking" : "")})", () => GuildRolls(person, h));
            yield break;
        }
        if (PlayerGuilds.OnRolls(h, Me)) yield return ($"Leave {h.Name}", () => LeaveGuild(h, person));
        else if (h.Asking.Contains(Me, StringComparer.OrdinalIgnoreCase)) yield return ("Take back my asking", () => { DoCity(CityAction.GuildOut(h.Key, Me)); Save(); Say(person, "As you like. The door's still there."); });
        else yield return (h.Open ? $"Join {h.Name}" : $"Ask {h.Hero} to let me join {h.Name}", () => JoinGuild(person, h));
    }

    void JoinGuild(Person person, Hall h)
    {
        if (TooGreenToJoin is { } green) { Sound.Ui("error"); Say(person, green); return; }
        if (_city.GuildOf(Me) is { } other)
        {
            Sound.Ui("error");
            Say(person, other.Owner == Me ? $"You've your own {other.Plan.Word.ToLowerInvariant()} to run. A guildmaster's on nobody else's rolls." : $"You're with {other.Name} already. Leave it first: the Guild page of your journal (J) will do it.");
            return;
        }
        if (h.Guild.Count >= PlayerGuilds.MostOnRolls) { Sound.Ui("error"); Say(person, "The rolls are full. Nobody else, not till someone goes."); return; }
        var open = h.Open;
        DoCity(CityAction.GuildJoin(h.Key, Me));
        Save();
        Sound.Ui("coin", -6);
        Say(person, open
            ? $"Your name's on the rolls of {h.Name}. You pay half for what we do here, you lend a hand at the work, there's a chest in the yard that's yours, and the guild's chat is yours: start a line with /g."
            : $"I'll put it to {h.Hero}. You'll hear when they've decided; the Guild page of your journal (J) says how it stands.");
    }

    void LeaveGuild(Hall h, Person? person = null)
    {
        // Their chest there goes with their name on the rolls: what's in it keeps, and is theirs again if they come back.
        var kept = _city.ChestOf(Me, HeroChests.HallPlace(h)) is { Count: > 0 } ? " What's in your chest there keeps till you're on its rolls again." : "";
        DoCity(CityAction.GuildOut(h.Key, Me));
        Save();
        if (person is not null) Say(person, $"Struck off. {h.Name} will get by.{kept}");
        else _hud.Toast($"You've left {h.Name}.{kept}", 7);
    }

    /// <summary>The founder's word on the rolls: who's on them, who's asking, and who may come in.</summary>
    void GuildRolls(Person person, Hall h)
    {
        var options = new List<(string, Action)>();
        foreach (var who in h.Asking.ToList())
        {
            options.Add(($"Let {who} in", () => { DoCity(CityAction.GuildAdmit(h.Key, who)); Save(); GuildRolls(person, h); }));
            options.Add(($"Turn {who} away", () => { DoCity(CityAction.GuildOut(h.Key, who)); Save(); GuildRolls(person, h); }));
        }
        foreach (var who in h.Guild.ToList())
            options.Add(($"Strike {who} off the rolls", () => { DoCity(CityAction.GuildOut(h.Key, who)); Save(); GuildRolls(person, h); }));
        options.Add((h.Open ? "From now on, only those I let in" : "Let anyone join who asks", () => { DoCity(CityAction.GuildDoors(h.Key, !h.Open)); Save(); GuildRolls(person, h); }));
        options.Add(("Back", () => Talk(person)));
        _hud.Talk($"{h.Name}'s rolls", RollsSaid(h), [.. options]);
    }

    string RollsSaid(Hall h) =>
        (h.Guild.Count == 0 ? "Nobody's on the rolls but you. Heroes who come by can join." : $"On the rolls: {string.Join(", ", h.Guild.Select(OnOrNot))}.")
        + (h.Asking.Count > 0 ? $" Asking to join: {string.Join(", ", h.Asking)}." : "")
        + (h.Open ? " Anyone may join who asks." : " Nobody joins but those you let in.");

    string OnOrNot(string who) => _onlineNow.Contains(who) ? $"{who} (on)" : who;

    /// <summary>The journal's Guild page: the guild you're in, or how to find one.</summary>
    (string Text, IReadOnlyList<(string Label, Action Act)> Buttons) GuildPage()
    {
        var buttons = new List<(string, Action)>();
        if (_client is null)
            return ("Guilds are for playing with others: on a server, any hero's hall (a monastery, a spire, a thieves' guild, any of them but a colony) is a guild other heroes can join, with a chat of its own.", buttons);
        if (_city.GuildOf(Me) is not { } h)
        {
            var lines = new List<string> { "You're not in a guild. Any hero's hall but a colony is a guild: talk to whoever keeps it to join, or found one of your own. On the rolls, you pay half for what it does for heroes, lend a hand at its work, and talk on its guild chat (/g)." };
            if (_city.AskingAt(Me) is { } asked)
            {
                lines.Add($"You've asked to join {asked.Name}; {asked.Hero} hasn't said yet.");
                buttons.Add(("Take back my asking", () => { DoCity(CityAction.GuildOut(asked.Key, Me)); Save(); }));
            }
            var halls = _city.Halls.Values.Where(PlayerGuilds.IsGuild).OrderBy(g => g.Name).ToList();
            if (halls.Count > 0)
            {
                var pos = _player.GlobalPosition;
                lines.Add("Guilds on this server:");
                lines.AddRange(halls.Select(g => $"  {g.Name}, {g.Plan.Word.ToLowerInvariant()} of {g.Hero}: {g.Guild.Count + 1} in it, {(g.Open ? "anyone may join" : "by its founder's leave")}, {Direction(pos, (g.X, g.Z))}."));
            }
            return (string.Join("\n", lines), buttons);
        }
        var mine = h.Owner == Me;
        var text = new List<string>
        {
            $"{h.Name}, {h.Plan.Word.ToLowerInvariant()} of {h.Hero}{(mine ? " (yours)" : "")}, {Direction(_player.GlobalPosition, (h.X, h.Z))}.",
            $"Its guildmaster: {OnOrNot(h.Owner)}. On the rolls: {(h.Guild.Count == 0 ? "nobody yet" : string.Join(", ", h.Guild.Select(OnOrNot)))}.",
            $"{h.Members} {(h.Members == 1 ? h.Plan.Member : h.Plan.Members)} work there, {h.Till} crowns in its till. {(h.Open ? "Anyone may join who asks." : "Nobody joins but those its founder lets in.")}",
        };
        if (mine && h.Asking.Count > 0) text.Add($"Asking to join: {string.Join(", ", h.Asking)}.");
        text.Add("Its chat is below: type there, or start a line with /g anywhere.");
        if (mine)
        {
            foreach (var who in h.Asking.ToList())
            {
                buttons.Add(($"Let {who} in", () => { DoCity(CityAction.GuildAdmit(h.Key, who)); Save(); }));
                buttons.Add(($"Turn {who} away", () => { DoCity(CityAction.GuildOut(h.Key, who)); Save(); }));
            }
            foreach (var who in h.Guild.ToList()) buttons.Add(($"Strike {who} off the rolls", () => { DoCity(CityAction.GuildOut(h.Key, who)); Save(); }));
            buttons.Add((h.Open ? "From now on, only those I let in" : "Let anyone join who asks", () => { DoCity(CityAction.GuildDoors(h.Key, !h.Open)); Save(); }));
        }
        else buttons.Add(($"Leave {h.Name}", () => LeaveGuild(h)));
        return (string.Join("\n", text), buttons);
    }

    void ShowGuildPage() { var (text, buttons) = GuildPage(); _hud.ShowGuild(text, buttons); }

    public void ShowGuildForTest() => ShowGuildPage();
}
