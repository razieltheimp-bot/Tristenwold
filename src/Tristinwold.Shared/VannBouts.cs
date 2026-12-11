namespace Tristinwold.Shared;

/// <summary>
/// The bot's count of its fights with each deviant. A deviant hunts the hero it knows, so the same one comes back
/// again and again, and a fight is never "the same choice made twice" for the loop watch to catch: Vann-Magus fought
/// Turlin for hours on 2026-12-10, losing apprentices, and nothing told him to stop. This counts the rounds and the
/// seconds of fighting with one deviant; when there have been too many and it still stands, the bot is told to break
/// off (for the nearest town and its guards) and to leave that deviant be for a while.
/// </summary>
public sealed class VannBouts
{
    /// <summary>This many separate fights with one deviant, none of them more than <see cref="Quiet"/> after the last, is one too many.</summary>
    public const int Rounds = 4;
    /// <summary>Or this many seconds of fighting it, in all.</summary>
    public const double FightFor = 300;
    /// <summary>
    /// This long with no fight with it, and the count starts again. Longer than Turlin's wait between visits (25
    /// minutes of play): a rival who comes back on the clock is the very thing this is for.
    /// </summary>
    public const double Quiet = 2700;
    /// <summary>How long it's left alone once the count is reached, and again from each time it comes back for him meanwhile.</summary>
    public const double LeaveFor = 3600;

    public sealed class Tally
    {
        public double Last { get; set; }
        public double Fought { get; set; }
        public int Rounds { get; set; }
    }

    /// <summary>The counts and who's being left alone till when, by the deviant's id: public so they can be kept between sittings. Times are seconds on whatever clock the caller keeps (the bot uses the wall clock, so a restart doesn't wipe them).</summary>
    public Dictionary<Guid, Tally> Tallies { get; set; } = [];
    public Dictionary<Guid, double> LeftUntil { get; set; } = [];
    Dictionary<Guid, Tally> _tallies => Tallies;
    Dictionary<Guid, double> _leftUntil => LeftUntil;

    /// <summary>Drops what's too old to matter, so the kept file doesn't grow with every deviant he ever met.</summary>
    public void Tidy(double now)
    {
        foreach (var id in Tallies.Where(t => now - t.Value.Last > Quiet).Select(t => t.Key).ToList()) Tallies.Remove(id);
        foreach (var id in LeftUntil.Where(l => now >= l.Value).Select(l => l.Key).ToList()) LeftUntil.Remove(id);
    }

    /// <summary>
    /// A stretch of fighting with <paramref name="foe"/>: <paramref name="seconds"/> more of it, and whether this is a
    /// new fight with it (<paramref name="newRound"/>). True when that makes one too many: it's then left alone for
    /// <see cref="LeaveFor"/> and the count starts again.
    /// </summary>
    public bool Fought(Guid foe, double now, double seconds, bool newRound, out int rounds, out double fought)
    {
        if (!_tallies.TryGetValue(foe, out var t)) t = _tallies[foe] = new Tally { Last = now };
        if (now - t.Last > Quiet) (t.Fought, t.Rounds) = (0, 0);
        t.Last = now;
        // Already being left alone and it has come for him again: nothing new to count or tell, the time just runs on from here.
        if (LeftAlone(foe, now))
        {
            if (newRound) _leftUntil[foe] = now + LeaveFor;
            (rounds, fought) = (t.Rounds, t.Fought);
            return false;
        }
        t.Fought += Math.Max(0, seconds);
        if (newRound) t.Rounds++;
        (rounds, fought) = (t.Rounds, t.Fought);
        if (t.Rounds < Rounds && t.Fought < FightFor) return false;
        _leftUntil[foe] = now + LeaveFor;
        (t.Fought, t.Rounds) = (0, 0);
        return true;
    }

    /// <summary>He's had enough of this one for now: not to be picked a fight with, and run from (to a town) if it comes.</summary>
    public bool LeftAlone(Guid foe, double now) => _leftUntil.TryGetValue(foe, out var until) && now < until;

    /// <summary>It's dead: nothing more to count.</summary>
    public void Beaten(Guid foe)
    {
        _tallies.Remove(foe);
        _leftUntil.Remove(foe);
    }
}
