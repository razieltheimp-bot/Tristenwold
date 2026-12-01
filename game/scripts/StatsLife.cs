using Godot;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

/// <summary>
/// The hero's ability scores (see <see cref="AbilityScores"/>): a page beside the skills (K), two points a level to put
/// where they like, what each does in plain words, and their class's guild master to unpick the lot, for a fee.
/// </summary>
public partial class Main
{
    /// <summary>What a youth's family asks of this hero: the usual fee, less for a hero people warm to.</summary>
    int RecruitPrice => AbilityScores.Hire(_player.Hero, RecruitFee);

    /// <summary>The scores page: each score, what it does now, and a + to raise it while there are points to spend.</summary>
    public void ShowStats()
    {
        var hero = _player.Hero;
        var lines = AbilityScores.All.Select(s => $"{s} {hero.Score(s)}: {AbilityScores.Effect(hero, s)}");
        var text = $"{hero.StatPoints} ability point{(hero.StatPoints == 1 ? "" : "s")} to spend (two come with every level). Every point over 10 does a little.\n{string.Join("\n", lines)}";
        var options = new List<(string, Action)>();
        if (hero.StatPoints > 0)
            foreach (var s in AbilityScores.All)
                options.Add(($"+ {s} ({hero.Score(s)})", () => { RaiseScore(s); ShowStats(); }));
        options.Add(("Back to skills", ShowSkills));
        options.Add(("Close", _hud.EndTalk));
        _hud.Talk("Ability scores", text, [.. options]);
        _hud.TallTalk();
    }

    bool RaiseScore(AbilityScore s)
    {
        if (!_player.Hero.Train(s)) return false;
        _player.Fit();
        Sound.Ui("equip", -6);
        Save();
        return true;
    }

    /// <summary>The hero's own class's guild master will unpick every ability point spent, for a fee that grows with the hero.</summary>
    IEnumerable<(string, Action)> RespecTalk(Person person)
    {
        var hero = _player.Hero;
        if (hero.StatSpent == 0) yield break;
        var fee = AbilityScores.RespecFee(hero.Level);
        yield return ($"Reset my stat points. ({fee} crowns)", () =>
        {
            if (_player.Crowns < fee) { Sound.Ui("error"); Say(person, $"{fee} crowns. Unlearning's harder work than learning, and I charge for it."); return; }
            _player.Crowns -= fee;
            var back = hero.Untrain();
            _player.Fit();
            Sound.Ui("coin");
            Save();
            Say(person, $"There. Stand straight, breathe out, and forget what you made of yourself. {back} point{(back == 1 ? "" : "s")} to spend again (K).");
        });
    }

    // ---- for the self-test ----
    public bool RaiseScoreForTest(AbilityScore s) => RaiseScore(s);
    public int RecruitPriceForTest => RecruitPrice;

    /// <summary>Vann (the bot) puts his ability points where his class leans, as soon as he has them: no thinking it over.</summary>
    void SpendScoresByLean()
    {
        var hero = _player.Hero;
        if (hero.StatPoints <= 0 || _player.InFight) return;
        var spent = hero.TrainByLean();
        _player.Fit();
        Save();
        GD.PrintErr($"[claude] {spent} ability point{(spent == 1 ? "" : "s")} spent by my class's lean: {string.Join(", ", AbilityScores.All.Select(s => $"{AbilityScores.Short(s)} {hero.Score(s)}"))}.");
    }
}
