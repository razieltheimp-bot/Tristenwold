using Tristinwold.Deviant;

namespace Tristinwold.World;

/// <summary>
/// Everyone in the world can die: townsfolk, shopkeepers, quest givers, the lot, to demons, raiders, or heroes. Someone
/// takes their place: the same work, the same post and the same errands to give, but another person, with another name
/// and another face. Kept for everyone on the server: how many times each post has changed hands.
/// </summary>
public static class Succession
{
    /// <summary>Who holds a post now, the <paramref name="generation"/>-th since the first: another name, and another age and sex, the same work.</summary>
    public static Npc Successor(Npc first, int generation)
    {
        if (generation <= 0) return first;
        var rng = new Rng((ulong)WorldGen.StableHash($"{first.Id}#{generation}"));
        var sex = rng.Chance(0.5) ? Sex.Male : Sex.Female;
        var name = Names.Person(rng, sex);
        if (first.Name.StartsWith("Thane ", StringComparison.Ordinal)) name = $"Thane {name}";
        else if (first.Name.StartsWith("Captain ", StringComparison.Ordinal)) name = $"Captain {name}";
        var age = first.Age <= 0 ? first.Age : Math.Max(16, first.Age + rng.Next(31) - 15);
        return first with
        {
            Name = name, Sex = sex, Age = age,
            Backstory = $"{name} took over as {first.Occupation} when {first.Name} was killed, and doesn't like to talk about it.",
        };
    }
}
