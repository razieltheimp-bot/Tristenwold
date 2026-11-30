using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

public partial class SelfTest
{
    /// <summary>
    /// The places under the world: a barrow's door and the two rooms of its tomb, its draugr down there with their
    /// overlord in the back, a fetch quest's urn laid on the sarcophagus, a cleared tomb that stays cleared; the four
    /// bigger dungeons, each with its rooms, its master and its chest; and the pack's materials as pictures with counts.
    /// </summary>
    async Task DungeonsTest()
    {
        var (p, w, journal) = (main.PlayerNode, main.World, main.Journal);
        foreach (var c in p.Companions().ToList()) c.QueueFree();
        p.Stats.Heal(10_000);

        // A barrow: a door in its mound, and nobody about outside.
        var barrow = w.SitesNear(0, 0, 5000)
            .Where(s => s.Kind == SettlementKind.Barrow && Dungeons.Of(w, s) == DungeonKind.Tomb && s.Lair!.BossKindId is not null)
            .MinBy(s => s.DistanceTo(0, 0))!;
        var (dx, dz) = Dungeons.Door(barrow, DungeonKind.Tomb);
        await Teleport(new Vector3((float)dx, 0, (float)dz + 1.8f));
        await Until(() => main.PlacesNode.IsBuilt(barrow.Id), 5);
        await Frames(10);
        Check(main.PlacesNode.IsBuilt(barrow.Id) && !main.Enemies().Any(e => e.SiteId == barrow.Id && e.State != EnemyState.Dead), $"at {barrow.Name}, nobody stands about outside: its draugr keep to the tomb");
        var act = main.DungeonActionForTest(p.GlobalPosition);
        Check(act is { } door && door.Verb.Contains("barrow"), $"a stone door in its mound: E to {act?.Verb}");

        // A job to fetch something from it: it's below, not on the grass.
        var fetch = new Quest("selftest:barrow#q", QuestKind.Fetch, $"An urn from {barrow.Name}", "Bring me the urn.", "selftest:giver", "Old Morwen", "city:tristinwold", "Tristinwold",
            0, 0, barrow.Id, barrow.Name, barrow.X, barrow.Z, 40, Item: "an urn of grave-dust");
        main.Accept(fetch);
        await Frames(10);
        Check(!main.PlacesNode.Pickups.Any(i => i.QuestId == fetch.Id), "the urn isn't left lying out on the grass");

        // Down into it: two low rooms, the draugr in them, the overlord in the back.
        act!.Value.Act();
        await Frames(15);
        var tomb = main.IndoorsNode;
        Check(tomb is { Kind: "barrow" } && tomb.Maze is { } maze && maze.Rooms.Count is 1 or 2, $"down in the tomb: {string.Join(", ", tomb?.Maze?.Rooms.Select(r => r.Id) ?? [])}");
        var rooms = tomb!.Maze!.Rooms.ToDictionary(r => r.Id);
        var (ante, anteSize) = tomb.RoomSpan(rooms["ante"]);
        var (burial, burialSize) = tomb.RoomSpan(rooms["burial"]);
        bool In(Vector3 at, Vector3 middle, Vector2 size) => Math.Abs(at.X - middle.X) <= size.X / 2 && Math.Abs(at.Z - middle.Z) <= size.Y / 2;
        Check(In(p.GlobalPosition, ante, anteSize), "the way in comes down into the antechamber");
        var foes = main.DungeonFoes.ToList();
        Check(foes.Count == barrow.Lair!.Total && foes.All(f => f.SiteId == barrow.Id), $"{barrow.Name}'s own dead are down here: {string.Join(", ", foes.Select(f => f.Stats.Name))}");
        Check(main.DungeonBoss is { } lord && lord.Kind.Id == "draugr_overlord" && In(lord.GlobalPosition, burial, burialSize), $"and the overlord waits in the burial chamber at the back ({main.DungeonBoss?.Stats.Name})");
        Check(foes.Any(f => In(f.GlobalPosition, ante, anteSize)), "with some of them in the antechamber");
        var urn = main.DungeonPickupsForTest.FirstOrDefault(i => i.QuestId == fetch.Id);
        Check(urn is not null && In(urn.GlobalPosition, burial, burialSize) && urn.GlobalPosition.Y > Indoors.StageAt.Y + 0.8f, "the urn is laid on the sarcophagus in the burial chamber");
        p.GlobalPosition = urn!.GlobalPosition with { Y = Indoors.StageAt.Y + 0.3f } + new Vector3(0, 0, 1.6f);
        await Frames(3);
        main.PickUp(urn);
        Check(journal.Get(fetch.Id) is { Stage: QuestStage.Return }, $"found {fetch.Item}");

        // Cleared: quiet, the chest at the back opened, and it stays quiet when you come back.
        foreach (var f in foes.Where(IsInstanceValid)) f.TakeHit(1e7, DamageKind.Sun, AttackKind.Spell, false, p);
        await Until(() => main.DungeonCleared(barrow.Id), 5);
        Check(main.DungeonCleared(barrow.Id), "the tomb is cleared, and the company remembers it");
        var purse = p.Crowns;
        p.GlobalPosition = tomb.HoardAt!.Value + new Vector3(0, 0.3f, 0.8f);
        await Frames(3);
        var chest = main.DungeonActionForTest(p.GlobalPosition);
        chest?.Act();
        Check(chest is { Verb: "open the chest" } && p.Crowns > purse && main.DungeonActionForTest(p.GlobalPosition) is null, $"grave goods in the chest ({p.Crowns - purse} crowns), and only once");
        p.GlobalPosition = tomb.WayOut + new Vector3(0, 0.3f, -0.6f);
        await Frames(3);
        main.GoOutsideForTest();
        await Frames(10);
        Check(main.IndoorsNode is null && new Vector2(p.GlobalPosition.X - (float)dx, p.GlobalPosition.Z - (float)dz).Length() < 4, "back up, in front of the barrow's door");
        main.EnterDungeon(barrow);
        await Frames(10);
        Check(main.IndoorsNode is { Kind: "barrow" } && main.DungeonFoes.Count == 0, "and it stays quiet a few days");
        main.GoOutsideForTest();
        await Frames(5);
        journal.Abandon(fetch.Id);

        // The bigger places: rooms joined by passages, keepers in them, the master at the end with a chest.
        foreach (var kind in new[] { DungeonKind.Catacombs, DungeonKind.Hideout, DungeonKind.Warren, DungeonKind.DwarfHall })
        {
            var site = w.SitesNear(0, 0, 9000).Where(s => Dungeons.Of(w, s) == kind).MinBy(s => s.DistanceTo(0, 0))!;
            main.EnterDungeon(site);
            await Frames(15);
            var room = main.IndoorsNode;
            var all = room?.Maze?.Rooms ?? [];
            Check(room is not null && room.Kind == Dungeons.Indoor(kind) && all.Count is >= 4 and <= 8, $"{Dungeons.Called(kind)} under {site.Name} ({site.What}): {all.Count} rooms ({string.Join(", ", all.Select(r => r.Id))})");
            var boss = main.DungeonBoss;
            var (end, endSize) = room!.RoomSpan(all.First(r => r.Id == "boss"));
            Check(boss is not null && boss.Kind.Id == Dungeons.Roster(kind).Boss && In(boss.GlobalPosition, end, endSize), $"its master, the {boss?.Stats.Name}, in the room at the end");
            Check(main.DungeonFoes.Count >= all.Count && room.HoardAt is { } hoard && In(hoard, end, endSize), $"{main.DungeonFoes.Count} keep it, and a chest waits at the end");
            p.GlobalPosition = room.HoardAt!.Value + new Vector3(0, 0.3f, 0.8f);
            await Frames(3);
            var shut = p.Crowns;
            main.DungeonActionForTest(p.GlobalPosition)?.Act();
            Check(p.Crowns == shut, "it won't open with its master still standing");
            main.GoOutsideForTest();
            await Frames(5);
            Check(main.DungeonFoes.Count == 0, "and they're put away when you go back up");
        }

        // The pack: what's not gear is pictures, each with its count.
        var pack = p.Pack;
        var stock = new (string Id, int N)[] { ("iron_ore", 5), ("gold_ore", 2), ("pine_log", 3), ("oak_log", 4), ("iron_ingot", 2), ("silver_ingot", 1), ("bread", 2), ("healing_draught", 3) };
        foreach (var (id, n) in stock) pack.Add(id, n);
        main.ShowPack();
        await Frames(5);
        var tiles = main.HudNode.PackTiles;
        foreach (var (id, n) in stock)
        {
            var tile = tiles.FirstOrDefault(t => (string)t.GetMeta("item") == id);
            var label = tile?.GetChildren().OfType<Label>().FirstOrDefault()?.Text;
            Check(tile is not null && tile.Icon is { } icon && icon.GetWidth() == ItemIcons.Size && (int)tile.GetMeta("count") == pack.Count(id) && (pack.Count(id) == 1 ? label == "" : label == pack.Count(id).ToString()) && tile.TooltipText.StartsWith(Items.Count(id, pack.Count(id))),
                $"{Items.Count(id, pack.Count(id))}: a picture with its count ({label})");
        }
        var drawn = new[] { "iron_ore", "gold_ore", "pine_log", "oak_log", "iron_ingot", "silver_ingot" }.Select(id => Convert.ToBase64String(ItemIcons.Draw(ItemLooks.Of(Items.Get(id)!)).GetImage().GetData())).ToList();
        Check(drawn.Distinct().Count() == drawn.Count, "ore, logs and bars each drawn as themselves, in their own colours");
        Check(main.HudNode.PackTitles.Contains("Materials") && main.HudNode.PackLines.Contains(Items.Count("iron_ore", pack.Count("iron_ore"))), "under the pack's headings, as before");
        foreach (var (id, n) in stock) pack.Take(id, n);
        main.HudNode.EndTalk();
    }
}
