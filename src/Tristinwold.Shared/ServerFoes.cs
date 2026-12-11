namespace Tristinwold.Shared;

/// <summary>
/// The creatures fighting a hero, seen by the heroes near them (see <see cref="Wire.FoesFeature"/>). Every game moves the
/// creatures that are after its own hero; it says where they are along with where the hero is (<see cref="Moved.Foes"/>),
/// and the server passes that to the games whose heroes are near enough to see, so they can draw the same fight and join
/// it. A blow landed on another hero's foe goes back to the game that moves it (<see cref="StrikeFoe"/>,
/// <see cref="FoeStruck"/>), which decides what it does. Nothing is kept: a fight is stale the moment it's told.
/// </summary>
public sealed partial class ServerCore
{
    readonly HashSet<string> _foeKnowers = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>The most foes one hero's word may carry, and how near another hero must be to be told of them (metres).</summary>
    public const int MostFoes = 16;
    public const float FoeSight = 320;

    void KnowsFoes(string player, Hello hello)
    {
        if (hello.Knows?.Contains(Wire.FoesFeature) == true) _foeKnowers.Add(player);
        else _foeKnowers.Remove(player);
    }

    /// <summary>A hero's foes as told, cut to size: only from a game that knows them, and never more than <see cref="MostFoes"/>.</summary>
    IReadOnlyList<Foe>? Tidy(string player, IReadOnlyList<Foe>? foes)
    {
        if (foes is null || foes.Count == 0 || !_foeKnowers.Contains(player)) return null;
        static float Whole(float v, float lo, float hi, float otherwise) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : otherwise;
        return foes.Where(f => f is { Id: not null, Kind: not null } && float.IsFinite(f.X) && float.IsFinite(f.Y) && float.IsFinite(f.Z)).Take(MostFoes).Select(f => f with
        {
            Id = Clip(f.Id, 24), Kind = Clip(f.Kind, 60), Look = Clip(f.Look ?? "", 60), Name = Clip(f.Name ?? "", 60), Clip = f.Clip is null ? null : Clip(f.Clip, 40), Key = f.Key is null ? null : Clip(f.Key, LongestCreatureKey),
            Size = Whole(f.Size, 0.05f, 40, 1), Yaw = Whole(f.Yaw, -100, 100, 0), Speed = Whole(f.Speed, 0, 200, 0),
            MaxHealth = double.IsFinite(f.MaxHealth) ? Math.Clamp(f.MaxHealth, 1, 1e12) : 1, Health = double.IsFinite(f.Health) ? Math.Clamp(f.Health, 0, 1e12) : 0,
        }).ToList();
    }

    /// <summary>
    /// A hero moved with foes about them: the heroes near enough (and whose games can draw them) are told of the foes
    /// too, everyone else only where the hero is.
    /// </summary>
    IReadOnlyList<Outgoing> SeenWithFoes(string player, Moved where)
    {
        var bare = new Seen(player, where with { Foes = null });
        var full = new Seen(player, where);
        var told = new List<Outgoing>();
        foreach (var other in _online)
        {
            if (other.Equals(player, StringComparison.OrdinalIgnoreCase)) continue;
            var near = _foeKnowers.Contains(other) && _sights.TryGetValue(other, out var at)
                && (at.X - where.X) * (at.X - where.X) + (at.Z - where.Z) * (at.Z - where.Z) <= FoeSight * FoeSight;
            told.Add(new(other, near ? full : bare));
        }
        return told;
    }

    /// <summary>A hero struck a foe another hero's game moves: the blow goes to that game.</summary>
    IReadOnlyList<Outgoing> OnStrikeFoe(string player, StrikeFoe s)
    {
        if (!_foeKnowers.Contains(player) || !double.IsFinite(s.Damage) || s.Damage <= 0 || s.Owner is null || string.IsNullOrWhiteSpace(s.Id) || s.Id.Length > 24) return [];
        var owner = _online.FirstOrDefault(o => o.Equals(s.Owner.Trim(), StringComparison.OrdinalIgnoreCase));
        if (owner is null || owner.Equals(player, StringComparison.OrdinalIgnoreCase) || !_foeKnowers.Contains(owner)) return [];
        return [new(owner, new FoeStruck(player, s.Id, Math.Min(s.Damage, MostBlow), s.Kind, s.Attack, s.Crit))];
    }
}
