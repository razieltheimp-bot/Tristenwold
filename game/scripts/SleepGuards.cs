using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Shared;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// A hero left asleep is guarded by their own company (see <see cref="SleepGuard"/>). The pets, apprentices and the
/// rest who were at their heels when their player went stand round them where they lie, under their own names, in every
/// other player's game; the server keeps who they are with the sleeper. They guard the sleeper the way a hero's people
/// on watch guard one of their halls (see HallKeep): a hero who comes close ready to fight other players (B), or who's
/// gone for the sleeper, has them to fight, in that hero's own game, till the fight's put away or they're well clear.
/// Nobody who walks by peaceably is touched, and nobody fights in a tavern.
///
/// They're never killed there. One beaten down is knocked out: it lies where it fell under its name, and is on its
/// feet again in a couple of minutes. None of it is told to the sleeper's own game, so the hero wakes to the same
/// company they left, whatever was done over them.
/// </summary>
public partial class Main
{
    /// <summary>A sleeper near the hero, and their company on guard round them.</summary>
    sealed class SleepWatch
    {
        public required SleeperView Sleeper;
        public string Key = "";
        public readonly List<SleepSentry> Guards = [];
        public bool Roused;
    }

    /// <summary>One of a sleeper's company: who, where they stand, their body while they're up, and when one knocked out is back.</summary>
    sealed class SleepSentry
    {
        public required SleeperGuard Who;
        public Vector3 Post;
        public Enemy? Body;
        public double Back;
    }

    readonly Dictionary<string, SleepWatch> _sleepWatches = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>How near the hero has to be for a sleeper's company to be stood up round them.</summary>
    const float SleepGuardsDrawnWithin = 140;

    static string SleepWatchKey(SleeperView s) =>
        $"{s.X:0.0}|{s.Y:0.0}|{s.Z:0.0}|{string.Join(";", (s.Guards ?? []).Select(g => $"{g.Name}|{g.Look}|{g.Size:0.00}|{g.Gear}|{g.Kind}|{g.Level}"))}";

    /// <summary>The server's word on who's asleep: whose company stands guard where. This hero's own sleeper is never there: they're awake.</summary>
    void TakeSleepGuards(IReadOnlyList<SleeperView> all)
    {
        var guarded = all.Where(s => s.Guards is { Count: > 0 } && !s.Player.Equals(_player.Company, StringComparison.OrdinalIgnoreCase))
            .GroupBy(s => s.Player, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        foreach (var (player, w) in _sleepWatches.ToList())
            if (!guarded.ContainsKey(player)) { DismissSleepGuards(w); _sleepWatches.Remove(player); } // back in the game: their company's with them again
        foreach (var (player, s) in guarded)
        {
            var key = SleepWatchKey(s);
            if (_sleepWatches.TryGetValue(player, out var w) && w.Key != key) { DismissSleepGuards(w); w = null; } // left again somewhere else, or with other company
            if (w is null) _sleepWatches[player] = w = new SleepWatch { Sleeper = s, Key = key };
            w.Sleeper = s; // a blow, a fall: the same watch
        }
    }

    void DismissSleepGuards(SleepWatch w)
    {
        foreach (var g in w.Guards) if (g.Body is { } b && IsInstanceValid(b)) b.QueueFree();
        w.Guards.Clear();
        w.Roused = false;
    }

    /// <summary>Every guarded sleeper, a couple of times a second: their company at their places when the hero's near, and at the hero if the hero's come for a fight.</summary>
    void KeepSleepers()
    {
        foreach (var w in _sleepWatches.Values)
        {
            var s = w.Sleeper;
            var at = new Vector3(s.X, s.Y, s.Z);
            var away = Flat(_player.GlobalPosition, at);
            var level = Math.Abs(_player.GlobalPosition.Y - s.Y) < 30; // not someone in the mine under them, or flying over
            if (away > SleepGuardsDrawnWithin || !level)
            {
                if (w.Guards.Count > 0 && (away > SleepGuardsDrawnWithin + 30 || !level)) DismissSleepGuards(w);
                continue;
            }
            PostSleepGuards(w, at);
            RouseSleepGuards(w, away);
        }
    }

    /// <summary>What one of a sleeper's company fights as: its own kind if this game knows it, as it's drawn if that's a kind too, and otherwise a plain watchman.</summary>
    static EnemyKind SleepGuardKind(SleeperGuard g)
    {
        foreach (var id in new[] { g.Kind, g.Look })
            if (id is { Length: > 0 } && Bestiary.All.FirstOrDefault(k => k.Id == id) is { } kind) return kind;
        return Bestiary.Get("watchman");
    }

    /// <summary>A sleeper's company to their places round them: each up and ready while the hero's near; one knocked out lies there, and is up again in a while.</summary>
    void PostSleepGuards(SleepWatch w, Vector3 at)
    {
        var s = w.Sleeper;
        var company = s.Guards!.Take(SleepGuard.Most).ToList();
        if (w.Guards.Count == 0)
            for (var i = 0; i < company.Count; i++)
            {
                var (dx, dz) = SleepGuard.Post(i, company.Count);
                w.Guards.Add(new SleepSentry { Who = company[i], Post = at + new Vector3((float)dx, 0, (float)dz) });
            }
        foreach (var g in w.Guards)
        {
            if (g.Body is { } body && IsInstanceValid(body) && body.State != EnemyState.Dead) continue;
            if (g.Body is not null) // knocked out: never dead (nothing here reaches the sleeper's own game), but out of it for a while
            {
                g.Body = null;
                g.Back = _campClock + SleepGuard.KnockedOut;
                _hud.Log($"{g.Who.Name}, guarding {s.Name}, is knocked out, and will be up again in a couple of minutes.");
                continue;
            }
            if (g.Back > _campClock) continue;
            var kind = SleepGuardKind(g.Who);
            var danger = SleepGuard.Danger(g.Who.Level, _player.Hero.Level);
            if (Dragons.ColourOf(kind.Id) is not null) danger = Math.Min(danger, 1.2); // a dragon's a dragon already
            var e = Enemy.Create(kind, g.Post with { Y = g.Post.Y + 0.4f }, danger, look: g.Who.Look.Length > 0 ? g.Who.Look : null);
            if (float.IsFinite(g.Who.Size) && g.Who.Size is > 0.1f and < 20f && Math.Abs(g.Who.Size - e.Figure.Scale.X) > 0.01f) e.Figure.Scale = Vector3.One * g.Who.Size;
            if (g.Who.Gear is { Length: > 0 } gear) Wardrobe.Wear(e.Figure, Wardrobe.PackOf(gear));
            e.Allied = !w.Roused;
            e.OnHallWatch = true;
            e.KnockedOutFor = SleepGuard.KnockedOut;
            e.Roam = 2;
            e.Stats.Name = $"{g.Who.Name}, guarding {s.Name}";
            AddEnemy(e);
            e.RefreshPlate();
            g.Body = e;
        }
    }

    /// <summary>
    /// A hero who comes close to a sleeper ready to fight other players (B), or who's gone for them, is who their company's
    /// there for: they go at that hero, and keep at it till the fight's put away or the hero's well clear. Nobody who
    /// walks by peaceably is touched.
    /// </summary>
    void RouseSleepGuards(SleepWatch w, float away)
    {
        var s = w.Sleeper;
        var bodies = w.Guards.Select(g => g.Body).OfType<Enemy>().Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead).ToList();
        var armed = SleepGuard.TurnsOn(FightingHero(s.Player), away, w.Roused, s.Safe || _player.Safe);
        if (armed && !_player.Downed && bodies.Count > 0)
        {
            if (!w.Roused)
            {
                w.Roused = true;
                var first = w.Guards.FirstOrDefault(g => g.Body is { } b && bodies.Contains(b))?.Who.Name ?? "Their company";
                Sound.Ui("error", -6);
                _hud.Toast($"{first}, guarding {s.Name} while they sleep, comes at you: you're ready for a fight right beside them. Put it away (hold B) or get clear, and they'll leave you be.", 8);
                _hud.Log($"{s.Name}'s company turned on you.");
            }
            foreach (var e in bodies)
            {
                if (e.Allied) { e.Allied = false; e.RefreshPlate(); }
                if (e.Foe3D != _player) e.Provoke(_player);
            }
            return;
        }
        if (!w.Roused) return;
        w.Roused = false;
        foreach (var e in bodies)
        {
            e.LoseTrack(1);
            e.Allied = true;
            e.StandDown();
            e.RefreshPlate();
        }
        if (bodies.Count > 0) _hud.Log($"{s.Name}'s company lets you be.");
    }

    // ---- for the self-test ----

    /// <summary>A sleeper's company as it stands here: every body up or lying knocked out.</summary>
    public IReadOnlyList<Enemy> SleepGuardsForTest(string player) =>
        _sleepWatches.TryGetValue(player, out var w) ? [.. w.Guards.Select(g => g.Body).OfType<Enemy>().Where(IsInstanceValid)] : [];
    public bool SleepGuardsRousedForTest(string player) => _sleepWatches.TryGetValue(player, out var w) && w.Roused;
    public int SleepGuardsOutForTest(string player) => _sleepWatches.TryGetValue(player, out var w) ? w.Guards.Count(g => g.Body is null && g.Back > _campClock) : 0;
    public void KeepSleepersForTest(double seconds = 0.5) { _campClock += seconds; KeepSleepers(); }
}
