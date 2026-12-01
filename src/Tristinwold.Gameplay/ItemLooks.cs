namespace Tristinwold.Gameplay;

/// <summary>What an item's little picture is of: a lump of ore, a bar, a log, a pelt, a sprig, a bottle, a loaf.</summary>
public enum ItemShape
{
    Thing, Ore, Gem, Crystal, Ingot, Scrap, Log, Plank, Nails, Stone, Pelt, Fang, Horn, Feather, Scale, Bone, Strand,
    Herb, Mushroom, Seed, Potion, Drink, Bread, Bowl, Pie, Fish, Meat, Fruit, Berries, Coin, Dust, Cloth, Tool, Trinket,
}

/// <summary>How an item is pictured: its shape, its main colour, and a second one (a log's cut end, a herb's stem, a bottle's cork).</summary>
public sealed record ItemLook(ItemShape Shape, string Colour, string? Accent = null, bool Glows = false);

/// <summary>
/// The picture each thing in the pack gets, worked out from what it is: ore lumps in their metal's colour, bars,
/// logs by their wood, pelts by their fur, herbs by their flower, potions by what's in them. Gear has its own
/// pictures (see the game's GearIcons).
/// </summary>
public static class ItemLooks
{
    static readonly Dictionary<string, ItemLook> Known = new()
    {
        // Out of the ground.
        ["iron_ore"] = new(ItemShape.Ore, "#8a5236", "#5a4a40"),
        ["silver_ore"] = new(ItemShape.Ore, "#c8ccd4", "#5a5a60"),
        ["gold_ore"] = new(ItemShape.Ore, "#e0b440", "#6a5a40"),
        ["coal"] = new(ItemShape.Ore, "#1e1e22", "#3a3a40"),
        ["rough_garnet"] = new(ItemShape.Ore, "#b02434", "#5a4a48"),
        ["rough_sapphire"] = new(ItemShape.Ore, "#2a54c0", "#4a4a58"),
        ["brimstone"] = new(ItemShape.Ore, "#d8c838", "#7a6a30"),
        ["stone_block"] = new(ItemShape.Stone, "#8e8c88"),
        ["garnet"] = new(ItemShape.Gem, "#c82840"),
        ["sapphire"] = new(ItemShape.Gem, "#3060d8"),
        ["pearl"] = new(ItemShape.Gem, "#f2eee2"),
        ["starfall_diamond"] = new(ItemShape.Gem, "#e8f4ff", Glows: true),
        ["amethyst_shard"] = new(ItemShape.Crystal, "#9a60c8"),
        ["rift_crystal"] = new(ItemShape.Crystal, "#d040a8", Glows: true),
        ["scrap_iron"] = new(ItemShape.Scrap, "#6e6a68", "#8a5236"),
        // Smelted and made.
        ["iron_ingot"] = new(ItemShape.Ingot, "#7a7e86"),
        ["steel_ingot"] = new(ItemShape.Ingot, "#b8c0cc"),
        ["silver_ingot"] = new(ItemShape.Ingot, "#e0e4ec"),
        ["gold_ingot"] = new(ItemShape.Ingot, "#e8c050"),
        ["iron_nails"] = new(ItemShape.Nails, "#6e7278"),
        ["plank"] = new(ItemShape.Plank, "#c8a070", "#a8804a"),
        ["leather"] = new(ItemShape.Pelt, "#8a5a30", "#6a4020"),
        ["linen"] = new(ItemShape.Cloth, "#e8e0cc"),
        ["wool"] = new(ItemShape.Cloth, "#f0ece0"),
        ["flax"] = new(ItemShape.Herb, "#c8b880", "#8a9a4a"),
        // Wood: the bark, and the cut end.
        ["pine_log"] = new(ItemShape.Log, "#6a4a30", "#e6c88e"),
        ["oak_log"] = new(ItemShape.Log, "#4a3a2c", "#c89a62"),
        ["yew_log"] = new(ItemShape.Log, "#7a3a28", "#dc8c5a"),
        ["rotwood"] = new(ItemShape.Log, "#3a3a28", "#7a7050"),
        ["heartwood"] = new(ItemShape.Log, "#5a2a1a", "#c85a2a", Glows: true),
        // Fur and hide.
        ["wolf_pelt"] = new(ItemShape.Pelt, "#7a7068"), ["frost_pelt"] = new(ItemShape.Pelt, "#d8e2ea"),
        ["bear_pelt"] = new(ItemShape.Pelt, "#4a3426"), ["boar_hide"] = new(ItemShape.Pelt, "#6a4a3a"),
        ["horse_hide"] = new(ItemShape.Pelt, "#7a4a2a"), ["scruffy_pelt"] = new(ItemShape.Pelt, "#8a7a5a"),
        ["deer_hide"] = new(ItemShape.Pelt, "#a0703a"), ["fox_pelt"] = new(ItemShape.Pelt, "#c86a2a"),
        ["snow_fox_pelt"] = new(ItemShape.Pelt, "#f0f0f0"), ["white_bear_pelt"] = new(ItemShape.Pelt, "#ece8dc"),
        ["tiger_pelt"] = new(ItemShape.Pelt, "#e8e8f0", "#303030"), ["lion_pelt"] = new(ItemShape.Pelt, "#c8a060"),
        ["croc_hide"] = new(ItemShape.Pelt, "#4a5a2a"), ["hare_pelt"] = new(ItemShape.Pelt, "#a08a6a"),
        ["troll_hide"] = new(ItemShape.Pelt, "#5a6a5a"), ["ape_hide"] = new(ItemShape.Pelt, "#3a3030"),
        ["devil_hide"] = new(ItemShape.Pelt, "#8a2020"), ["rabbit_pelt"] = new(ItemShape.Pelt, "#9a8a70"),
        ["marten_pelt"] = new(ItemShape.Pelt, "#5a3a20"), ["snow_hare_pelt"] = new(ItemShape.Pelt, "#f4f4f4"),
        ["cow_hide"] = new(ItemShape.Pelt, "#f0ebe0", "#2a2a2a"), ["dusk_pelt"] = new(ItemShape.Pelt, "#1a1a26"),
        // Teeth, horns, feathers, scales and bones.
        ["imp_horn"] = new(ItemShape.Horn, "#3a1a1a"), ["deathcrest_horn"] = new(ItemShape.Horn, "#5a4a3a"),
        ["pegasus_feather"] = new(ItemShape.Feather, "#f4f4ff"), ["griffon_feather"] = new(ItemShape.Feather, "#c09050"),
        ["kipine_feather"] = new(ItemShape.Feather, "#4a8ac0"), ["black_feather"] = new(ItemShape.Feather, "#1a1a1a"),
        ["storm_feather"] = new(ItemShape.Feather, "#7a8ad0", Glows: true), ["thunder_plume"] = new(ItemShape.Feather, "#7aa8ff", Glows: true),
        ["serpent_scale"] = new(ItemShape.Scale, "#2a8a8a"), ["leviathan_scale"] = new(ItemShape.Scale, "#2a4a7a"),
        ["wyrm_scale"] = new(ItemShape.Scale, "#c04020"), ["crab_chitin"] = new(ItemShape.Scale, "#7a5a3a"),
        ["serpent_fin"] = new(ItemShape.Scale, "#3aa0a0"), ["bear_plate"] = new(ItemShape.Scale, "#6a5a4a"),
        ["dragon_bone"] = new(ItemShape.Bone, "#e8e0c8"), ["warden_skull"] = new(ItemShape.Bone, "#d8d0c0"),
        ["wyrm_whisker"] = new(ItemShape.Strand, "#e8a040"), ["rat_tail"] = new(ItemShape.Strand, "#c89090"),
        ["bone_dust"] = new(ItemShape.Dust, "#e0dccc"), ["ember_ash"] = new(ItemShape.Dust, "#5a5050"),
        ["shadow_essence"] = new(ItemShape.Dust, "#4a2a6a", Glows: true), ["ectoplasm"] = new(ItemShape.Potion, "#80f0b0", "#40a070", Glows: true),
        ["troll_fat"] = new(ItemShape.Meat, "#e0d0a0"),
        ["ancient_coin"] = new(ItemShape.Coin, "#c8a040"), ["hollow_badge"] = new(ItemShape.Coin, "#9ad0e0"),
        ["goblin_trinket"] = new(ItemShape.Trinket, "#a08040"), ["old_boot"] = new(ItemShape.Trinket, "#5a3a20"),
        ["fruit_rind"] = new(ItemShape.Fruit, "#c83a2a"), ["cracked_gourd"] = new(ItemShape.Fruit, "#c8a040"),
        ["dragon_heart"] = new(ItemShape.Fruit, "#a01a1a", Glows: true), ["briar_heart"] = new(ItemShape.Crystal, "#5a8a3a", Glows: true),
        ["basilisk_heart"] = new(ItemShape.Crystal, "#7a4ac0", Glows: true), ["forge_core"] = new(ItemShape.Crystal, "#ff6a20", Glows: true),
        // Herbs: the flower or leaf, and the stem.
        ["emberleaf"] = new(ItemShape.Herb, "#d04a1a", "#4a7a2a"), ["ladys_mantle"] = new(ItemShape.Herb, "#7aaa3a", "#4a7a2a"),
        ["bluebell"] = new(ItemShape.Herb, "#5a6ad8", "#4a7a2a"), ["marsh_reed"] = new(ItemShape.Herb, "#8a9a4a", "#6a7a3a"),
        ["nightshade"] = new(ItemShape.Herb, "#5a2a6a", "#3a5a2a"), ["snowberry"] = new(ItemShape.Herb, "#f0f0f8", "#4a7a2a"),
        ["frostbloom"] = new(ItemShape.Herb, "#8ad0f0", "#4a7a6a"), ["silverthorn"] = new(ItemShape.Herb, "#c0c8d0", "#5a6a4a"),
        ["thistle"] = new(ItemShape.Herb, "#9a5ac0", "#4a7a2a"), ["spoiled_herbs"] = new(ItemShape.Herb, "#5a5a3a", "#4a4a2a"),
        ["wild_garlic"] = new(ItemShape.Herb, "#f0f0e0", "#4a8a2a"),
        ["bloodcap"] = new(ItemShape.Mushroom, "#a01a1a", "#e0d8c8"), ["ghostcap"] = new(ItemShape.Mushroom, "#c8d8e0", "#e8e8e8", Glows: true),
        ["penny_bun"] = new(ItemShape.Mushroom, "#8a5a2a", "#e8dcc0"), ["chanterelle"] = new(ItemShape.Mushroom, "#e0a030", "#e8b850"),
        // Fish.
        ["herring"] = new(ItemShape.Fish, "#a8b8c8"), ["mackerel"] = new(ItemShape.Fish, "#4a7a8a"), ["cod"] = new(ItemShape.Fish, "#b8a888"),
        ["sea_bass"] = new(ItemShape.Fish, "#8a9aa8"), ["eel"] = new(ItemShape.Fish, "#4a4a30"), ["lobster"] = new(ItemShape.Fish, "#c03020"),
        ["salmon"] = new(ItemShape.Fish, "#e08a6a"), ["perch"] = new(ItemShape.Fish, "#8a9a4a"), ["trout"] = new(ItemShape.Fish, "#a89a7a"),
        ["carp"] = new(ItemShape.Fish, "#b8903a"), ["pike"] = new(ItemShape.Fish, "#6a7a4a"), ["golden_carp"] = new(ItemShape.Fish, "#f0b030", Glows: true),
        ["arctic_char"] = new(ItemShape.Fish, "#c86a5a"), ["ice_pike"] = new(ItemShape.Fish, "#a8d0e0"),
        ["smoked_eel"] = new(ItemShape.Fish, "#6a4a2a"), ["grilled_fish"] = new(ItemShape.Fish, "#b8803a"),
        // Meat.
        ["rabbit"] = new(ItemShape.Meat, "#9a7a60"), ["game_bird"] = new(ItemShape.Meat, "#a08060"), ["raw_meat"] = new(ItemShape.Meat, "#b03a3a"),
        ["venison"] = new(ItemShape.Meat, "#8a2a2a"), ["roast_meat"] = new(ItemShape.Meat, "#8a4a20"), ["roast_venison"] = new(ItemShape.Meat, "#7a3a1a"),
        ["roast_bird"] = new(ItemShape.Meat, "#c8803a"),
        // Bread and baking, stews and pies.
        ["bread"] = new(ItemShape.Bread, "#c89050"), ["travel_rations"] = new(ItemShape.Bread, "#a08050"),
        ["honey_cake"] = new(ItemShape.Bread, "#d8a050"), ["honeycomb"] = new(ItemShape.Bread, "#e8b030"),
        ["meat_pie"] = new(ItemShape.Pie, "#c8904a", "#7a3a1a"), ["hunters_pie"] = new(ItemShape.Pie, "#b8803a", "#6a2a1a"),
        ["berry_tart"] = new(ItemShape.Pie, "#d8a060", "#8a1a3a"),
        ["hearty_stew"] = new(ItemShape.Bowl, "#8a6a4a", "#8a5a2a"), ["mushroom_stew"] = new(ItemShape.Bowl, "#8a6a4a", "#7a6a4a"),
        ["fish_stew"] = new(ItemShape.Bowl, "#8a6a4a", "#c8b080"), ["vegetable_stew"] = new(ItemShape.Bowl, "#8a6a4a", "#8a8a3a"),
        ["rabbit_stew"] = new(ItemShape.Bowl, "#8a6a4a", "#9a6a3a"), ["seafood_platter"] = new(ItemShape.Bowl, "#c8c0b0", "#e08a5a"),
        // Fruit, roots and berries.
        ["apple"] = new(ItemShape.Fruit, "#c83a2a"), ["pear"] = new(ItemShape.Fruit, "#c8c050"), ["plum"] = new(ItemShape.Fruit, "#6a2a6a"),
        ["potato"] = new(ItemShape.Fruit, "#b8904a"), ["onion"] = new(ItemShape.Fruit, "#d8b080"), ["cabbage"] = new(ItemShape.Fruit, "#7ab05a"),
        ["brambleberries"] = new(ItemShape.Berries, "#3a1a3a"), ["raspberries"] = new(ItemShape.Berries, "#d03050"),
        ["bilberries"] = new(ItemShape.Berries, "#3a4a8a"),
        // Drink.
        ["ale"] = new(ItemShape.Drink, "#c8902a"), ["cider"] = new(ItemShape.Drink, "#e0c060"), ["mead"] = new(ItemShape.Drink, "#e8b040"),
        ["spiced_wine"] = new(ItemShape.Drink, "#8a1a2a"), ["travellers_tea"] = new(ItemShape.Drink, "#8a6a3a"),
        // Potions, by what's in them.
        ["healing_draught"] = new(ItemShape.Potion, "#d03030"), ["greater_healing"] = new(ItemShape.Potion, "#ff4a6a", Glows: true),
        ["mana_tonic"] = new(ItemShape.Potion, "#3a6ae0"), ["stamina_brew"] = new(ItemShape.Potion, "#40c050"),
        ["elixir_of_might"] = new(ItemShape.Potion, "#e08020"), ["warding_draught"] = new(ItemShape.Potion, "#a0a8c0"),
    };

    public static ItemLook Of(Item item)
    {
        if (Known.TryGetValue(item.Id, out var known)) return known;
        var id = item.Id;
        bool Has(params string[] words) => words.Any(id.Contains);
        if (id.StartsWith("dragon_scale_") && Items.DragonColours.FirstOrDefault(c => id.EndsWith(c.Id)) is { Tint: not null } dragon) return new(ItemShape.Scale, dragon.Tint);
        if (Has("_seed", "_spore")) return new(ItemShape.Seed, "#a08050", SeedColour(id));
        if (Has("pelt", "hide")) return new(ItemShape.Pelt, item.Tint ?? "#8a6a48");
        if (Has("fang", "tooth", "claw", "tusk")) return new(ItemShape.Fang, "#ece4d0");
        if (Has("horn", "antler")) return new(ItemShape.Horn, "#b8a080");
        if (Has("feather", "plume")) return new(ItemShape.Feather, "#d8d0c0");
        if (Has("scale", "chitin")) return new(ItemShape.Scale, item.Tint ?? "#5a7a6a");
        if (Has("skull", "bone")) return new(ItemShape.Bone, "#e0d8c4");
        if (Has("coin")) return new(ItemShape.Coin, "#c8a040");
        if (Has("_ore")) return new(ItemShape.Ore, item.Tint ?? "#8a8a88", "#5a5a58");
        if (Has("_ingot")) return new(ItemShape.Ingot, item.Tint ?? "#9aa0a8");
        if (Has("_log", "wood")) return new(ItemShape.Log, "#5a4030", "#d0a870");
        if (Has("stew", "soup")) return new(ItemShape.Bowl, "#8a6a4a", "#8a5a2a");
        if (Has("pie", "tart")) return new(ItemShape.Pie, "#c8904a", "#7a3a1a");
        if (Has("fish", "eel", "pike", "carp")) return new(ItemShape.Fish, "#9aa8b0");
        if (Has("meat", "roast")) return new(ItemShape.Meat, "#a04a2a");
        if (Has("berr")) return new(ItemShape.Berries, "#8a2a4a");
        return item.Kind switch
        {
            ItemKind.Potion => new(ItemShape.Potion, item.Tint ?? "#9a5ad0"),
            ItemKind.Food => new(ItemShape.Bread, "#c89050"),
            ItemKind.Herb => new(ItemShape.Herb, item.Tint ?? "#6a9a3a", "#4a7a2a"),
            ItemKind.Trophy => new(ItemShape.Crystal, item.Tint ?? "#d8b048", Glows: true),
            ItemKind.Tool => new(ItemShape.Tool, "#8a6a48", "#7a7e86"),
            _ => new(ItemShape.Trinket, item.Tint ?? "#8a7a68"),
        };
    }

    /// <summary>A seed packet's colour: the plant it'll be.</summary>
    static string SeedColour(string id) =>
        id.StartsWith("emberleaf") ? "#d04a1a" : id.StartsWith("bluebell") ? "#5a6ad8" : id.StartsWith("bloodcap") ? "#a01a1a"
        : id.StartsWith("frostbloom") ? "#8ad0f0" : id.StartsWith("silverthorn") ? "#c0c8d0" : id.StartsWith("cabbage") ? "#7ab05a"
        : id.StartsWith("onion") ? "#d8b080" : id.StartsWith("potato") ? "#b8904a" : "#6a9a3a";
}
