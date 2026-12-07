using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Shared;

namespace Tristinwold.Game;

/// <summary>
/// A hero's company as other players see it: the pets, apprentices, squires, golems and the rest at their heels go out
/// with where the hero is (<see cref="Moved.Followers"/>), and every other game draws them walking along beside them
/// (<see cref="Visitors"/>), named, dressed in what they've been given. They're for seeing, not for fighting: blows go
/// between heroes. When the player goes, the server keeps them with the sleeping hero, and there they do fight: they
/// stand guard over them in every other game (see SleepGuards).
/// </summary>
public partial class Main
{
    /// <summary>How far from the hero a companion still counts as at their heels (one left behind, or keeping shop, doesn't).</summary>
    const float HeelsRange = 90;

    List<Follower>? FollowersNow()
    {
        if (_player.Hidden) return null; // a rogue in the shadows doesn't give themselves away by their wolf
        var at = _player.GlobalPosition;
        var list = CompanionBodies
            .Where(e => e.State != EnemyState.Dead && e.LookId.Length > 0 && e.Figure.Visible && e.GlobalPosition.DistanceTo(at) < HeelsRange)
            .Where(e => !_serverRides || e != _player.Mount) // the beast being ridden goes out as the ride, under the hero
            .OrderBy(e => e.GlobalPosition.DistanceTo(at))
            .Take(ServerCore.MostFollowers)
            .Select(e =>
            {
                var p = e.GlobalPosition;
                var v = e.Velocity;
                var gear = e.Bond is { Gear.Count: > 0 } b ? Wardrobe.GearText(b.Gear) : null;
                return new Follower(e.Stats.Name, e.LookId, e.Figure.Scale.X, p.X, p.Y, p.Z, e.Figure.GlobalRotation.Y, new Vector2(v.X, v.Z).Length(), gear, e.Kind.Id, e.Bond?.Level ?? 0);
            })
            .ToList();
        return list.Count == 0 ? null : list;
    }

    /// <summary>The company as told, near enough: a step or a turn is news, a twitch isn't.</summary>
    static string FollowersKey(IReadOnlyList<Follower>? followers) => followers is null ? "" :
        string.Join(";", followers.Select(f => $"{f.Name}|{f.Look}|{f.Size:0.00}|{f.X:0.0}|{f.Z:0.0}|{f.Y:0.0}|{f.Yaw:0.0}|{f.Speed:0.0}|{f.Gear}"));

    public List<Follower>? FollowersForTest() => FollowersNow();
}
