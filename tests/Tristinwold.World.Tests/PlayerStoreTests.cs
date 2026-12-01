using Tristinwold.Gameplay;

namespace Tristinwold.World.Tests;

public class PlayerStoreTests
{
    static PlayerStore Shop()
    {
        var h = new House { Owned = true, Built = Housing.Stages.Count, IsHome = true, Till = 100 };
        h.Furniture.Add("shop_counter");
        h.Chest["iron_ingot"] = 3;
        h.ForSale.Add("iron_ingot");
        h.Buying.Add("coal");
        return new PlayerStore { Owner = "Joe", Name = "Joe's Shop", Workers = 1, House = h };
    }

    [Fact]
    public void A_players_shop_beats_any_local_shop_by_a_crown_each_way()
    {
        var c = CityEconomy.Start(5);
        var iron = Items.Get("iron_ingot")!;
        Assert.Equal(c.Price(iron) - 1, c.StorePrice(iron));
        Assert.Equal(c.Offer(iron) + 1, c.StoreOffer(iron));
        Assert.Equal(iron.Value - 1, Homestead.SellsFor("iron_ingot"));
    }

    [Fact]
    public void Nothing_can_be_bought_from_a_shop_and_sold_straight_back_for_more()
    {
        var c = CityEconomy.Start(5);
        foreach (var item in Items.All) Assert.True(c.StoreOffer(item) <= c.StorePrice(item), item.Id);
    }

    [Fact]
    public void A_visitor_trades_at_the_counter_with_the_owner_away()
    {
        var c = CityEconomy.Start(5);
        Assert.True(c.Apply(CityAction.StoreSet(Shop())));
        Assert.True(c.Apply(CityAction.StoreBuy("Joe", "iron_ingot", 20)));
        Assert.Equal(2, c.StoreOf("Joe")!.House.Chest["iron_ingot"]);
        Assert.Equal(120, c.StoreOf("Joe")!.House.Till);
        Assert.True(c.Apply(CityAction.StoreSell("Joe", "coal", 5)));
        Assert.Equal(1, c.StoreOf("Joe")!.House.Chest["coal"]);
        Assert.False(c.Apply(CityAction.StoreSell("Joe", "bread", 5)));
        Assert.False(c.Apply(CityAction.StoreBuy("Joe", "coal", 5)));
    }

    [Fact]
    public void A_boiler_burns_anything_a_fire_takes_and_a_better_maker_gets_further_on_it()
    {
        Assert.True(SteamWorks.Burns("coal", 1) > 0 && SteamWorks.Burns("pine_log", 1) > 0);
        Assert.Equal(0, SteamWorks.Burns("bread", 10));
        Assert.True(SteamWorks.Burns("coal", 20) > SteamWorks.Burns("coal", 1));
        Assert.All(SteamWorks.Needs, n => Assert.NotNull(Items.Get(n.Id)));
    }

    [Fact]
    public void A_steam_wagon_carries_a_full_load_with_no_horse()
    {
        var book = new TradeBook { Steam = true };
        Assert.Equal(TradeBook.PerHorse * TradeBook.MaxHorses, book.Capacity);
    }

    [Fact]
    public void A_shop_with_nobody_minding_it_is_shut()
    {
        var c = CityEconomy.Start(5);
        var s = Shop();
        s.Workers = 0;
        c.Apply(CityAction.StoreSet(s));
        Assert.False(c.Apply(CityAction.StoreBuy("Joe", "iron_ingot", 20)));
    }

    [Fact]
    public void Home_keeps_working_with_the_city_clock_alone_and_outlives_a_save()
    {
        var c = CityEconomy.Start(5);
        var shop = Shop();
        shop.House.Chest["iron_ingot"] = 6;
        c.Apply(CityAction.StoreSet(shop));
        c.TendStores(Homestead.CustomerSeconds * 2);
        Assert.Equal(4, c.StoreOf("Joe")!.House.Chest["iron_ingot"]); // two customers in twenty minutes
        var copy = System.Text.Json.JsonSerializer.Deserialize<CityEconomy>(System.Text.Json.JsonSerializer.Serialize(c))!;
        Assert.Equal("Joe's Shop", copy.StoreOf("Joe")!.Name);
        Assert.Equal(4, copy.StoreOf("Joe")!.House.Chest["iron_ingot"]);
    }

    // ---- passing customers, and the shop kept for the heroes ----

    [Fact]
    public void Passing_customers_come_once_in_ten_minutes_not_every_minute_and_a_half()
    {
        var h = Shop().House;
        h.Chest["iron_ingot"] = 20;
        Homestead.Tick(h, 1, 60 * 60); // an hour
        Assert.Equal(20 - 6, h.Chest["iron_ingot"]);
    }

    [Fact]
    public void Passing_customers_always_leave_the_last_few_on_the_shelf_for_the_heroes()
    {
        var h = Shop().House;
        h.Chest["iron_ingot"] = 5;
        Homestead.Tick(h, 1, 24 * 60 * 60);
        Assert.Equal(Homestead.ShelfReserve, h.Chest["iron_ingot"]);
        Assert.False(Homestead.CustomerTakes(h, "iron_ingot"));
        h.Chest["iron_ingot"] = 4;
        Assert.True(Homestead.CustomerTakes(h, "iron_ingot"));
    }

    [Fact]
    public void Passing_sellers_never_spend_the_till_below_its_float()
    {
        var h = Shop().House;
        h.ForSale.Clear();
        h.Till = 1000;
        Homestead.Tick(h, 1, 7 * 24 * 60 * 60); // a week of sellers bringing coal
        Assert.True(h.Till >= Homestead.TillFloat, $"till {h.Till}");
        Assert.True(h.Chest.GetValueOrDefault("coal") > 0);
        Assert.False(Homestead.CustomerPaid(new House { Till = 150 }, 60)); // never more than half at once
        Assert.True(Homestead.CustomerPaid(new House { Till = 300 }, 60));
        Assert.False(Homestead.CustomerPaid(new House { Till = 120 }, 30)); // nor under the float
    }

    [Fact]
    public void A_counter_with_no_list_buys_anything_a_town_shop_would_from_half_its_till()
    {
        var c = CityEconomy.Start(5);
        var s = Shop();
        s.House.Buying.Clear();
        s.House.ForSale.Clear();
        s.House.Chest.Clear();
        c.Apply(CityAction.StoreSet(s));
        Assert.True(c.StoreOf("Joe")!.Open, "a counter with nothing for sale and no list is open, buying");
        Assert.True(c.StoreOf("Joe")!.House.Buys("wolf_pelt"));
        Assert.False(c.Apply(CityAction.StoreSell("Joe", "wolf_pelt", 51))); // more than half the till's 100
        Assert.True(c.Apply(CityAction.StoreSell("Joe", "wolf_pelt", 50)));
        Assert.Equal(50, c.StoreOf("Joe")!.House.Till);
        Assert.Equal(1, c.StoreOf("Joe")!.House.Chest["wolf_pelt"]);
        // The owner's list, once set, is what it buys; and an owner can say to buy only from a list.
        var listed = new House { Buying = ["coal"], Till = 100 };
        Assert.True(listed.Buys("coal") && !listed.Buys("wolf_pelt"));
        Assert.True(listed.CanPay("coal", 100)); // a listed thing, while the till holds out
        var strict = new House { OnlyListed = true, Till = 100 };
        Assert.False(strict.Buys("wolf_pelt"));
        Assert.False(strict.BuysAnything);
    }

    [Fact]
    public void A_visitors_purchase_survives_the_owners_next_sync()
    {
        var c = CityEconomy.Start(5);
        c.Apply(CityAction.StoreSet(Shop()));
        var seen = PlayerStore.Copy(c.StoreOf("Joe")!.House); // the owner's game mirrors the world's copy
        var mine = PlayerStore.Copy(seen);
        Assert.True(c.Apply(CityAction.StoreBuy("Joe", "iron_ingot", 20))); // a visitor buys one while the owner's busy
        // The owner puts out two bread and stops buying coal, in their own copy, and sends it up.
        mine.Chest["bread"] = 2;
        mine.ForSale.Add("bread");
        mine.Buying.Remove("coal");
        var sent = Shop();
        sent.House = mine;
        c.Apply(CityAction.StoreSet(sent, seen));
        var h = c.StoreOf("Joe")!.House;
        Assert.Equal(2, h.Chest["iron_ingot"]); // the visitor's purchase stands
        Assert.Equal(120, h.Till); // and their crowns
        Assert.Equal(2, h.Chest["bread"]); // and the owner's change is done too
        Assert.Contains("bread", h.ForSale);
        Assert.DoesNotContain("coal", h.Buying);
        // Taking the takings takes only what the owner saw: a visitor's crowns since stay in the till.
        var seen2 = PlayerStore.Copy(h);
        var mine2 = PlayerStore.Copy(h);
        Assert.True(c.Apply(CityAction.StoreBuy("Joe", "iron_ingot", 20)));
        mine2.Till = 0;
        var again = Shop();
        again.House = mine2;
        c.Apply(CityAction.StoreSet(again, seen2));
        Assert.Equal(20, c.StoreOf("Joe")!.House.Till);
        Assert.Equal(1, c.StoreOf("Joe")!.House.Chest["iron_ingot"]);
    }

    [Fact]
    public void Without_what_the_owner_last_saw_a_store_set_is_the_whole_shop_as_before()
    {
        var c = CityEconomy.Start(5);
        c.Apply(CityAction.StoreSet(Shop()));
        c.Apply(CityAction.StoreBuy("Joe", "iron_ingot", 20));
        c.Apply(CityAction.StoreSet(Shop()));
        Assert.Equal(3, c.StoreOf("Joe")!.House.Chest["iron_ingot"]);
    }

    [Fact]
    public void A_store_set_with_what_was_seen_crosses_the_wire()
    {
        var a = CityAction.StoreSet(Shop(), Shop().House);
        var back = System.Text.Json.JsonSerializer.Deserialize<CityAction>(System.Text.Json.JsonSerializer.Serialize(a))!;
        Assert.NotNull(back.Base);
        Assert.Equal(3, back.Base!.Chest["iron_ingot"]);
    }
}
