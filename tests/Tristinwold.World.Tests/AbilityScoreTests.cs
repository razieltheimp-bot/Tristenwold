using System.Text.Json;
using Tristinwold.Gameplay;

namespace Tristinwold.World.Tests;

public class AbilityScoreTests
{
    [Fact]
    public void Every_class_starts_at_ten_with_five_points_where_it_leans()
    {
        foreach (var d in Classes.All)
        {
            var hero = new Hero { Discipline = d.Id };
            Assert.Equal(6 * 10 + 5, AbilityScores.All.Sum(hero.Score));
            Assert.All(AbilityScores.All, s => Assert.InRange(hero.Score(s), 10, 13));
            var (main, next) = AbilityScores.Leans(d.Id);
            Assert.NotEqual(main, next);
        }
        var barbarian = new Hero { Discipline = "Barbarian" };
        Assert.Equal((13, 12, 10), (barbarian.Score(AbilityScore.Strength), barbarian.Score(AbilityScore.Constitution), barbarian.Score(AbilityScore.Intelligence)));
        var wizard = new Hero { Discipline = "Wizard" };
        Assert.Equal((13, 12), (wizard.Score(AbilityScore.Intelligence), wizard.Score(AbilityScore.Wisdom)));
    }

    [Fact]
    public void Two_points_come_with_every_level_and_go_where_the_hero_puts_them()
    {
        var hero = new Hero { Discipline = "Paladin" };
        Assert.Equal(0, hero.StatPoints);
        Assert.False(hero.Train(AbilityScore.Strength));
        hero.Xp = 0;
        hero.Gain(Hero.XpToNext(1));
        Assert.Equal(2, hero.Level);
        Assert.Equal(2, hero.StatPoints);
        Assert.Equal(1, hero.Points); // skill points as they were
        Assert.True(hero.Train(AbilityScore.Strength));
        Assert.True(hero.Train(AbilityScore.Strength));
        Assert.False(hero.Train(AbilityScore.Strength));
        Assert.Equal(14, hero.Score(AbilityScore.Strength));
        Assert.Equal(0, hero.StatPoints);
        Assert.Equal(2, hero.Untrain());
        Assert.Equal(2, hero.StatPoints);
        Assert.Equal(12, hero.Score(AbilityScore.Strength));
    }

    [Fact]
    public void A_hero_from_before_there_were_scores_has_two_for_every_level_reached_and_keeps_what_they_spend()
    {
        var old = JsonSerializer.Deserialize<Hero>("""{"Discipline":"Ranger","Level":6,"Points":2}""")!;
        Assert.Equal(10, old.StatPoints);
        old.Train(AbilityScore.Dexterity);
        var back = JsonSerializer.Deserialize<Hero>(JsonSerializer.Serialize(old))!;
        Assert.Equal(9, back.StatPoints);
        Assert.Equal(14, back.Score(AbilityScore.Dexterity));
    }

    [Fact]
    public void Each_point_over_ten_does_a_little()
    {
        var hero = new Hero { Discipline = "Wizard", Level = 11 }; // STR 10, DEX 10, CON 10, INT 13, WIS 12, CHA 10
        Assert.Equal(1.0, AbilityScores.Melee(hero), 6);
        Assert.Equal(1.09, AbilityScores.Spells(hero), 6);
        Assert.Equal(1.09, AbilityScores.Mana(hero), 6);
        Assert.Equal(1.06, AbilityScores.ManaBack(hero), 6);
        Assert.Equal(4, AbilityScores.Ward(hero), 6);
        for (var i = 0; i < 5; i++) hero.Train(AbilityScore.Strength);
        Assert.Equal(1.15, AbilityScores.Melee(hero), 6);
        for (var i = 0; i < 5; i++) hero.Train(AbilityScore.Constitution);
        Assert.Equal(1.20, AbilityScores.Health(hero), 6);
        Assert.Equal(1.15, AbilityScores.StaminaBack(hero), 6);
        for (var i = 0; i < 5; i++) hero.Train(AbilityScore.Dexterity);
        Assert.Equal(1.15, AbilityScores.Bow(hero), 6);
        Assert.Equal(5, AbilityScores.Crit(hero), 6);
        Assert.Equal(0.05, AbilityScores.Dodge(hero), 6);
        Assert.Equal(0.9, AbilityScores.Noticed(hero), 6);
        for (var i = 0; i < 5; i++) hero.Train(AbilityScore.Charisma);
        Assert.Equal(1.05, AbilityScores.Sells(hero), 6);
        Assert.Equal(0.95, AbilityScores.Buys(hero), 6);
        Assert.Equal(1.15, AbilityScores.Repute(hero), 6);
        Assert.Equal(0.85, AbilityScores.Hires(hero), 6);
        Assert.Equal(1.10, AbilityScores.Company(hero), 6);
        Assert.Equal(21, AbilityScores.Hire(hero, 25));
        Assert.All(AbilityScores.All, s => Assert.False(string.IsNullOrWhiteSpace(AbilityScores.Effect(hero, s))));
    }

    [Fact]
    public void A_hero_who_will_not_choose_spends_by_their_class_lean_turn_and_turn_about()
    {
        var hero = new Hero { Discipline = "Barbarian", Level = 4 };
        Assert.Equal(6, hero.TrainByLean());
        Assert.Equal((16, 15), (hero.Score(AbilityScore.Strength), hero.Score(AbilityScore.Constitution)));
        Assert.Equal(0, hero.StatPoints);
    }

    [Fact]
    public void A_good_word_goes_further_for_a_charming_hero_and_a_bad_one_no_less()
    {
        var plain = new ReputationBook();
        var charming = new ReputationBook { Charm = 1.3 };
        plain.Deed(3, ReputationBook.Capital);
        charming.Deed(3, ReputationBook.Capital);
        Assert.True(charming.Own(ReputationBook.Capital) > plain.Own(ReputationBook.Capital));
        var (a, b) = (new ReputationBook(), new ReputationBook { Charm = 1.3 });
        a.Deed(-3, ReputationBook.Capital);
        b.Deed(-3, ReputationBook.Capital);
        Assert.Equal(a.Own(ReputationBook.Capital), b.Own(ReputationBook.Capital));
    }

    [Fact]
    public void A_respec_costs_more_the_further_along_the_hero_is()
    {
        Assert.True(AbilityScores.RespecFee(10) > AbilityScores.RespecFee(2));
    }

    [Fact]
    public void Constitution_and_wisdom_bring_the_wind_and_the_mana_back_quicker()
    {
        var (a, b) = (new Combatant("a", 100, 100, 100), new Combatant("b", 100, 100, 100) { StaminaBack = 1.5, ManaBack = 1.5 });
        a.Spend(AttackKind.Weapon, 80); b.Spend(AttackKind.Weapon, 80);
        a.Spend(AttackKind.Spell, 80); b.Spend(AttackKind.Spell, 80);
        a.Tick(1, true); b.Tick(1, true);
        Assert.True(b.Stamina > a.Stamina && b.Mana > a.Mana);
    }
}
