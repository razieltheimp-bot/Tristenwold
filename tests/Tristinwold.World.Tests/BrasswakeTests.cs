using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;
using Xunit;

namespace Tristinwold.World.Tests;

public class BrasswakeTests
{
    [Fact]
    public void It_lies_out_in_the_open_sea_clear_of_the_land_and_every_island()
    {
        // Her whole hull and a good way round it: deep open water, and no island anywhere near her.
        for (var dx = -Brasswake.HullWide - 300; dx <= Brasswake.HullWide + 300; dx += 20)
            for (var dz = -Brasswake.HullLong - 300; dz <= Brasswake.HullLong + 300; dz += 20)
            {
                var (x, z) = (Brasswake.X + dx, Brasswake.Z + dz);
                Assert.True(Northwood.Sea(x, z) > 0.95, $"open sea at ({x}, {z})");
                Assert.Equal(0, Northwood.Island(x, z));
            }
        Assert.Equal((Brasswake.X, Brasswake.Z), Brasswake.Where(12345));
        Assert.True(Brasswake.OverHull(Brasswake.X, Brasswake.Z) && Brasswake.Blocks(Brasswake.X + 60, Brasswake.Z));
        Assert.False(Brasswake.Blocks(Brasswake.X + 200, Brasswake.Z) || Brasswake.Blocks(Brasswake.Berth.X, Brasswake.Berth.Z));
    }

    [Fact]
    public void How_far_out_it_is_is_how_far_it_lies_from_tristinwold()
    {
        var far = Math.Sqrt(Brasswake.X * Brasswake.X + Brasswake.Z * Brasswake.Z);
        Assert.InRange(far, 2000, 4400); // out of sight of the harbour, and a few minutes' sailing
        Assert.Equal(2, Brasswake.Leagues(0));
        Assert.Equal(Brasswake.Leagues(0), Brasswake.Leagues(99999));
    }

    [Fact]
    public void The_packet_sails_real_water_all_the_way_from_the_north_pier_to_the_strangers_dock()
    {
        var w = WorldGen.Default;
        var length = Brasswake.CourseLength;
        Assert.InRange(length, 3000, 4500);
        for (var m = 0.0; m <= length; m += 5)
        {
            var (x, z, _) = Brasswake.Along(m, home: false);
            Assert.True(w.Height(x, z) < WorldGen.WaterLevel - 2, $"deep enough at {m:0} m ({x:0}, {z:0}): {w.Height(x, z):0.0}");
            Assert.False(Brasswake.Blocks(x, z), $"clear of her rock and her dock at {m:0} m ({x:0}, {z:0})");
        }
        Assert.Equal(Brasswake.Course[0], (Brasswake.Along(0, false).X, Brasswake.Along(0, false).Z));
        Assert.Equal(Brasswake.Berth, (Brasswake.Along(length, false).X, Brasswake.Along(length, false).Z));
        Assert.Equal(Brasswake.Berth, (Brasswake.Along(0, true).X, Brasswake.Along(0, true).Z));
        var (hx, hz, heading) = Brasswake.Along(10, true);
        Assert.True(hx > Brasswake.Berth.X && Math.Abs(heading - Math.PI / 2) < 0.01, "homeward she stands off east, away from the dock");
    }

    [Fact]
    public void Anyone_can_ship_out_to_it_and_the_company_pays_its_own_for_the_run()
    {
        var passenger = new SeaBook();
        var v = passenger.SeekIsle(10)!;
        Assert.Equal(Brasswake.Port, v.Port);
        Assert.Equal(0, v.Pay);
        Assert.Null(passenger.SeekIsle(10)); // already at sea
        Assert.True(new SeaBook { Rank = SeaRank.Bosun }.SeekIsle(10)!.Pay > 0);
    }

    [Fact]
    public void It_is_a_trade_route_with_a_market_of_its_own()
    {
        var sea = new SeaBook();
        var port = Seas.Get(Brasswake.Market.Id)!;
        Assert.Equal(Brasswake.Market, port);
        Assert.Contains(Good.Timber, sea.Market(port, 1).Wants);
        Assert.Contains(Good.Iron, sea.Market(port, 1).Makes);
    }

    [Fact]
    public void Reaching_it_charts_nothing()
    {
        var sea = new SeaBook();
        sea.SeekIsle(0);
        Assert.True(sea.Arrive());
        Assert.Empty(sea.Charted);
    }

    [Fact]
    public void A_ship_at_the_dock_can_cast_off_for_home_and_only_then()
    {
        var sea = new SeaBook();
        Assert.Null(sea.SailFromIsle(0));
        sea.Isle.Berthed = true;
        var v = sea.SailFromIsle(0)!;
        Assert.True(v.Homeward && !sea.Isle.Berthed);
        Assert.Equal((0, (SeaRank?)null), sea.Home(1));
    }

    [Fact]
    public void Aboard_the_work_pays_in_crowns_and_makes_a_citizen_of_you()
    {
        var isle = new IsleBook();
        isle.Board();
        Assert.Equal(IsleRank.Guest, isle.Rank);
        var ranks = new List<IsleRank>();
        for (var i = 0; i < 100; i++)
            if (isle.Vent(i % IsleBook.Valves == IsleBook.Valves - 1).Made is { } r) ranks.Add(r);
        Assert.Equal([IsleRank.Hand, IsleRank.Citizen], ranks);
        Assert.True(isle.MaySummon);
        Assert.True(isle.Shifts > 0);
    }

    [Fact]
    public void Crowns_buy_their_wares_and_a_pilots_licence()
    {
        var isle = new IsleBook();
        var purse = 100;
        Assert.False(isle.Buy("iron_ore", ref purse));
        Assert.False(isle.Buy("aether_gauntlet", ref purse));
        Assert.True(isle.Buy("steamweave_coat", ref purse));
        Assert.Equal(10, purse);
        Assert.False(isle.LearnToFly(ref purse));
        purse = IsleBook.Licence;
        Assert.True(isle.LearnToFly(ref purse));
        Assert.False(isle.LearnToFly(ref purse));
        Assert.Equal(0, purse);
    }

    [Fact]
    public void An_old_save_in_marks_is_changed_into_crowns_once()
    {
        var old = System.Text.Json.JsonSerializer.Deserialize<IsleBook>("{\"Marks\":12,\"Earned\":40,\"Rank\":2}")!;
        Assert.Equal(12 * IsleBook.MarkInCrowns, old.ChangeMarks());
        Assert.Equal((0, 40 * IsleBook.MarkInCrowns), (old.Marks, old.Earned));
        Assert.Equal(0, old.ChangeMarks()); // once
        var fresh = new IsleBook();
        fresh.Vent(false);
        Assert.Equal(0, fresh.ChangeMarks());
        Assert.Equal(IsleBook.VentPay, fresh.Earned);
    }

    [Fact]
    public void Everything_they_make_exists_is_bound_and_is_known_for_theirs()
    {
        foreach (var (id, price) in Brasswake.Wares)
        {
            Assert.True(price > 0);
            Assert.True(Items.Get(id) is { Bound: true }, id);
            Assert.True(Brasswake.Made(id));
        }
        Assert.False(Brasswake.Made("steel_greatsword"));
    }

    [Fact]
    public void Nothing_they_make_leaves_the_island()
    {
        var (sea, pack) = (new SeaBook(), new Pack());
        pack.Add("aether_gauntlet");
        pack.Add("steamweave_coat");
        pack.Add("steel_greatsword");
        pack.Equip("aether_gauntlet");
        sea.Isle.Aboard = true;
        var left = sea.LeaveIsle(pack);
        Assert.Equal(2, left);
        Assert.False(sea.Isle.Aboard);
        Assert.Equal(0, pack.Count("aether_gauntlet"));
        Assert.Equal(0, pack.Count("steamweave_coat"));
        Assert.Equal(1, pack.Count("steel_greatsword"));
        Assert.Null(pack.WornIn(Slot.Weapon));
        Assert.Equal(2, sea.Isle.Locker.Count);

        sea.BackOnIsle(pack);
        Assert.Equal(1, pack.Count("aether_gauntlet"));
        Assert.Equal(1, pack.Count("steamweave_coat"));
        Assert.Empty(sea.Isle.Locker);
    }

    [Fact]
    public void The_island_survives_a_save()
    {
        var sea = new SeaBook { Isle = { Rank = IsleRank.Hand, Marks = 7, Aboard = true, Pilot = true, Locker = ["orrery_ring"], Berthed = true } };
        var copy = System.Text.Json.JsonSerializer.Deserialize<SeaBook>(System.Text.Json.JsonSerializer.Serialize(sea))!;
        Assert.Equal((IsleRank.Hand, 7, true, true), (copy.Isle.Rank, copy.Isle.Marks, copy.Isle.Aboard, copy.Isle.Pilot));
        Assert.Equal(["orrery_ring"], copy.Isle.Locker);
        Assert.True(copy.Isle.Berthed);
    }

    [Fact]
    public void Anyone_let_aboard_can_sign_on_with_the_air_crews_once()
    {
        var isle = new IsleBook();
        Assert.False(isle.Enlist());
        isle.Board();
        Assert.True(isle.Enlist());
        Assert.False(isle.Enlist());
        Assert.Equal(AirRank.Hand, isle.Air);
        Assert.False(isle.TakesTheWheel);
    }

    [Fact]
    public void Patrols_and_kills_make_a_hand_into_a_skipper_and_only_a_won_patrol_counts()
    {
        var isle = new IsleBook { Air = AirRank.Hand, Rank = IsleRank.Guest };
        var raid = Brasswake.Raids[0];
        Assert.Null(isle.Sortie(raid, won: false).Air);
        Assert.Equal(0, isle.Sorties);
        var ranks = new List<AirRank>();
        for (var i = 0; i < 12; i++)
        {
            isle.AirKills += 2;
            if (isle.Sortie(raid, won: true).Air is { } r) ranks.Add(r);
        }
        Assert.Equal([AirRank.Gunner, AirRank.Helmsman, AirRank.Skipper], ranks);
        Assert.True(isle.TakesTheWheel);
        Assert.True(isle.GunPower > 1);
    }

    [Fact]
    public void No_rank_comes_without_the_kills_to_back_it()
    {
        var isle = new IsleBook { Air = AirRank.Gunner, Rank = IsleRank.Guest, Sorties = 20 };
        Assert.Null(isle.Sortie(Brasswake.Raids[0], won: true).Air);
        Assert.Equal(AirRank.Gunner, isle.Air);
    }

    [Fact]
    public void A_patrol_pays_better_won_than_lost_and_better_for_a_skipper_and_it_all_counts_toward_citizen()
    {
        var raid = Brasswake.Raids[1];
        var (hand, skipper) = (new IsleBook { Air = AirRank.Hand }, new IsleBook { Air = AirRank.Skipper });
        var won = hand.Sortie(raid, true).Pay;
        Assert.True(won > new IsleBook { Air = AirRank.Hand }.Sortie(raid, false).Pay);
        Assert.True(skipper.Sortie(raid, true).Pay > won);
        Assert.Equal(won, hand.Earned);
        var guest = new IsleBook { Rank = IsleRank.Guest, Air = AirRank.Hand, Earned = IsleBook.ToHand - 1 };
        Assert.Equal(IsleRank.Hand, guest.Sortie(raid, true).Isle);
    }

    [Fact]
    public void Nothing_worse_comes_at_a_crew_than_it_has_been_trusted_with()
    {
        for (var i = 0; i < 300; i++)
        {
            var rng = new Rng((ulong)i + 1);
            Assert.True(Brasswake.RaidFor(AirRank.None, rng).From <= AirRank.Hand);
            Assert.True(Brasswake.RaidFor(AirRank.Hand, rng).From <= AirRank.Hand);
            Assert.True(Brasswake.RaidFor(AirRank.Gunner, rng).From <= AirRank.Gunner);
        }
        Assert.Contains(Enumerable.Range(0, 300), i => Brasswake.RaidFor(AirRank.Skipper, new Rng((ulong)i + 1)).Id == "rift");
    }

    [Fact]
    public void Everything_in_a_raid_is_a_real_creature_and_dragons_that_mind_their_own_business_stay_out_of_it()
    {
        foreach (var raid in Brasswake.Raids)
            foreach (var (kind, n, _) in raid.Foes)
            {
                Assert.True(n > 0);
                Assert.Equal(kind, Bestiary.Get(kind).Id);
                Assert.True(raid.Riders || !Bestiary.Get(kind).Wary, kind);
            }
    }
}
