using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// What a creature sounds like: the set of cries it gives (under <c>sfx/voice/{set}_{cry}_N</c>), pitched for the
/// one kind (a white bear deeper than a black one, an ice wolf thinner than a grey), and how loud. The cries are
/// <c>aggro</c> (it has seen you and comes), <c>attack</c>, <c>hurt</c>, <c>die</c>, and for some <c>idle</c>
/// (a grunt, a bleat, a creak while it wanders).
/// </summary>
public sealed record Voice(string Set, float Pitch = 1, float Loud = 0);

/// <summary>What a blade meets when it lands: flesh, armour, bone, stone, wood or nothing much at all (a spirit).</summary>
public enum Hide { Flesh, Armour, Bone, Stone, Wood, Spirit }

/// <summary>
/// Every kind in the bestiary, and the voice it has. Big things are pitched down and made louder; small ones up.
/// A kind not named here falls back by its shape: people get a person's voice, the rest a beast's by size.
/// </summary>
public static class Voices
{
    public static readonly string[] Cries = ["aggro", "attack", "hurt", "die"];

    static readonly Dictionary<string, Voice> ByKind = new()
    {
        // The beasts of the wilds.
        ["wolf"] = new("wolf"), ["ice_wolf"] = new("wolf", 1.1f), ["shadow_wolf"] = new("wolf", 0.85f, 1),
        ["feral_hound"] = new("hound", 0.95f), ["dog"] = new("hound", 1.1f, -2),
        ["bear"] = new("bear", 1, 2), ["black_bear"] = new("bear", 1.1f), ["white_bear"] = new("bear", 0.88f, 3), ["rock_bear"] = new("bear", 0.72f, 5),
        ["boar"] = new("boar"), ["pig"] = new("boar", 1.25f, -3),
        ["tiger"] = new("cat", 0.95f, 2), ["crag_lion"] = new("cat", 1.05f, 2), ["duskprowler"] = new("cat", 0.8f, 3), ["kipine"] = new("cat", 0.75f, 3),
        ["giant_ape"] = new("ape", 0.7f, 6), ["deathcrest_ape"] = new("ape", 1.1f), ["winged_ape"] = new("ape", 0.95f, 1),
        ["deer"] = new("deer"), ["aurochs"] = new("cow", 0.8f, 3), ["cow"] = new("cow"),
        ["sheep"] = new("goat", 1.05f, -2), ["mountain_goat"] = new("goat", 0.92f),
        ["horse"] = new("horse"), ["wild_horse"] = new("horse", 1.05f), ["pegasus"] = new("horse", 1.15f, 1),
        ["giant_rat"] = new("rat"), ["crystal_rat"] = new("rat", 1.2f), ["hare"] = new("rat", 1.45f, -6), ["jackalope"] = new("rat", 1.3f, -4),
        ["fox"] = new("fox"), ["arctic_fox"] = new("fox", 1.08f), ["sky_fox"] = new("fox", 1.15f),
        ["cat"] = new("housecat", 1, -4), ["hen"] = new("hen", 1, -4),
        ["hawk"] = new("hawk"), ["stormwing"] = new("hawk", 0.9f), ["thunderhawk"] = new("hawk", 0.65f, 4), ["griffon"] = new("griffon", 1, 3),
        ["mud_crab"] = new("crab"), ["crystal_basilisk"] = new("serpent", 0.8f, 3), ["crocodile"] = new("serpent", 0.7f, 2),
        ["sea_serpent"] = new("serpent", 0.85f, 4), ["leviathan"] = new("serpent", 0.55f, 8),
        // The sea trenches and the Elderwild: the old voices, pitched down for the size of them.
        ["dust_crawler"] = new("crab", 0.8f, 2), ["void_stalker"] = new("cat", 0.5f, 5), ["trench_crab"] = new("crab", 0.7f, 2), ["elder_crab"] = new("crab", 0.65f, 2), ["gate_warden"] = new("crab", 0.4f, 8), ["abyss_eel"] = new("serpent", 0.9f, 2), ["drowned_diver"] = new("zombie", 0.9f),
        ["raptor"] = new("serpent", 1.2f, 1), ["tyrant"] = new("serpent", 0.45f, 9), ["sailback"] = new("serpent", 0.55f, 7), ["longneck"] = new("bear", 0.4f, 9), ["threehorn"] = new("bear", 0.6f, 5), ["plateback"] = new("bear", 0.55f, 5),
        ["elder_bear"] = new("bear", 0.6f, 6), ["elder_croc"] = new("serpent", 0.5f, 5), ["elder_wolf"] = new("wolf", 0.6f, 4), ["elder_boar"] = new("boar", 0.6f, 4),
        ["elder_tiger"] = new("cat", 0.6f, 6), ["elder_stag"] = new("deer", 0.6f, 4), ["elder_aurochs"] = new("cow", 0.55f, 6),
        ["ember_wyrm"] = new("wyrm"), ["flame_serpent"] = new("wyrm", 1.15f),
        // Goblins and imps, trolls and the great brutes.
        ["goblin"] = new("goblin"), ["goblin_tinker"] = new("goblin", 1.1f), ["goblin_king"] = new("goblin", 0.75f, 4),
        ["imp"] = new("imp", 1.15f), ["dire_imp"] = new("imp", 0.85f, 2), ["familiar"] = new("imp", 1.3f, -2),
        ["frost_troll"] = new("troll", 1, 3), ["turlin"] = new("troll", 1.15f, 1), ["demon_grunt"] = new("demon", 1, 3), ["hell_warden"] = new("demon", 0.85f, 4), ["hell_regent"] = new("demon", 0.65f, 6), ["hellhound"] = new("wolf", 0.7f, 2),
        // The dead: draugr groan, the hollow legion rattles, wraiths wail.
        ["draugr"] = new("zombie"), ["draugr_overlord"] = new("zombie", 0.8f, 3), ["cinder_thrall"] = new("zombie", 1.15f),
        ["hollow_soldier"] = new("skeleton"), ["cinder_warden"] = new("skeleton", 0.7f, 4),
        ["sea_wraith"] = new("ghost"), ["ghost_captain"] = new("ghost", 0.8f, 3),
        // The woods' own: spriggans, the briar mother and the guardians creak and groan like the trees they are.
        ["spriggan"] = new("treant", 1.4f), ["briar_mother"] = new("treant", 1.0f, 3),
        ["guardian_moss"] = new("treant", 0.7f, 6), ["guardian_bark"] = new("treant", 0.78f, 6), ["guardian_elder"] = new("treant", 0.62f, 7), ["guardian_blight"] = new("treant", 0.68f, 7),
        // Made things: brass and iron.
        ["golem"] = new("construct", 1.1f), ["forge_golem"] = new("construct", 0.8f, 3), ["aegrath"] = new("construct", 0.6f, 6),
        ["clockwork_mite"] = new("mite"), ["sky_hull"] = new("construct", 0.5f, 4),
        // The world's great beasts.
        ["orrogh"] = new("stone", 0.8f, 6), ["lumira"] = new("angel", 1.2f, 3), ["quvirn"] = new("storm", 1, 6),
        ["blaze"] = new("pyre", 1, 6), ["shicene"] = new("dragon", 1.15f, 6), ["duragon"] = new("demon", 0.7f, 6),
        ["angel"] = new("angel"),
        // People: cutthroats, the Watch, raiders, and the youths at a hero's side.
        ["dock_thug"] = new("human", 0.95f), ["watchman"] = new("human", 0.92f), ["young_thief"] = new("human", 1.25f, -2),
        ["initiate"] = new("human", 1.1f), ["velvet_assassin"] = new("human", 1.05f), ["lantern_boy"] = new("human", 1.2f),
        ["drowned_hand"] = new("human", 0.9f), ["bandit"] = new("human"), ["bandit_chief"] = new("human", 0.85f, 2),
        ["pirate"] = new("human", 1.02f), ["pirate_captain"] = new("human", 0.88f, 2), ["dread_soren"] = new("human", 0.78f, 4),
        ["monkey_hand"] = new("human", 1.08f), ["marine"] = new("human", 0.96f),
        ["raider"] = new("brute"), ["raider_chief"] = new("brute", 0.85f, 3),
        ["squire"] = new("human", 1.15f), ["apprentice"] = new("human", 1.18f), ["protege"] = new("human", 1.12f), ["understudy"] = new("human", 1.2f),
        ["pupil"] = new("human", 1.22f), ["tinker"] = new("human", 1.14f), ["acolyte"] = new("human", 1.16f),
        // The incomplete immortals, and those who walk the world like them.
        ["lu_wukong"] = new("ape", 1.25f, 3), ["drifter_broly"] = new("brute", 0.8f, 4), ["drifter_gornok"] = new("brute", 0.9f, 3),
        ["drifter_ren"] = new("immortal", 1.15f, 2), ["drifter_irohe"] = new("pyre", 1.3f, 3), ["drifter_faye"] = new("immortal", 1.25f, 2),
        ["drifter_yokin"] = new("immortal", 0.85f, 3),
        ["korrin"] = new("immortal", 0.9f, 4), ["korrin_final"] = new("immortal", 0.75f, 6),
        ["ronacse"] = new("demon", 1.2f, 4), ["ronacse_pride"] = new("demon", 0.95f, 6),
    };

    /// <summary>The voice of a kind of creature.</summary>
    public static Voice Of(EnemyKind kind)
    {
        if (ByKind.TryGetValue(kind.Id, out var v)) return v;
        if (Dragons.ColourOf(kind.Id) is not null) // the bigger the colour, the deeper; the Rift's are deeper still
            return new("dragon", Dragons.IsCorrupted(kind.Id) ? 0.85f : kind.Wary ? 1.08f : 1, Dragons.IsCorrupted(kind.Id) ? 4 : 2);
        if (kind.Id.Contains("wolf")) return new("wolf");
        if (kind.Id.Contains("bear")) return new("bear");
        if (kind.Id.Contains("dragon") || kind.Id.Contains("wyrm")) return new("dragon");
        return kind.Height > 2.4 ? new("troll", 0.85f, 3) : kind.Height > 1.4 ? new("human") : new("rat", 0.9f);
    }

    /// <summary>The name of a creature's cry, for <see cref="Sound.At"/>: "voice/wolf_aggro".</summary>
    public static string Cry(Voice v, string cry) => $"voice/{v.Set}_{cry}";

    /// <summary>Whether this voice has a cry of that sort (every set has the four; only some have an idle).</summary>
    public static bool Has(Voice v, string cry) => Sound.Has(Cry(v, cry));

    static readonly HashSet<string> Armoured =
    [
        "watchman", "marine", "squire", "bandit_chief", "pirate_captain", "dread_soren", "raider_chief", "draugr_overlord",
        "golem", "forge_golem", "aegrath", "clockwork_mite", "sky_hull", "cinder_warden", "ronacse", "ronacse_pride",
        "korrin", "korrin_final", "drifter_yokin", "angel", "mud_crab", "crystal_basilisk",
    ];

    /// <summary>What a blade meets on this kind: plate or a shell rings, the dead's bones crack, stone and bark thud.</summary>
    public static Hide HideOf(EnemyKind kind) => Armoured.Contains(kind.Id) ? Hide.Armour
        : kind.Id is "draugr" or "hollow_soldier" or "cinder_thrall" ? Hide.Bone
        : kind.Id is "sea_wraith" or "ghost_captain" or "familiar" ? Hide.Spirit
        : kind.Id is "orrogh" or "rock_bear" ? Hide.Stone
        : kind.Id is "spriggan" or "briar_mother" || kind.Id.StartsWith("guardian_") ? Hide.Wood
        : Hide.Flesh;

    /// <summary>The sound of a blow landing on this kind (a critical has its own crack on top, in <see cref="Effects.Impact"/>).</summary>
    public static string BlowOn(EnemyKind kind) => HideOf(kind) switch
    {
        Hide.Armour => "melee/hit_metal",
        Hide.Bone => "melee/hit_bone",
        Hide.Stone => "melee/hit_stone",
        Hide.Wood => "melee/hit_wood",
        Hide.Spirit => "melee/hit_spirit",
        _ => "melee/hit",
    };

    /// <summary>Whether this kind fights with a blade in hand, so two blades can meet (people, and the armed dead).</summary>
    public static bool Armed(EnemyKind kind) => Of(kind).Set is "human" or "brute" or "skeleton" or "immortal" || kind.Id is "draugr" or "draugr_overlord" or "ronacse" or "ronacse_pride";

    /// <summary>Whether an off-hand piece is a shield (a spellbook or a lantern is not).</summary>
    public static bool IsShield(Item? item) => item is { Slot: Slot.Offhand } && (item.Id.Contains("shield") || item.Id.Contains("buckler") || item.Look?.Contains("Shield") == true);

    /// <summary>The sound of a blow caught on this shield: wood thuds, iron and steel ring.</summary>
    public static string BlockOn(Item shield) => shield.Id.Contains("wood") || shield.Look?.StartsWith("Barbarian") == true ? "melee/block_wood" : "melee/block_metal";
}
