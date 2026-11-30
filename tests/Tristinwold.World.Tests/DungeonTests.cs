using Tristinwold.Gameplay;
using Tristinwold.World;
using Xunit.Abstractions;

namespace Tristinwold.World.Tests;

public class DungeonTests(ITestOutputHelper output)
{
    static readonly WorldGen World = WorldGen.Default;

    static List<Settlement> Sites(double radius) => World.SitesNear(0, 0, radius).ToList();

    [Fact]
    public void Every_barrow_has_a_way_down_and_the_bigger_dungeons_sit_at_some_existing_sites()
    {
        var sites = Sites(5000);
        var barrows = sites.Where(s => s.Kind == SettlementKind.Barrow).ToList();
        Assert.NotEmpty(barrows);
        Assert.All(barrows, b => Assert.True(Dungeons.Of(World, b) is DungeonKind.Tomb or DungeonKind.Catacombs));
        Assert.All(barrows.Where(b => WorldGen.LevelAt(b.X, b.Z) < Dungeons.CatacombLevel), b => Assert.Equal(DungeonKind.Tomb, Dungeons.Of(World, b)));
        foreach (var kind in Enum.GetValues<DungeonKind>())
        {
            var at = sites.Where(s => Dungeons.Of(World, s) == kind).ToList();
            output.WriteLine($"{kind}: {at.Count} ({string.Join(", ", at.Take(3).Select(s => $"{s.Name} {s.What}"))})");
            Assert.NotEmpty(at);
        }
        // Only some camps and dens, and never a town, a farm or an inn.
        var camps = sites.Where(s => s.Kind == SettlementKind.BanditCamp).ToList();
        Assert.InRange(camps.Count(s => Dungeons.Of(World, s) is not null) / (double)camps.Count, 0.2, 0.6);
        Assert.All(sites.Where(s => s.Kind is not (SettlementKind.Barrow or SettlementKind.BanditCamp or SettlementKind.Den or SettlementKind.Mine)), s => Assert.Null(Dungeons.Of(World, s)));
        Assert.All(World.CitiesNear(0, 0, 5000), s => Assert.Null(Dungeons.Of(World, s)));
    }

    [Fact]
    public void Where_the_dungeons_are_comes_from_the_seed_alone()
    {
        var other = new WorldGen(seed: World.Seed);
        foreach (var s in Sites(3000))
            Assert.Equal(Dungeons.Of(World, s), Dungeons.Of(other, other.Find(s.Id)!));
        // The places themselves are where they always were: a dungeon adds nothing to the map.
        Assert.Equal(Sites(3000).Select(s => s.Id), other.SitesNear(0, 0, 3000).Select(s => s.Id));
    }

    [Fact]
    public void A_barrow_tomb_is_two_rooms_with_its_draugr_and_the_overlord_in_the_back()
    {
        var barrow = Sites(5000).First(s => s.Kind == SettlementKind.Barrow && s.Lair!.BossKindId is not null && Dungeons.Of(World, s) == DungeonKind.Tomb);
        var lay = Dungeons.Lay(DungeonKind.Tomb, Dungeons.Seed(barrow));
        Assert.Equal(["ante", "burial"], lay.Rooms.Select(r => r.Id));
        Assert.True(lay.Maze.Steps((2, 5), (2, 0)) > 0, "the burial chamber is through the antechamber");
        var foes = Dungeons.Foes(DungeonKind.Tomb, barrow, lay.Sides, Dungeons.Seed(barrow));
        Assert.Equal(barrow.Lair!.Total, foes.Count);
        Assert.Contains(foes, f => f.Boss && f.KindId == "draugr_overlord" && f.Room == "burial");
        Assert.All(foes, f => Assert.Contains(f.Room, new[] { "ante", "burial" }));
        Assert.Contains(foes, f => f.Room == "ante");
    }

    [Theory]
    [InlineData(DungeonKind.Catacombs)]
    [InlineData(DungeonKind.Hideout)]
    [InlineData(DungeonKind.Warren)]
    [InlineData(DungeonKind.DwarfHall)]
    public void The_bigger_dungeons_are_four_to_eight_rooms_joined_by_passages_with_a_master_at_the_end(DungeonKind kind)
    {
        var site = Sites(6000).First(s => Dungeons.Of(World, s) == kind);
        for (var seed = 0; seed < 60; seed++)
        {
            var lay = Dungeons.Lay(kind, seed * 7919 + 13);
            var p = lay.Plan;
            Assert.InRange(lay.Rooms.Count, 4, 8);
            Assert.Equal("door", lay.Rooms[0].Id);
            Assert.Equal("boss", lay.Rooms[^1].Id);
            // The way in is where you come down (the middle of the near wall), and every room can be walked to from it.
            Assert.Equal("door", lay.Maze.RoomAt(p.Cols / 2, p.Rows - 1)?.Id);
            foreach (var room in lay.Rooms)
                Assert.True(lay.Maze.Steps((p.Cols / 2, p.Rows - 1), (room.Col, room.Row)) >= 0, $"{kind} {seed}: {room.Id} can't be reached");
            // There are passages, not just rooms.
            Assert.Contains(Enumerable.Range(0, p.Cols).SelectMany(c => Enumerable.Range(0, p.Rows).Select(r => (c, r))), cr => lay.Maze.RoomAt(cr.c, cr.r) is null);
            Assert.True(p.Roof > 0 && p.Roof < p.High);
            var foes = Dungeons.Foes(kind, site, lay.Sides, seed);
            Assert.Single(foes, f => f.Boss);
            Assert.Equal("boss", foes.Single(f => f.Boss).Room);
            Assert.DoesNotContain(foes, f => f.Room == "door");
            Assert.All(lay.Sides, r => Assert.InRange(foes.Count(f => f.Room == r.Id), 2, 3));
            Assert.All(foes, f => Assert.Equal(f.KindId, Bestiary.Get(f.KindId).Id));
        }
        var (crowns, items) = Dungeons.Hoard(kind, 6);
        Assert.True(crowns > 0 && items.Length > 0);
        Assert.All(items, i => Assert.NotNull(Items.Get(i.Id)));
    }

    [Fact]
    public void Catacombs_under_a_barrow_take_the_barrows_own_dead_down_with_them()
    {
        var barrow = Sites(6000).First(s => Dungeons.Of(World, s) == DungeonKind.Catacombs);
        var lay = Dungeons.Lay(DungeonKind.Catacombs, Dungeons.Seed(barrow));
        var foes = Dungeons.Foes(DungeonKind.Catacombs, barrow, lay.Sides, Dungeons.Seed(barrow));
        Assert.True(foes.Count(f => f.KindId == barrow.Lair!.KindId) >= barrow.Lair!.Count);
        Assert.Equal("draugr_overlord", foes.Single(f => f.Boss).KindId);
    }

    [Fact]
    public void Most_fetch_quests_with_a_barrow_nearby_go_to_it_and_the_rest_are_as_they_were()
    {
        var (withBarrow, toBarrow, without, total) = (0, 0, 0, 0);
        foreach (var home in World.SettlementsNear(0, 0, 4000).Where(s => !s.Hostile))
            foreach (var npc in World.PeopleOf(home))
            {
                if (Quests.For(World, npc) is not { Kind: QuestKind.Fetch } q) continue;
                total++;
                var lairs = World.SitesNear(home.X, home.Z, 1600).Where(s => s.Hostile).OrderBy(s => s.DistanceTo(home.X, home.Z)).Take(4).ToList();
                Assert.Contains(lairs, l => l.Id == q.TargetId);
                if (lairs.Any(l => l.Kind == SettlementKind.Barrow))
                {
                    withBarrow++;
                    if (World.Find(q.TargetId)!.Kind == SettlementKind.Barrow) toBarrow++;
                }
                else without++;
            }
        output.WriteLine($"{total} fetch quests; {withBarrow} with a barrow near, {toBarrow} of them going to it; {without} with none");
        Assert.True(withBarrow > 20);
        Assert.InRange(toBarrow / (double)withBarrow, 0.6, 0.97); // most (some givers have only barrows about them)
    }

    [Fact]
    public void A_fetch_site_is_chosen_by_the_dice_of_the_giver()
    {
        var sites = Sites(4000);
        var barrow = sites.First(s => s.Kind == SettlementKind.Barrow);
        var camp = sites.First(s => s.Kind == SettlementKind.BanditCamp);
        var den = sites.First(s => s.Kind == SettlementKind.Den);
        // No barrow: whatever was picked.
        Assert.Equal(camp, Dungeons.FetchSite(World.Seed, "anyone", [camp, den], camp));
        // With one: the same answer for the same giver, every time, and never somewhere not on the list.
        var givers = Enumerable.Range(0, 400).Select(i => $"npc-{i}").ToList();
        var picks = givers.Select(g => Dungeons.FetchSite(World.Seed, g, [den, barrow, camp], den)).ToList();
        Assert.Equal(picks, givers.Select(g => Dungeons.FetchSite(World.Seed, g, [den, barrow, camp], den)));
        Assert.InRange(picks.Count(p => p == barrow) / 400.0, 0.62, 0.78);
        Assert.All(picks, p => Assert.Contains(p, new[] { den, barrow }));
        // A pick that was a barrow but lost the throw goes to another lair, so the share holds.
        Assert.All(givers.Select(g => Dungeons.FetchSite(World.Seed, g, [barrow, den], barrow)), p => Assert.Contains(p, new[] { den, barrow }));
    }

    [Fact]
    public void Doors_stand_inside_their_place_and_clears_are_kept_for_a_few_days()
    {
        foreach (var s in Sites(6000))
            if (Dungeons.Of(World, s) is { } k)
            {
                var (x, z) = Dungeons.Door(s, k);
                Assert.InRange(s.DistanceTo(x, z), 2, s.Radius);
                Assert.Equal(k, Dungeons.FromIndoor(Dungeons.Indoor(k)));
            }
        Assert.Equal(Dungeons.ClearedKey("s:1:2", 9), Dungeons.ClearedKey("s:1:2", 11));
        Assert.NotEqual(Dungeons.ClearedKey("s:1:2", 11), Dungeons.ClearedKey("s:1:2", 12));
    }

    [Fact]
    public void Clear_out_quests_say_where_the_work_is()
    {
        var slays = World.SettlementsNear(0, 0, 4000).Where(s => !s.Hostile).SelectMany(World.PeopleOf)
            .Select(n => Quests.For(World, n)).OfType<Quest>().Where(q => q.Kind == QuestKind.Slay).ToList();
        var below = slays.Where(q => Dungeons.Of(World, World.Find(q.TargetId)!) is not null).ToList();
        Assert.NotEmpty(below);
        Assert.All(below, q => Assert.True(q.Pitch.Contains("barrow") || q.Pitch.Contains("cellars") || q.Pitch.Contains("warren") || q.Pitch.Contains("catacombs"), q.Pitch));
        Assert.All(slays, q => Assert.Equal(World.Find(q.TargetId)!.Lair!.Total, q.Count));
    }

    [Fact]
    public void Every_item_has_a_shape_for_its_picture()
    {
        foreach (var item in Items.All.Where(i => !i.Wearable))
            Assert.NotEqual(ItemShape.Thing, ItemLooks.Of(item).Shape);
        Assert.Equal(ItemShape.Ore, ItemLooks.Of(Items.Get("iron_ore")!).Shape);
        Assert.Equal(ItemShape.Ingot, ItemLooks.Of(Items.Get("gold_ingot")!).Shape);
        Assert.Equal(ItemShape.Log, ItemLooks.Of(Items.Get("yew_log")!).Shape);
        Assert.NotEqual(ItemLooks.Of(Items.Get("pine_log")!).Colour, ItemLooks.Of(Items.Get("oak_log")!).Colour);
        Assert.NotEqual(ItemLooks.Of(Items.Get("iron_ore")!).Colour, ItemLooks.Of(Items.Get("gold_ore")!).Colour);
        Assert.Equal(ItemShape.Potion, ItemLooks.Of(Items.Get("healing_draught")!).Shape);
        Assert.Equal(ItemShape.Herb, ItemLooks.Of(Items.Get("emberleaf")!).Shape);
    }
}
