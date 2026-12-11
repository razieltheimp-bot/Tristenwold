using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.Shared;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Heroes fighting heroes. Any player may fight any other, anywhere but a tavern, for any reason. B draws on every
/// other player about (or puts it away); a hero struck by another can always strike back at them, for a while. Each
/// blow goes to the struck player's own game, which takes it as it takes any blow, armour, dodges and all.
///
/// A hero put down by another loses nothing. The winner gets a copy of everything the loser carried, except that
/// weapons and armour come as what they're worth in crowns; a purse as full as the loser's; and any bounty on the
/// loser's head, which is then paid and gone (see <see cref="Gameplay.Spoils"/>). That's once an hour for each
/// winner from each loser, so friends can't farm each other.
///
/// A player who's gone is left asleep where they were (see <see cref="Visitors.Sleepers"/>), and can be fought the same
/// way: the server counts the blows, and whoever cuts them down wins a share of their purse, as a copy. This game
/// keeps the server told where this hero would lie (<see cref="SleepSpot"/>), and hears, on coming back, who went for
/// them while they slept (<see cref="WhileAway"/>). They wake where they lay all the same.
/// </summary>
public partial class Main
{
    /// <summary>Drawn on every other player about (B).</summary>
    bool _drawn;

    /// <summary>Players this hero is fighting, and until when: struck, or striking, keeps it going.</summary>
    readonly Dictionary<string, double> _heroFeuds = new(StringComparer.OrdinalIgnoreCase);
    const double FeudSeconds = 120;

    /// <summary>When the last blow from another player landed: a fall long after it isn't theirs.</summary>
    double _heroBlowAt = double.MinValue;
    const double FallCounts = 30;

    /// <summary>When each player last won spoils from this hero: once an hour, no more (the server keeps count too).</summary>
    readonly Dictionary<string, double> _paidTo = new(StringComparer.OrdinalIgnoreCase);
    public const double SpoilsEvery = 3600;

    /// <summary>The last thing sent about a fight between heroes (for the self-test, which has no server).</summary>
    public Message? LastHeroMessage { get; private set; }

    bool FightingHero(string player) => _drawn || _heroFeuds.GetValueOrDefault(player) > _clock;

    void SetUpHeroFights()
    {
        _player.Rivals = () => _visitors.StandIns.Where(e => FightingHero(e.Hero!));
        _visitors.Fighting = FightingHero;
        Enemy.HeroStruck += StrikeHero;
        SetUpSharedFoes();
        _player.WentDown += FellToHero;
    }

    void TearDownHeroFights() { Enemy.HeroStruck -= StrikeHero; TearDownSharedFoes(); }

    void Tell(Message m)
    {
        LastHeroMessage = m;
        _client?.Send(m);
    }

    /// <summary>
    /// B: be ready to fight every other player about. Pressed again it only stands down when there's nobody about to
    /// fight (or on a phone, whose bubble says "Stop fighting"); with someone right there, it keeps you ready, so a
    /// press meant as "attack" never puts the fight away. Holding B stands down anywhere. Anyone already fighting this
    /// hero can still be hit back. Whatever stops it, the hero's told why.
    /// </summary>
    void DrawOnHeroes()
    {
        if (_player.Downed) { _hud.Toast("You're down. Get up first.", 3); return; }
        if (!_drawn)
        {
            if (_player.Safe) { _hud.Toast("This is a tavern: nobody raises a hand to anyone in here. Step outside to fight.", 5); return; }
            _drawn = true;
            _hud.FightReady(true);
            var near = _visitors.StandIns.Any(e => e.GlobalPosition.DistanceTo(_player.GlobalPosition) < 30);
            _hud.Toast("You're ready to fight: your blows reach other players now (their names go red), and townsfolk too, though that's a crime. Hold B to stand down. Nobody fights in a tavern."
                + (!near && _visitors.AnyHiddenWithin(_player.GlobalPosition, 30 * (float)AbilityScores.Spotting(_player.Hero)) ? " Someone's about in the shadows, though: you can't pick them out to strike." : !near ? " There's nobody about just now." : ""), 6);
            return;
        }
        if (!TouchMode && NearestDrawn(12) is { } foe) { _hud.Toast($"You're already ready to fight ({foe.Stats.Name} is right there). Hold B to stand down.", 4); return; }
        StandDown();
    }

    void StandDown()
    {
        if (!_drawn) return;
        _drawn = false;
        _hud.FightReady(false);
        _hud.Toast(_heroFeuds.Values.Any(t => t > _clock)
            ? "You stop picking fights, and leave townsfolk be. Any player already fighting you, you can still hit back."
            : "You stop fighting. Your blows won't reach other players or townsfolk now.", 6);
    }

    /// <summary>Another player about, within reach of a fight.</summary>
    Enemy? NearestDrawn(float range) => _visitors.StandIns.Where(e => e.GlobalPosition.DistanceTo(_player.GlobalPosition) < range).MinBy(e => e.GlobalPosition.DistanceTo(_player.GlobalPosition));

    /// <summary>How long B has been held, if it was pressed while ready to fight (holding it then stands down).</summary>
    double _bHeld = -1;
    public const double HoldToStandDown = 0.7;

    /// <summary>B each frame: a press, and a hold. A talk on screen keeps it from doing anything, and says so.</summary>
    void TendDrawKey(double delta)
    {
        if (Keys.Pressed("draw_on"))
        {
            if (_hud.Talking) { _hud.Toast("Finish talking first (E closes the conversation), then B.", 3); return; }
            _bHeld = _drawn ? 0 : -1; // a hold only counts if it started while ready
            DrawOnHeroes();
            return;
        }
        if (_bHeld < 0) return;
        if (!Keys.Held("draw_on")) { _bHeld = -1; return; }
        if ((_bHeld += delta) >= HoldToStandDown) { _bHeld = -1; StandDown(); }
    }

    /// <summary>How close another player has to be for the "B: Attack" prompt.</summary>
    const float AttackHintRange = 6;

    /// <summary>Another player close by, awake or asleep, that this hero's blows don't reach yet (none in a tavern or while down).</summary>
    Enemy? NearestUnfought()
    {
        if (_drawn || _player.Downed || _player.Safe) return null;
        var me = _player.GlobalPosition;
        Enemy? nearest = null;
        var best = AttackHintRange;
        foreach (var e in _visitors.StandIns)
        {
            if (e.Hero is not { } who || FightingHero(who)) continue;
            var d = e.GlobalPosition.DistanceTo(me);
            if (d < best) (nearest, best) = (e, d);
        }
        return nearest;
    }

    /// <summary>"B: Attack {name}" under the E line, near another player this hero isn't fighting yet (keyboards only).</summary>
    string? AttackHint() => TouchMode || NearestUnfought() is not { } e ? null : $"B: Attack {e.Stats.Name}";

    /// <summary>
    /// The phone's bubble for B: "Attack {name}" near another player this hero isn't fighting yet; "Stop fighting" while
    /// drawn on players, so a phone can put it away too; otherwise no bubble at all.
    /// </summary>
    string? TouchAttackLabel() => _drawn ? (_player.Downed || _player.Safe ? null : "Stop fighting") : NearestUnfought() is { } e ? $"Attack {e.Stats.Name}" : null;

    /// <summary>When this hero was last told why a blow at another player didn't land: not every swing.</summary>
    double _toldWhyNotAt = double.MinValue;

    /// <summary>This hero's blow landed on another player's stand-in: off it goes to their game, unless it can't land there (and then this hero's told why).</summary>
    void StrikeHero(Enemy standIn, double damage, DamageKind kind, AttackKind attack, bool crit)
    {
        if (standIn.Hero is not { } who || !IsInstanceValid(standIn)) return;
        if (_visitors.WhyNot(who) is { } why)
        {
            if (_clock - _toldWhyNotAt > 4) { _toldWhyNotAt = _clock; _hud.Toast($"{standIn.Stats.Name} {why}.", 4); }
            return;
        }
        // The first blow of a fight: this hero started it (and on someone asleep, if they were).
        if (_heroFeuds.GetValueOrDefault(who) <= _clock) _firstBlow[who] = (true, _visitors.SleeperAt(who) is not null);
        _heroFeuds[who] = _clock + FeudSeconds;
        _visitors.Flinch(who);
        Tell(new StrikeHero(who, damage, kind, attack, crit));
    }

    /// <summary>Another player's blow, landing on this hero: taken like any other, unless this is a tavern.</summary>
    void StruckByHero(HeroStruck h)
    {
        // Not heard where they are lately: the server says they're on and swinging, so it counts, and they're here to hit back.
        var from = _visitors.StandIn(h.From) ?? _visitors.Ensure(h.From, _player.GlobalPosition + _player.GlobalTransform.Basis.Z * 2);
        var fresh = _heroFeuds.GetValueOrDefault(h.From) <= _clock;
        if (fresh) _firstBlow[h.From] = (false, false); // they started it: whatever this hero does now is self-defence
        _heroFeuds[h.From] = _clock + FeudSeconds;
        if (_player.Downed) return;
        if (_player.Safe)
        {
            if (fresh) _hud.Toast($"{from.Stats.Name} goes for you, but this is a tavern: the room stops it.", 5);
            return;
        }
        if (fresh) _hud.Toast($"{from.Stats.Name} attacks you! Your blows reach them now: fight back, or run.", 6);
        _heroBlowAt = _clock;
        _player.TakeHit(h.Damage, h.Kind, h.Attack, h.Crit, from);
    }

    /// <summary>Put down by another player: they're told what they've won. This hero keeps it all, bar a bounty.</summary>
    void FellToHero()
    {
        if (_player.LastHitBy is not { } by || !IsInstanceValid(by) || by.Hero is not { } killer || _clock - _heroBlowAt > FallCounts) return;
        _heroFeuds.Remove(killer);
        if (_paidTo.TryGetValue(killer, out var paid) && _clock - paid < SpoilsEvery)
        {
            Tell(new HeroFell(killer, [], 0, 0, 0)); // they've had their spoils from you this hour: nothing more, and the bounty stands
            _hud.Toast($"{by.Stats.Name} has beaten you again, but they won nothing by it: they've had their spoils from you this hour. You keep everything you had.", 8);
            return;
        }
        _paidTo[killer] = _clock;
        var haul = Gameplay.Spoils.Of(_player.Pack, _player.Crowns);
        var bounty = _standing.Bounty;
        if (bounty > 0)
        {
            _standing.Bounty = 0; // collected: the Watch has what it wanted
            SyncOutlaw();
        }
        Tell(new HeroFell(killer, [.. haul.Items.Select(i => new SpoilItem(i.Id, i.N))], haul.Crowns, haul.GearCrowns, bounty));
        _hud.Toast($"{by.Stats.Name} has beaten you. You keep everything you had{(bounty > 0 ? $"; they collect the {bounty} crowns on your head, and the Watch stops looking for you" : "")}.", 9);
    }

    /// <summary>This hero put another player down: what's theirs for it.</summary>
    void TakeSpoils(HeroSpoils s)
    {
        if (HeroChests.FromSpoils(s.From) is { } chest) { ChestSpoils(s, chest.Owner, chest.Place); return; } // a chest broken into, not a hero beaten
        _heroFeuds.Remove(s.From);
        if (s.Again) { Murdered(s.From, false); return; } // beaten again within the hour: the server's said there's nothing to win, but murder's still murder
        foreach (var i in s.Items) _player.Pack.Add(i.Id, i.N);
        _player.Crowns += s.Crowns + s.GearCrowns + s.Bounty;
        // Experience for it, awake or asleep: a share of a level of theirs (an older server doesn't say theirs: this hero's own, then).
        var xp = Hero.XpForHero(s.Level > 0 ? s.Level : _player.Hero.Level);
        GainXp(xp);
        var items = s.Items.Select(i => (i.Id, i.N)).ToList();
        _hud.Toast($"You've beaten {_visitors.NameOf(s.From) ?? s.From}. Yours for it: {Gameplay.Spoils.Tell(items, s.Crowns, s.GearCrowns, s.Bounty)}, and {xp} experience.", 10);
        Murdered(s.From, s.Bounty > 0);
    }

    /// <summary>Who struck the first blow in each fight between heroes, and whether the one struck was asleep.</summary>
    readonly Dictionary<string, (bool Mine, bool Asleep)> _firstBlow = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// A hero this one cut down: if this one started it, it was murder, and there's a price on their head for it (less
    /// for one asleep, as there's less to it). Self-defence is no crime, and nor is collecting a bounty on an outlaw.
    /// </summary>
    void Murdered(string victim, bool outlaw)
    {
        var started = _firstBlow.Remove(victim, out var f) && f.Mine;
        if (!started || outlaw) return;
        var bounty = f.Asleep ? Standing.SleeperBounty : Standing.MurderBounty;
        _standing.Evil(f.Asleep ? 5 : 6, f.Asleep ? "cut down a traveller where they lay asleep" : "set on a traveller who'd done them no harm, and cut them down");
        _standing.Wanted(bounty);
        SyncOutlaw();
        _hud.Toast($"They never raised a hand to you. That's murder, and it's seen: {bounty} crowns on your head ({_standing.Bounty} in all). The bounty board will have your name.", 9);
        Save();
    }

    // ---- asleep ----

    SleepSpot? _spotSent;
    double _spotAt;

    /// <summary>Keeps the server told where this hero would lie if the player left now, and what's on them, whenever that changes.</summary>
    void TendSleepSpot()
    {
        if (_client?.Status != ClientStatus.Connected) { _spotSent = null; return; } // a new connection starts afresh
        if (_clock - _spotAt < 2) return;
        _spotAt = _clock;
        if (SpotNow() is not { } spot) return;
        if (_spotSent is { } last && last.Crowns == spot.Crowns && last.Safe == spot.Safe && Math.Abs(last.MaxHealth - spot.MaxHealth) < 1
            && new Vector3(last.X - spot.X, last.Y - spot.Y, last.Z - spot.Z).Length() < 0.5f) return;
        _spotSent = spot;
        _client.Send(spot);
    }

    /// <summary>Where this hero would lie if the player left now (where the save has them), and what's on them.</summary>
    SleepSpot? SpotNow() => Here() is { } here ? new SleepSpot(here.X, here.Y, here.Z, here.Facing, _player.Crowns, _player.Stats.MaxHealth, _player.Safe) : null;

    /// <summary>Back in the game: who went for this hero while they slept, and who cut them down. Nothing was lost by it.</summary>
    void HeardWhileAway(WhileAway w)
    {
        static string And(IReadOnlyList<string> names) =>
            names.Count <= 1 ? string.Concat(names) : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}";
        var attackers = w.Attackers.Count > 0 ? w.Attackers : w.Killer is { } k ? [k] : [];
        var text = w.Killer is { } killer
            ? $"While you were away, {And(attackers)} went for you where you slept, and {killer} cut you down" +
              (w.Taken > 0 ? $", winning {w.Taken} crowns by it (a copy: your purse is as full as you left it)." : ".") +
              " You wake where you lay, none the worse."
            : $"While you were away, {And(attackers)} went for you where you slept, but you held on. You wake where you lay.";
        _hud.Toast(text, 14);
    }

    // ---- for the self-test ----

    public void DrawOnHeroesForTest() => DrawOnHeroes();
    public void StandDownForTest() => StandDown();
    public SleepSpot? SleepSpotForTest => SpotNow();
    public bool DrawnForTest => _drawn;
    public string? AttackHintForTest => AttackHint();
    public string? TouchAttackLabelForTest => TouchAttackLabel();
    public bool FightingHeroForTest(string player) => FightingHero(player);
}
