namespace Tristinwold.World;

/// <summary>
/// The people of one world out in the dark. Nobody out there is of Tristinwold's peoples: every world has its own,
/// upright and two-armed but with a beast's head and hide, and no two worlds' alike (the beast, the colour of the
/// hide, how tall they stand, their horns, the spines down their backs, whether they glow in the dark).
/// </summary>
/// <param name="Name">What they call themselves ("the Vashuun").</param>
/// <param name="Beast">Whose head and tail they have (a kind the half-beast figures know: wolf, bear, boar...).</param>
/// <param name="Hide">The colour of their hide, as hex ("3ac8b0").</param>
/// <param name="Mark">The colour of their horns' tips, their spines and their glow.</param>
/// <param name="Height">How tall they stand beside a person of Tristinwold (1 is a human's height).</param>
/// <param name="Horns">0 none, 1 short and straight, 2 long and swept back, 3 curled like a ram's.</param>
/// <param name="Spines">How many spines down the back (0 for none).</param>
/// <param name="Glow">Whether their hide gives off a little light.</param>
public sealed record StarPeople(string Name, string Beast, string Hide, string Mark, float Height, int Horns, int Spines, bool Glow)
{
    /// <summary>The look of one of them, for the figure maker: "hybrid:wolf:3ac8b0".</summary>
    public string Look => $"hybrid:{Beast}:{Hide}";
    public string One => Name.StartsWith("the ", StringComparison.Ordinal) ? "one of " + Name : Name;
}

public static class StarPeoples
{
    public static readonly string[] Beasts = ["wolf", "ice_wolf", "bear", "boar", "giant_rat", "fox", "mud_crab", "deathcrest_ape"];
    /// <summary>Hides no beast of Tristinwold wears.</summary>
    public static readonly string[] Hides =
    [
        "3ac8b0", "7a4ad0", "d04a6a", "e0b030", "e8e4d8", "20242c", "5a9a3a", "e080a8", "2a5ad0", "d06a20", "9ad8f0", "8a1e2a", "b8d040", "6a6a8a", "f0f0a0", "40d0e0",
    ];
    public static readonly string[] Marks = ["f0d060", "60f0d0", "f06040", "f0f0f0", "a060f0", "60a0f0", "f080c0", "a0f060"];
    static readonly string[] Starts = ["Va", "Ke", "Oru", "Thi", "Ma", "Zel", "Ish", "Qua", "Ne", "Dro", "Ul", "Sa", "Hy", "Bre", "Ae", "Xo"];
    static readonly string[] Middles = ["sh", "r", "ll", "th", "k", "nd", "v", "m", "z", "ss", "lk", "rr"];
    static readonly string[] Ends = ["uun", "ari", "eth", "oi", "ane", "ix", "ora", "im", "ael", "ush", "en", "yth"];

    /// <summary>The people of a world: always the same for that world, and as unlike the next world's as its seed makes them.</summary>
    public static StarPeople Of(StarWorld w) => Of(w.Seed);

    public static StarPeople Of(int seed)
    {
        // Each trait off its own bits of the seed, so two worlds that share one differ in the others.
        var h = Mix((uint)seed);
        uint Take(int n) { var v = h % (uint)n; h = Mix(h + 0x9E3779B9u); return v; }
        var name = $"the {Starts[Take(Starts.Length)]}{Middles[Take(Middles.Length)]}{Ends[Take(Ends.Length)]}";
        var beast = Beasts[Take(Beasts.Length)];
        var hide = Hides[Take(Hides.Length)];
        var mark = Marks[Take(Marks.Length)];
        var height = 0.78f + Take(9) * 0.075f; // 0.78 to 1.38
        var horns = (int)Take(4);
        var spines = Take(3) == 0 ? 0 : 3 + (int)Take(4);
        var glow = Take(3) == 0;
        return new StarPeople(name, beast, hide, mark, height, horns, spines, glow);
    }

    /// <summary>One of them: a little taller or shorter than the next, and a shade lighter or darker.</summary>
    public static (float Height, float Shade) One(StarPeople p, int n)
    {
        var h = Mix((uint)(n * 7919 + p.Name.Length * 31 + p.Hide.Sum(c => (int)c)));
        return (p.Height * (0.94f + h % 13 * 0.01f), -0.12f + (h >> 8) % 7 * 0.04f);
    }

    static uint Mix(uint x)
    {
        x ^= x >> 16; x *= 0x7FEB352Du; x ^= x >> 15; x *= 0x846CA68Bu; x ^= x >> 16;
        return x;
    }
}
