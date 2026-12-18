using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.World.Tests;

/// <summary>The Nine Hells: shut until two Sins are out, nine levels, and the price on the hero's head in Demi-crowns.</summary>
public class HellsTests
{
    [Fact]
    public void The_Rift_opens_when_two_Sins_are_out()
    {
        var city = new CityEconomy();
        Assert.False(Hells.Open(city));
        city.SinsReleased = 1;
        Assert.False(Hells.Open(city));
        Assert.Contains("Only 1", Hells.Shut(city));
        city.SinsReleased = 2;
        Assert.True(Hells.Open(city));
    }

    [Fact]
    public void There_are_nine_and_the_gate_is_crowded_with_colonies()
    {
        Assert.Equal(9, Hells.All.Count);
        Assert.Equal(Enumerable.Range(1, 9), Hells.All.Select(l => l.N));
        Assert.True(Hells.Level(1).Colonies > Hells.All.Skip(1).Max(l => l.Colonies));
        Assert.Equal("the Throne Below", Hells.Level(9).Name);
        Assert.Equal(Hells.Level(9), Hells.Level(40));
    }

    [Fact]
    public void A_stranger_is_hated_but_not_hunted_until_they_draw_blood()
    {
        var b = new HellsBook();
        Assert.Equal(-5, b.Regard);
        Assert.Equal(0, Hells.Bounty(b));
        Assert.False(Hells.Hunted(b));
        Assert.Contains("hated", Hells.Standing(b));
        Assert.Equal(40, Hells.Slain(b, "imp", 1));
        Assert.True(Hells.Hunted(b));
        Assert.Equal(400, Hells.Bounty(b));
        Hells.Slain(b, "hell_warden", 1);
        Assert.Equal(1, b.WardensKilled);
        Assert.Equal(400 + 25_000, Hells.Bounty(b));
        Assert.Contains("25,400 Demi-crowns", Hells.Poster("Ashgrip", b));
        Assert.Equal(-5, b.Regard); // it can't go lower
    }

    [Fact]
    public void A_price_is_paid_off_through_the_Turncoat_or_collected_off_the_fallen()
    {
        var b = new HellsBook { Wanted = 10_000, Demi = 11_999 };
        Assert.Equal(12_000, Hells.BloodPrice(b));
        Assert.Null(Hells.PayBloodPrice(b));
        b.Demi = 12_500;
        Assert.Equal(12_000, Hells.PayBloodPrice(b));
        Assert.Equal(500, b.Demi);
        Assert.False(Hells.Hunted(b));

        var c = new HellsBook { Wanted = 10_000, Demi = 3_000 };
        Assert.Equal(3_000, Hells.Collected(c));
        Assert.Equal(0, c.Demi);
        Assert.Equal(7_000, Hells.Bounty(c));
        c.Demi = 50_000;
        Assert.Equal(7_000, Hells.Collected(c));
        Assert.False(Hells.Hunted(c));
        Assert.Equal(43_000, c.Demi);
        Assert.Equal(0, Hells.Collected(c));
    }

    [Fact]
    public void The_legions_take_anyone_without_a_price_and_musters_raise_them()
    {
        var b = new HellsBook();
        Assert.Null(Hells.WhyNotLegion(b)); // hated, and taken all the same
        Assert.True(Hells.Enlist(b));
        Assert.Equal(LegionRank.Fodder, b.Rank);
        Assert.False(Hells.Enlist(b));
        LegionRank? last = null;
        for (var i = 0; i < Hells.ToWarden; i++)
        {
            var m = Hells.TakeMuster(b);
            Assert.NotNull(m);
            Assert.Equal(Math.Min(9, 1 + i / 2), m!.Level);
            Assert.Null(Hells.TakeMuster(b)); // one at a time
            Assert.Equal((0, null), Hells.Report(b)); // not before it's done
            m.Done = true;
            var demi = b.Demi;
            var (pay, promoted) = Hells.Report(b);
            Assert.True(pay > 0 && b.Demi == demi + pay);
            last = promoted ?? last;
        }
        Assert.Equal(LegionRank.Warden, b.Rank);
        Assert.Equal(LegionRank.Warden, last);
        Assert.Equal(-5 + Hells.ToWarden * Hells.MusterRegard, b.Regard, 6);

        // Blood on their hands: struck off the rolls, and not taken back while the price stands.
        Hells.Slain(b, "imp", 1);
        Assert.Equal(LegionRank.None, b.Rank);
        Assert.Equal(1, b.Dismissals);
        Assert.NotNull(Hells.WhyNotLegion(b));
        b.Demi = 1_000_000;
        Hells.PayBloodPrice(b);
        Assert.True(Hells.Enlist(b));
    }

    [Fact]
    public void Tribute_at_a_colony_s_fire_once_a_day()
    {
        var b = new HellsBook { Demi = 5_000 };
        var id = Hells.ColonyId(1, 0);
        Assert.True(Hells.GiveTribute(b, id, 4));
        Assert.Equal(3_000, b.Demi);
        Assert.Equal(-4.75, b.Regard, 6);
        Assert.False(Hells.GiveTribute(b, id, 4));
        Assert.True(Hells.GiveTribute(b, id, 5));
        Assert.NotNull(Hells.WhyNoTribute(b, id, 6)); // out of coin
        b.Demi = 50_000;
        Hells.Sack(b, 1, 1);
        Assert.NotNull(Hells.WhyNoTribute(b, Hells.ColonyId(1, 1), 6)); // robbed them
        Assert.NotNull(Hells.WhyNoTribute(b, id, 6)); // and a price on them now
    }

    [Fact]
    public void A_hold_of_your_own_costs_more_and_earns_less_while_they_hate_you()
    {
        Assert.True(Hells.HoldCost(1, -5) > Hells.HoldCost(1, 0));
        Assert.True(Hells.HoldCost(1, 5) < Hells.HoldCost(1, 0));
        Assert.True(Hells.HoldCost(9, 0) > Hells.HoldCost(1, 0));
        var b = new HellsBook { Demi = 10 };
        Assert.NotNull(Hells.WhyNoHold(b, 1));
        Assert.Null(Hells.FoundHold(b, 1, "Ashgrip", 10));
        b.Demi = Hells.HoldCost(1, b.Regard) + 7;
        var hold = Hells.FoundHold(b, 1, "Ashgrip", 10);
        Assert.NotNull(hold);
        Assert.Equal(7, b.Demi);
        Assert.Equal(Hells.HoldName("Ashgrip", 1), hold!.Name);
        Assert.NotNull(Hells.WhyNoHold(b, 1)); // one to a level
        Assert.Equal(0, Hells.HoldTakings(hold, b.Regard, 10));
        var hated = Hells.HoldTakings(hold, -5, 13);
        var liked = Hells.HoldTakings(hold, 3, 13);
        Assert.Equal((long)Math.Round(Hells.HoldIncome(1) * 3 * 0.7), hated);
        Assert.True(liked > hated);
        Assert.Equal(Hells.HoldTakings(hold, 0, 10 + Hells.HoldDays), Hells.HoldTakings(hold, 0, 500)); // the box only holds so much
        b.Wanted = 100;
        Assert.Equal(0, Hells.CollectHold(b, hold, 13)); // the wardens sit on it
        b.Wanted = 0;
        Assert.Equal(hated, Hells.CollectHold(b, hold, 13));
        Assert.Equal(7 + hated, b.Demi);
        Assert.Equal(0, Hells.HoldTakings(hold, b.Regard, 13));
    }

    [Fact]
    public void Deeper_demons_carry_more()
    {
        Assert.True(Hells.DemiFrom("demon_grunt", 9) > Hells.DemiFrom("demon_grunt", 1));
        Assert.True(Hells.DemiFrom("hell_warden", 1) > Hells.DemiFrom("demon_grunt", 1));
    }

    [Fact]
    public void A_colony_s_coffers_pay_once()
    {
        var b = new HellsBook();
        var got = Hells.Sack(b, 1, 2);
        Assert.Equal(Hells.Coffers(1, 2), got);
        Assert.Equal(got, b.Demi);
        Assert.Equal(0, Hells.Sack(b, 1, 2));
        Assert.Equal((long)got * Hells.SackTimes, Hells.Bounty(b));
    }

    [Fact]
    public void The_Regent_falls_and_his_throne_stands_empty_a_while()
    {
        var b = new HellsBook();
        Assert.True(Hells.RegentSits(b, 10));
        Hells.RegentDown(b, 10);
        Assert.False(Hells.RegentSits(b, 12));
        Assert.True(Hells.RegentSits(b, 10 + Hells.RegentAway));
        Assert.True(b.Demi >= 250_000);
    }

    [Fact]
    public void The_Turncoat_changes_coin_and_the_deepest_level_is_kept()
    {
        Assert.Equal(100, Hells.CrownsFor(100L * Hells.DemiPerCrown + 5));
        var b = new HellsBook();
        Hells.Reached(b, 3);
        Hells.Reached(b, 2);
        Assert.Equal(3, b.Deepest);
    }

    [Fact]
    public void Colony_names_are_steady()
    {
        Assert.Equal(Hells.ColonyName(1, 3), Hells.ColonyName(1, 3));
        Assert.Equal(6, Enumerable.Range(0, 6).Select(i => Hells.ColonyName(1, i)).Distinct().Count());
    }

    [Fact]
    public void Fourteen_musters_make_a_captain_with_a_platoon()
    {
        var b = new HellsBook();
        Hells.Enlist(b);
        LegionRank? last = null;
        for (var i = 0; i < Hells.ToCaptain; i++)
        {
            Hells.TakeMuster(b)!.Done = true;
            last = Hells.Report(b).Promoted ?? last;
        }
        Assert.Equal(LegionRank.Captain, b.Rank);
        Assert.Equal(LegionRank.Captain, last);
        Assert.True(Hells.Captain(b));
        Assert.True(Hells.Platoon(b, true));
        Assert.False(Hells.Platoon(b, false));
        // Only a captain has one to call up.
        var fodder = new HellsBook();
        Hells.Enlist(fodder);
        Assert.False(Hells.Platoon(fodder, true));
        // Blood spilled: struck off, and the platoon with the rank.
        Hells.Platoon(b, true);
        Hells.Slain(b, "imp", 1);
        Assert.Equal(LegionRank.None, b.Rank);
        Assert.False(b.PlatoonOut);
    }

    [Fact]
    public void The_legion_sends_its_own_on_raids_and_a_captain_says_what_becomes_of_the_town()
    {
        var b = new HellsBook();
        Assert.False(Hells.JoinRaid(b, "raid-1")); // not without the brand
        Hells.Enlist(b);
        Assert.True(Hells.JoinRaid(b, "raid-1", RaidEnd.Tithed));
        Assert.Equal(RaidEnd.Burned, b.RaidOrder); // the order isn't fodder's to give
        Assert.True(Hells.OnRaid(b, "raid-1"));
        Assert.False(Hells.OnRaid(b, "raid-2"));
        var (pay, _) = Hells.RaidDone(b, RaidEnd.Tithed); // nor is the tithe
        Assert.Equal(Hells.RaidPay(new HellsBook { Rank = LegionRank.Fodder }, RaidEnd.Burned), pay);
        Assert.Equal((1, 0, 1, ""), (b.Raids, b.RaidsLed, b.Musters, b.Raid));
        Assert.Equal(Hells.StrangerRegard + Hells.RaidRegard, b.Regard);
        Assert.Equal(pay, b.Demi);

        // Standing orders: every raid that goes, until they say otherwise.
        Hells.JoinRaid(b, Hells.EveryRaid);
        Assert.True(Hells.OnRaid(b, "raid-7"));
        Hells.RaidDone(b, RaidEnd.Burned);
        Assert.True(Hells.OnRaid(b, "raid-8"));
        Assert.Equal(LegionRank.Legionary, b.Rank); // two raids count as two musters

        // A captain: the tithe pays half, and calling it off costs them with the legions.
        var c = new HellsBook { Rank = LegionRank.Captain, Regard = 2 };
        Assert.True(Hells.RaidPay(c, RaidEnd.Burned) > Hells.RaidPay(new HellsBook { Rank = LegionRank.Warden, Regard = 2 }, RaidEnd.Burned));
        Hells.JoinRaid(c, "raid-3", RaidEnd.Tithed);
        Assert.Equal(RaidEnd.Tithed, c.RaidOrder);
        Assert.Equal(Hells.RaidPay(c, RaidEnd.Burned) / 2, Hells.RaidPay(c, RaidEnd.Tithed), 1.0);
        Hells.RaidDone(c, RaidEnd.Tithed);
        Assert.Equal((1, 1, 2 + Hells.TitheRegard), (c.Raids, c.RaidsLed, c.Regard));
        Hells.JoinRaid(c, "raid-4");
        Assert.Equal((0, (LegionRank?)null), Hells.RaidDone(c, RaidEnd.CalledOff));
        Assert.Equal((1, 2 + Hells.TitheRegard + Hells.CalledOffRegard), (c.Raids, c.Regard));
        // A price takes them off the raid with the brand.
        Hells.JoinRaid(c, "raid-5");
        Hells.Slain(c, "imp", 1);
        Assert.False(Hells.OnRaid(c, "raid-5"));
    }

    [Fact]
    public void A_colonys_council_seats_those_the_Hells_think_well_of()
    {
        var b = new HellsBook { Demi = 10_000 };
        var id = Hells.ColonyId(2, 1);
        Assert.Contains("think well of", Hells.WhyNoSeat(b, id));
        b.Regard = Hells.SeatRegard;
        Assert.Contains("paid for in the living", Hells.WhyNoSeat(b, id, apprentices: 0)); // the price is one of their own, given to the fire
        Assert.Null(Hells.WhyNoSeat(b, id, apprentices: 1));
        Assert.True(Hells.TakeSeat(b, id, 5));
        Assert.False(Hells.TakeSeat(b, id, 5));
        Assert.Equal(3, Hells.Council(2, 1).Distinct().Count());
        Assert.Equal(Hells.Council(2, 1), Hells.Council(2, 1));

        // A share of the tithe each day, a month of it kept by at most.
        Assert.Equal(0, Hells.SeatOwed(b, 2, 1, 5));
        Assert.Equal(3L * Hells.SeatShare(2, 1), Hells.SeatOwed(b, 2, 1, 8));
        Assert.Equal((long)Hells.SeatDays * Hells.SeatShare(2, 1), Hells.SeatOwed(b, 2, 1, 500));
        var had = b.Demi;
        Assert.Equal(3L * Hells.SeatShare(2, 1), Hells.DrawSeat(b, 2, 1, 8));
        Assert.Equal(had + 3L * Hells.SeatShare(2, 1), b.Demi);
        Assert.Equal(0, Hells.DrawSeat(b, 2, 1, 8));

        // The council speaks for its own: no coin in the fire for it.
        had = b.Demi;
        var regard = b.Regard;
        Assert.True(Hells.GiveTribute(b, id, 8));
        Assert.Equal((had, regard + Hells.TributeRegard), (b.Demi, b.Regard));

        // Blood: every council strikes the name.
        Hells.Slain(b, "imp", 1);
        Assert.Empty(b.Seats);
        Assert.Contains("price", Hells.WhyNoSeat(b, id));
    }
}
