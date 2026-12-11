using Tristinwold.Shared;

namespace Tristinwold.Shared.Tests;

/// <summary>Vann raises another character once all of his are above level 15, until the court is full.</summary>
public class VannCourtGrowthTests
{
    static readonly string[] Classes = ["MartialArtist", "Barbarian", "Paladin", "Ranger", "Wizard", "Sorcerer", "Scribe"];

    [Fact]
    public void Another_is_raised_only_when_every_one_is_above_fifteen()
    {
        Assert.True(VannCourtGrowth.RaiseAnother([16, 18, 22, 16], 8));
        Assert.False(VannCourtGrowth.RaiseAnother([16, 18, 22, 15], 8)); // level 15 is not above 15
        Assert.False(VannCourtGrowth.RaiseAnother([30, 30, 30, 4], 8));
    }

    [Fact]
    public void One_whose_level_is_not_known_is_not_grown()
    {
        // The one just raised has no level yet: no second one comes on its heels.
        Assert.False(VannCourtGrowth.RaiseAnother([20, 20, 20, 20, null], 8));
        Assert.False(VannCourtGrowth.RaiseAnother([], 8));
    }

    [Fact]
    public void It_stops_when_the_court_is_full()
    {
        Assert.True(VannCourtGrowth.RaiseAnother(Enumerable.Repeat<int?>(20, 7), 8));
        Assert.False(VannCourtGrowth.RaiseAnother(Enumerable.Repeat<int?>(20, 8), 8));
        Assert.False(VannCourtGrowth.RaiseAnother(Enumerable.Repeat<int?>(20, 4), 4));
    }

    [Fact]
    public void The_next_one_is_a_class_the_court_has_not_got()
    {
        Assert.Equal("Scribe", VannCourtGrowth.NextClass(["Sorcerer", "Paladin", "MartialArtist", "Wizard"], Classes));
        Assert.Equal("Barbarian", VannCourtGrowth.NextClass(["Sorcerer", "Paladin", "MartialArtist", "Wizard", "Scribe"], Classes));
        Assert.Equal("Ranger", VannCourtGrowth.NextClass(["Sorcerer", "Paladin", "MartialArtist", "Wizard", "Scribe", "barbarian"], Classes));
        // Every class taken: the one there are fewest of.
        Assert.Equal("Ranger", VannCourtGrowth.NextClass([.. Classes, .. Classes.Where(c => c != "Ranger")], Classes));
    }

    static Dictionary<string, string> Answer(params (string Key, string Value)[] fields) => fields.ToDictionary(f => f.Key, f => f.Value);

    [Fact]
    public void His_choice_is_read_as_a_player_would_make_it_at_character_creation()
    {
        var d = VannCourtGrowth.Design(Answer(
            ("class", "martial artist"), ("purpose", "Holds the pass north of the seat."), ("why_class", "The court has no one who fights bare-handed."),
            ("people", "Half-giant"), ("sex", "female"), ("age", "elder"), ("build", "broad"), ("height", "TALL"), ("hair", "white"), ("style", "braid"),
            ("eyes", "amber"), ("top", "crimson"), ("why_body", "Big enough to be seen from the wall."), ("element", "frost"), ("why_element", "Frost slows what she hits.")))!;
        Assert.Equal("MartialArtist", d.Class);
        Assert.Equal("Frost", d.Element);
        Assert.False(d.ByRule);
        var body = Tristinwold.Gameplay.Avatar.Parse(d.Look, d.Class)!;
        Assert.Equal(("half_giant", "Female", "Elder", "Broad", "Tall", "White", "Braid01", "Amber", "Crimson"),
            (body.Race, body.Sex, body.Age, body.Build, body.Height, body.Hair, body.Style, body.Eyes, body.Top));
        Assert.Equal("Half-giant, female, elder, broad build, tall, white hair (braid), amber eyes, wearing crimson top", VannCourtGrowth.BodySaid(d.Look, d.Class));
    }

    [Fact]
    public void Every_class_and_people_of_character_creation_can_be_chosen_and_nothing_else()
    {
        foreach (var c in Tristinwold.Gameplay.Classes.All)
        {
            Assert.Equal(c.Id, VannCourtGrowth.Design(Answer(("class", c.Id)))!.Class);
            Assert.Equal(c.Id, VannCourtGrowth.Design(Answer(("class", c.Name)))!.Class);
        }
        Assert.Equal("Warlock", VannCourtGrowth.Design(Answer(("class", "Witch")))!.Class);
        foreach (var r in Tristinwold.Gameplay.Races.All)
            Assert.Equal(r.Id, Tristinwold.Gameplay.Avatar.Parse(VannCourtGrowth.Design(Answer(("class", "Thief"), ("people", r.Name)))!.Look)!.Race);
        // A class that is earned in play, or made up, is no choice: nothing is made and he's asked again.
        Assert.Null(VannCourtGrowth.Design(Answer(("class", "Dragon Knight"), ("people", "Elf"))));
        Assert.Null(VannCourtGrowth.Design(Answer(("class", "Summoner"))));
        Assert.Null(VannCourtGrowth.Design(Answer(("people", "Elf"))));
        // A body that isn't on the creation screen falls back to what is, and a dragonkind keeps its dragon.
        var odd = Tristinwold.Gameplay.Avatar.Parse(VannCourtGrowth.Design(Answer(("class", "Wizard"), ("people", "Dragonkind"), ("dragon", "gold"), ("half", "Dwarf"), ("hair", "Neon"), ("height", "Giant")))!.Look)!;
        Assert.Equal(("dragonkind", "Gold", "dwarf", "Brown", "Average"), (odd.Race, odd.Dragon, odd.Half, odd.Hair, odd.Height));
        // No body named at all: the court's own look.
        Assert.Equal("", VannCourtGrowth.Design(Answer(("class", "Wizard"), ("purpose", "spy")))!.Look);
    }

    [Fact]
    public void What_is_shown_carries_every_choice_and_his_reasons_word_for_word()
    {
        var d = VannCourtGrowth.Design(Answer(("class", "Scribe"), ("purpose", "Keeps the ledgers of the taken towns."), ("why_class", "Scribes raise apprentices without end."),
            ("people", "Elf"), ("sex", "Male"), ("why_body", "Elves are trusted in the inner rings."), ("element", "Shock"), ("why_element", "Nothing here resists it.")))!;
        var said = VannCourtGrowth.Said("Vann-Cuatro", d, 5, 8);
        Assert.Contains("Vann made a new character of his own: Vann-Cuatro, a Scribe (5 of 8 in his court).", said);
        Assert.Contains("What for: Keeps the ledgers of the taken towns.", said);
        Assert.Contains("Class: Scribe. Why: Scribes raise apprentices without end.", said);
        Assert.Contains("Body: Elf, male, adult", said);
        Assert.Contains("Why: Elves are trusted in the inner rings.", said);
        Assert.Contains("Element: Shock. Why: Nothing here resists it.", said);
        // A reason he didn't give is said to be missing, not made up.
        Assert.Contains("Class: Thief. Why: (he gave no reason)", VannCourtGrowth.Said("Vann-Cinco", VannCourtGrowth.Design(Answer(("class", "Thief")))!, 6, 8));
    }

    [Fact]
    public void A_character_the_rule_had_to_make_says_so()
    {
        var d = VannCourtGrowth.ByRule(["Sorcerer", "Paladin", "MartialArtist", "Wizard"]);
        Assert.True(d.ByRule);
        Assert.Equal(("Scribe", ""), (d.Class, d.Look));
        var said = VannCourtGrowth.Said("Vann-Cuatro", d, 5, 8);
        Assert.Contains("made by rule", said);
        Assert.Contains("the choices below are the rule's, not his", said);
        Assert.Contains("Body: the court's own look (Vann's)", said);
    }

    [Fact]
    public void He_is_asked_with_everything_on_the_creation_screen()
    {
        var ask = VannCourtGrowth.Ask(4, 8, [("Vann-Magus", "Sorcerer", ""), ("Vann-Uno", "Paladin", ""), ("Vann-Cuatro", "Scribe", "race=elf;sex=Female")]);
        foreach (var c in Tristinwold.Gameplay.Classes.All) Assert.Contains($"- {c.Id} (", ask);
        foreach (var r in Tristinwold.Gameplay.Races.All) Assert.Contains($"- {r.Name}:", ask);
        foreach (var field in new[] { "\"class\"", "\"purpose\"", "\"why_class\"", "\"people\"", "\"sex\"", "\"build\"", "\"hair\"", "\"why_body\"", "\"element\"", "\"why_element\"" }) Assert.Contains(field, ask);
        Assert.Contains("(4 of 8)", ask);
        Assert.Contains("Vann-Magus (Sorcerer, your own look", ask);
        Assert.Contains("Vann-Cuatro (Scribe, Elf)", ask);
    }
}
