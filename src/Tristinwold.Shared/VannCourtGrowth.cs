using System.Text;
using Tristinwold.Gameplay;

namespace Tristinwold.Shared;

/// <summary>
/// What Vann chose for a new character, as a player does at character creation, and why. <paramref name="Look"/> is the
/// body as the game keeps it ("race=elf;sex=Female;..."), empty for the court's own look.
/// </summary>
public sealed record VannDesign(string Class, string Look, string Element, string Purpose, string WhyClass, string WhyBody, string WhyElement, bool ByRule = false);

/// <summary>
/// When Vann's court takes on another character, and how it is made: once every one of them, Vann included, is above
/// level 15, another is due, and so on until the court is full (the launcher's most_pcs). Each is a player character of
/// his own, made as a player makes one: he picks the class, the people, the body and the element himself and says why.
/// </summary>
public static class VannCourtGrowth
{
    /// <summary>Every one of the court has to be above this level before another is raised.</summary>
    public const int GrownAbove = 15;

    /// <summary>How many times he's asked for his own choice before the rule makes the character for him.</summary>
    public const int AsksBeforeTheRule = 3;

    /// <summary>The elements a player picks from at character creation.</summary>
    public static readonly string[] Elements = ["Fire", "Frost", "Shock"];

    /// <summary>
    /// Another is due: there's room (fewer than <paramref name="most"/> in all), and every one of the court is known to
    /// be above <see cref="GrownAbove"/>. One whose level isn't known (never played yet, nothing heard) isn't grown.
    /// </summary>
    public static bool RaiseAnother(IEnumerable<int?> levels, int most)
    {
        var all = levels.ToList();
        return all.Count > 0 && all.Count < most && all.All(l => l > GrownAbove);
    }

    /// <summary>
    /// The class when the rule has to pick (he gave no choice of his own): one the court hasn't got, the Scribe first
    /// (takes on as many apprentices as they like, as the three lieutenants' classes do), then the rest in the game's
    /// own order. Every class taken: the one the court has fewest of.
    /// </summary>
    public static string NextClass(IEnumerable<string> have, IReadOnlyList<string> all)
    {
        var held = have.ToList();
        bool Has(string c) => held.Contains(c, StringComparer.OrdinalIgnoreCase);
        if (all.Contains("Scribe") && !Has("Scribe")) return "Scribe";
        return all.FirstOrDefault(c => !Has(c))
            ?? all.OrderBy(c => held.Count(h => h.Equals(c, StringComparison.OrdinalIgnoreCase))).First();
    }

    /// <summary>The character the rule makes when he gave no choice of his own: a class the court lacks, in the court's own look.</summary>
    public static VannDesign ByRule(IEnumerable<string> have)
    {
        var cls = NextClass(have, [.. Classes.All.Select(c => c.Id)]);
        return new(cls, "", "Fire", "grows strong, takes on apprentices, and widens what the court holds",
            "No choice of Vann's: the rule took a class the court did not have.", "No choice of Vann's: the court's own look.", "No choice of Vann's.", ByRule: true);
    }

    static string Plain(string s) => new([.. s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant)]);

    /// <summary>The one of <paramref name="allowed"/> that was meant, however it was spelled; null for none.</summary>
    static string? Meant(string? said, IEnumerable<string> allowed) =>
        string.IsNullOrWhiteSpace(said) ? null : allowed.FirstOrDefault(a => Plain(a) == Plain(said));

    /// <summary>A class from character creation, by its id or its name ("Martial Artist", "Witch", "ether-aeronaut"); null for none.</summary>
    public static Discipline? ClassMeant(string? said) =>
        string.IsNullOrWhiteSpace(said) ? null
        : Classes.All.FirstOrDefault(c => Plain(c.Id) == Plain(said) || Plain(c.Name) == Plain(said) || c.Name.Split(" or ").Any(n => Plain(n) == Plain(said)));

    static Race? PeopleMeant(string? said) =>
        string.IsNullOrWhiteSpace(said) ? null : Races.All.FirstOrDefault(r => Plain(r.Id) == Plain(said) || Plain(r.Name) == Plain(said));

    static string Short(string? s, int most) => (s ?? "").Trim() is var t && t.Length > most ? t[..most].TrimEnd() + "..." : (s ?? "").Trim();

    /// <summary>
    /// Reads his choice out of the fields of his answer (see <see cref="Ask"/>). Null when no class from character
    /// creation was named: then nothing is made, and he's asked again. Anything of the body he left out, or that
    /// isn't on the creation screen, stays as the class would have it; with no body named at all it is the court's own look.
    /// </summary>
    public static VannDesign? Design(IReadOnlyDictionary<string, string> said)
    {
        string? F(string key) => said.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;
        if (ClassMeant(F("class")) is not { } cls) return null;
        var look = new List<string>();
        void Put(string key, string? value) { if (value is not null) look.Add($"{key}={value}"); }
        var people = PeopleMeant(F("people") ?? F("race"));
        Put("race", people?.Id);
        if (people?.Id == Races.Dragonkind)
        {
            Put("dragon", Meant(F("dragon"), Races.Dragons.Select(d => d.Colour)));
            Put("half", F("half") is { } half && Plain(half) != "none" ? Races.Halves.FirstOrDefault(r => Plain(r.Id) == Plain(half) || Plain(r.Name) == Plain(half))?.Id : null);
        }
        var sex = Meant(F("sex"), Avatar.Sexes);
        Put("sex", sex);
        Put("age", Meant(F("age"), Avatar.Ages));
        Put("build", Meant(F("build"), Avatar.Builds.Select(b => b.Name)));
        Put("height", Meant(F("height"), Avatar.Heights.Select(h => h.Name)));
        Put("face", Meant(F("face"), Avatar.Faces));
        Put("eyes", Meant(F("eyes"), Avatar.EyeColours));
        Put("hair", Meant(F("hair"), Avatar.Hairs.Select(h => h.Name)));
        var styles = (sex == "Female" ? Avatar.FemaleStyles : Avatar.MaleStyles).Concat(Avatar.Cuts).ToList();
        Put("style", F("style") is { } style
            ? Plain(style) is "none" or "shaved" ? "None" : Plain(style) is "natural" or "asmade" ? "Natural"
              : styles.FirstOrDefault(s => Plain(s.Id) == Plain(style) || Plain(s.Name) == Plain(style)).Id
            : null);
        Put("beard", Meant(F("beard"), Avatar.Beards));
        Put("horns", Meant(F("horns"), Avatar.HornStyles));
        Put("top", Meant(F("top"), Avatar.Cloths.Select(c => c.Name)));
        Put("bottom", Meant(F("bottom"), Avatar.Cloths.Select(c => c.Name)));
        Put("sleeves", Meant(F("sleeves"), Avatar.SleeveStyles));
        Put("wear", Meant(F("wear"), Avatar.Wears));
        Put("headwear", Meant(F("headwear"), Avatar.Headwears));
        Put("form", Meant(F("form"), Avatar.Forms));
        return new(cls.Id, look.Count == 0 ? "" : Avatar.Parse(string.Join(';', look), cls.Id)!.Encode(), Meant(F("element"), Elements) ?? "Fire",
            Short(F("purpose"), 240), Short(F("why_class"), 400), Short(F("why_body"), 400), Short(F("why_element"), 300));
    }

    /// <summary>A body in words, as its player would describe it: "Elf, female, elder, slim build, tall, white hair (braid), grey eyes".</summary>
    public static string BodySaid(string look, string classId)
    {
        if (Avatar.Parse(look, classId) is not { } a) return "the court's own look (Vann's)";
        var parts = new List<string> { a.Kind, a.Sex.ToLowerInvariant(), a.Age.ToLowerInvariant(), $"{a.Build.ToLowerInvariant()} build", a.Height == "Average" ? "average height" : a.Height.ToLowerInvariant() };
        if (a.Race == "plant") parts.Add($"in their {a.Form}");
        parts.Add(a.Style == "None" ? "shaved head" : $"{a.Hair.ToLowerInvariant()} hair ({Avatar.StyleName(a.Style).ToLowerInvariant()})");
        if (a.Eyes != "Natural") parts.Add($"{a.Eyes.ToLowerInvariant()} eyes");
        if (a.Face != "Natural") parts.Add($"{a.Face.ToLowerInvariant()} face");
        if (a.Beard != "none") parts.Add($"{a.Beard.ToLowerInvariant()} beard");
        if (a.Horns != "none") parts.Add($"{a.Horns.ToLowerInvariant()} horns");
        var clothes = new List<string>();
        if (a.Top != "Class") clothes.Add($"{a.Top.ToLowerInvariant()} top");
        if (a.Bottom != "Class") clothes.Add($"{a.Bottom.ToLowerInvariant()} trousers");
        if (a.Wear != "Class") clothes.Add(a.Wear.ToLowerInvariant());
        if (a.Headwear != "none") clothes.Add(a.Headwear.ToLowerInvariant());
        if (clothes.Count > 0) parts.Add("wearing " + string.Join(", ", clothes));
        return string.Join(", ", parts);
    }

    /// <summary>What the user is told when a character is made: every choice, and his reason for it in his own words.</summary>
    public static string Said(string name, VannDesign d, int count, int most)
    {
        static string Why(string why) => why.Length > 0 ? why : "(he gave no reason)";
        var cls = Classes.Get(d.Class).Name;
        var s = new StringBuilder();
        s.AppendLine(d.ByRule
            ? $"Vann's court has a new character, made by rule: {name}, a {cls} ({count} of {most}). He was asked {AsksBeforeTheRule} times for his own choice and gave none, so the choices below are the rule's, not his."
            : $"Vann made a new character of his own: {name}, a {cls} ({count} of {most} in his court).");
        if (d.Purpose.Length > 0) s.AppendLine($"What for: {d.Purpose}");
        s.AppendLine($"Class: {cls}. Why: {Why(d.WhyClass)}");
        s.AppendLine($"Body: {BodySaid(d.Look, d.Class)}. Why: {Why(d.WhyBody)}");
        s.Append($"Element: {d.Element}. Why: {Why(d.WhyElement)}");
        return s.ToString();
    }

    /// <summary>
    /// What he's asked when another is due: everything a player is offered at character creation, and a "raise" to
    /// answer with that carries his reasons.
    /// </summary>
    /// <param name="court">Who he has already: name, class, and their people when it was his own pick.</param>
    public static string Ask(int count, int most, IEnumerable<(string Name, string Class, string Look)> court)
    {
        var s = new StringBuilder();
        s.AppendLine().AppendLine($"A NEW CHARACTER IS DUE. Every one of your court is above level {GrownAbove} and it has room ({count} of {most}), so you make your next");
        s.AppendLine("character NOW, in this answer, the way a player does at character creation. It is a player character of your own,");
        s.AppendLine("as much as any of the others: you play it yourself, in turn with them. Choose it for what your court and your");
        s.AppendLine("empire lack, and for who you want it to be. Fill \"raise\" with EVERY field below and your real reasons (they are");
        s.AppendLine("shown to the one who watches over you, word for word):");
        s.AppendLine("  \"raise\": {");
        s.AppendLine("    \"class\": one of the CLASSES below,");
        s.AppendLine("    \"purpose\": what this character is for, in a sentence,");
        s.AppendLine("    \"why_class\": why this class, for this court, now (one or two sentences),");
        s.AppendLine("    \"people\": one of the PEOPLES below,");
        s.AppendLine($"    \"dragon\": for Dragonkind only, the colour of its dragon: {string.Join(", ", Races.Dragons.Select(d => d.Colour))},");
        s.AppendLine("    \"half\": for Dragonkind only: \"none\" for pure dragonkind, or the other people it is half of,");
        s.AppendLine($"    \"sex\": {string.Join(" or ", Avatar.Sexes)}, \"age\": {string.Join(", ", Avatar.Ages)}, \"build\": {string.Join(", ", Avatar.Builds.Select(b => b.Name))}, \"height\": {string.Join(", ", Avatar.Heights.Select(h => h.Name))},");
        s.AppendLine($"    \"face\": {string.Join(", ", Avatar.Faces)}, \"eyes\": {string.Join(", ", Avatar.EyeColours)},");
        s.AppendLine($"    \"hair\": {string.Join(", ", Avatar.Hairs.Select(h => h.Name))},");
        s.AppendLine($"    \"style\": Natural, None (shaved), {string.Join(", ", Avatar.Cuts.Select(c => c.Name))}; a man may also wear {string.Join(", ", Avatar.MaleStyles.Select(c => c.Name))}; a woman {string.Join(", ", Avatar.FemaleStyles.Select(c => c.Name))},");
        s.AppendLine($"    \"beard\": {string.Join(", ", Avatar.Beards)}, \"horns\": {string.Join(", ", Avatar.HornStyles)},");
        s.AppendLine($"    \"top\" and \"bottom\" (shirt and trousers): {string.Join(", ", Avatar.Cloths.Select(c => c.Name))} (Class = what the class wears),");
        s.AppendLine($"    \"wear\": {string.Join(", ", Avatar.Wears)}, \"headwear\": {string.Join(", ", Avatar.Headwears)},");
        s.AppendLine("    \"why_body\": why this people and this body (one or two sentences),");
        s.AppendLine($"    \"element\": {string.Join(", ", Elements)} (the element its attacks carry), \"why_element\": one sentence");
        s.AppendLine("  }");
        s.AppendLine("CLASSES (every class at character creation):");
        foreach (var c in Classes.All) s.AppendLine($"- {c.Id} ({c.Name}, {c.Calling}): {c.Text}");
        s.AppendLine("PEOPLES (every people at character creation):");
        foreach (var r in Races.All) s.AppendLine($"- {r.Name}: {r.Text} Good: {r.Good}. Bad: {r.Bad}.");
        s.AppendLine("Your court now: " + string.Join("; ", court.Select(m =>
            $"{m.Name} ({Classes.Get(m.Class).Name}, {(Avatar.Parse(m.Look, m.Class) is { } a ? a.Kind : "your own look: an older human man")})")) + ".");
        return s.ToString();
    }
}
