using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Every named person's ledger of the hero (see <see cref="ReputationBook"/>): how far they trust them (-100 to 100),
/// the last three things the hero did that stuck with them, and what their town's like now (who rules it, and how
/// people feel about that). It moves their prices (see <see cref="RepBuy"/>), how they greet the hero, and, at the
/// bottom of it, whether they'll deal with them at all. All scripted: asked "What do you make of me?", they say so.
/// </summary>
public partial class Main
{
    IEnumerable<(string, Action)> LedgerTalk(Person person)
    {
        var npc = person.Npc;
        if (npc.HomeId is null || npc.Id.StartsWith(Watch.NpcMark) || npc.Id.StartsWith(Keeping.NpcMark) || _bonds.Any(b => b.Id == npc.Id)) yield break;
        yield return ("What do you make of me?", () => Say(person, LedgerWords(person)));
    }

    /// <summary>What someone says of the hero, from their ledger: trust, what they remember, and how things stand in their town.</summary>
    public string LedgerWords(Person person)
    {
        var npc = person.Npc;
        var regard = RegardOf(person);
        var trust = ReputationBook.Trust(regard);
        var opening = trust switch
        {
            <= -60 => "I know what you are.",
            <= -20 => "Not much, if you want it straight.",
            < 20 => "I don't know you well enough to say.",
            < 60 => "You've been decent to me.",
            _ => "I'd trust you with my door key.",
        };
        var lines = new List<string> { $"{opening} (Trust {trust:+0;-0;0}.)" };
        var memories = Repute.Memory(npc.Id);
        if (memories.Count > 0) lines.Add("I remember: " + string.Join("; ", memories.Select(m => m.Replace("Day ", "day ", StringComparison.Ordinal))) + ".");
        var factor = RepBuy(person);
        if (Math.Abs(factor - 1) >= 0.02) lines.Add(factor < 1 ? $"So you get my goods {(int)Math.Round((1 - factor) * 100)}% under the usual." : $"So you pay {(int)Math.Round((factor - 1) * 100)}% over the usual, and count yourself lucky.");
        if (TownFlags(npc.HomeId!) is { Length: > 0 } flags) lines.Add(flags);
        return string.Join(" ", lines);
    }

    /// <summary>How a town is, as its people would tell it: who rules it, and how they feel about that; and whether the hero sits at its table.</summary>
    string TownFlags(string town)
    {
        var key = ReputationBook.Key(town);
        var called = _city.PlaceCalled(key);
        string mood;
        if (!_city.Councils.TryGetValue(key, out var c)) mood = "";
        else if (c.Warlord is { } lord) mood = $"There's a deviant sitting at our table, {lord.Name}, and everyone's frightened to say so.";
        else if (c.Ruler is { } ruler && c.Colony) mood = ruler.Equals(_player.Company, StringComparison.OrdinalIgnoreCase) ? "It's your colony: we're settled enough." : $"This is {ruler}'s colony. We get by.";
        else if (c.Ruler is { } taker) mood = taker.Equals(_player.Company, StringComparison.OrdinalIgnoreCase)
            ? $"You rule {called} now. People keep their heads down and their voices low when you're about."
            : $"{taker} rules {called} now, since the old council fell. People are fearful, and they don't talk about it.";
        else if (c.Heroes.Contains(_player.Company)) mood = $"You've a seat on the council of {called}. That counts for something here.";
        else if (c.Heroes.Count > 0) mood = $"There are heroes at our council's table now: {string.Join(", ", c.Heroes.Take(3))}. People are hopeful.";
        else mood = c.Standing <= CityEconomy.BadName ? $"{called}'s name is mud with the other towns, and people here know it." : "";
        if (key == CityEconomy.Capital && Gangs.All.Count(g => !_city.GangOut(g.Id)) is var gangs)
            mood += gangs == 0 ? " And the gangs are gone from the outer ring, thanks be." : gangs < Gangs.All.Count ? $" The Watch has taken back some of the outer ring from the gangs; {gangs} still hold houses there." : "";
        return mood.Trim();
    }
}
