using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Nobody stands inside a building (--clearfolk-only). The world says where a town's people are without knowing
/// where every house ended up, so each is stood clear of whatever's built; the stops on a walker's round are clear
/// too; the council's clerk waits beside the chamber's door and not in it, so E on the step opens the door; and
/// anyone who ends up in a wall anyway steps out to its nearest side.
/// </summary>
public partial class SelfTest
{
    async Task ClearFolkTest()
    {
        var (p, w) = (main.PlayerNode, main.World);
        var tree = GetTree();
        await Frames(10);
        foreach (var c in p.Companions().ToList()) c.QueueFree();
        var towns = w.SitesNear(0, 0, 9000).Where(s => s.Kind is SettlementKind.Town or SettlementKind.City or SettlementKind.Hamlet)
            .Where(s => s.Id is not ("city:tristinwold" or "city:hollowheart")).OrderBy(s => s.DistanceTo(0, 0)).ToList();
        var visit = towns.Take(4).ToList();
        if (towns.FirstOrDefault(s => s.Name == "Galeholt") is { } galeholt && !visit.Contains(galeholt)) visit.Add(galeholt);
        visit.Insert(0, w.Find("city:tristinwold")!);
        var (seen, clerks, steppedOut) = (0, 0, 0);
        foreach (var town in visit)
        {
            await Teleport(new Vector3((float)town.X + 4, 0, (float)town.Z + 4));
            await Frames(120);
            p.Stats.Heal(1e9);
            var folk = main.PlacesNode.People.Where(x => x.Npc.HomeId == town.Id && !x.Captive).ToList();
            seen += folk.Count;
            var stuck = folk.Where(x => Buildings.Inside(tree, x.GlobalPosition, 0.3f)).ToList();
            Check(folk.Count > 0 && stuck.Count == 0, $"{town.Name}: none of its {folk.Count} people stand inside a building ({string.Join(", ", stuck.Select(x => x.Npc.Name))})");
            var stops = folk.Where(x => x.Rounds is not null).SelectMany(x => x.Rounds!).ToList();
            var bad = stops.Count(s => Buildings.Inside(tree, s, 0.3f));
            Check(bad == 0, $"and none of the {stops.Count} stops on their rounds is inside one ({bad})");

            // The clerk: beside the chamber's door. On the step, E is the door; by the clerk, E is the clerk.
            var clerk = folk.FirstOrDefault(x => x.Npc.Id.EndsWith(TownCouncils.ClerkId));
            if (clerk is not null && Buildings.DoorNear(clerk.GlobalPosition) is { Kind: "council" } way)
            {
                clerks++;
                var gap = Buildings.DoorGap(clerk.GlobalPosition);
                GD.Print($"{town.Name}'s clerk is {clerk.Npc.Name}");
                Check(gap is > 1.6f and < 3.2f, $"its clerk, {clerk.Npc.Name}, waits beside the council's door and not in it ({gap:0.0} m from the door)");
                p.GlobalPosition = way.Step + Vector3.Up * 0.3f;
                p.Velocity = Vector3.Zero;
                await Frames(3);
                var atDoor = main.NearestForTest()?.Verb;
                Check(atDoor?.StartsWith("go inside") == true, $"on the chamber's step, E opens the door ({atDoor})");
                var away = (clerk.GlobalPosition - way.Step) with { Y = 0 };
                p.GlobalPosition = clerk.GlobalPosition + away.Normalized() * 0.9f + Vector3.Up * 0.3f;
                await Frames(3);
                var byClerk = main.NearestForTest()?.Verb;
                Check(byClerk == $"talk to {clerk.Npc.Name}", $"and beside the clerk, E talks to them ({byClerk})");
            }

            // Put in a wall, they step out of it.
            var house = tree.GetNodesInGroup(Buildings.Group).OfType<Node3D>()
                .Where(n => n.HasMeta("kind") && new Vector2(n.GlobalPosition.X - (float)town.X, n.GlobalPosition.Z - (float)town.Z).Length() < town.Radius + 20)
                .Select(n => n.GlobalPosition with { Y = Mathf.Max((float)w.Height(n.GlobalPosition.X, n.GlobalPosition.Z), City.FloorAt(n.GlobalPosition)) })
                .Cast<Vector3?>().FirstOrDefault(at => Buildings.Inside(tree, at!.Value, 0.15f));
            var someone = folk.FirstOrDefault(x => x.Rounds is null && x != clerk);
            if (house is { } middle && someone is not null)
            {
                var was = someone.GlobalPosition;
                someone.GlobalPosition = middle;
                var stepped = someone.StepOutOfWalls();
                var now = someone.GlobalPosition;
                Check(stepped && !Buildings.Inside(tree, now, 0.3f) && now.DistanceTo(middle) is > 0.5f and < 30, $"{someone.Npc.Name}, put in the middle of a building, steps out to its nearest wall ({now.DistanceTo(middle):0.0} m)");
                Check(!someone.StepOutOfWalls(), "and stays where they stepped to");
                someone.GlobalPosition = was;
                someone.StepOutOfWalls();
                steppedOut++;
            }
        }
        Check(seen >= 30 && clerks >= 2 && steppedOut >= 2, $"{seen} people looked at in {visit.Count} places, {clerks} clerks by their doors, {steppedOut} walked out of walls");
    }
}
