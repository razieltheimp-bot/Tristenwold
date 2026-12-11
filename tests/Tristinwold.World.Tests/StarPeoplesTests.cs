using Tristinwold.World;

namespace Tristinwold.World.Tests;

/// <summary>Nobody out in the dark is of Tristinwold's peoples: every world has its own, beast-headed, and no two worlds' alike.</summary>
public class StarPeoplesTests
{
    [Fact]
    public void A_worlds_people_are_always_the_same_people()
    {
        foreach (var w in TheVoid.Neighbours)
        {
            var (a, b) = (StarPeoples.Of(w), StarPeoples.Of(w));
            Assert.Equal(a, b);
            Assert.Contains(a.Beast, StarPeoples.Beasts);
            Assert.Contains(a.Hide, StarPeoples.Hides);
            Assert.InRange(a.Height, 0.75f, 1.4f);
            Assert.StartsWith("the ", a.Name);
            Assert.Equal($"hybrid:{a.Beast}:{a.Hide}", a.Look);
        }
    }

    [Fact]
    public void No_two_of_the_near_worlds_have_the_same_people()
    {
        var all = TheVoid.Neighbours.Select(StarPeoples.Of).ToList();
        Assert.Equal(all.Count, all.Select(p => p.Name).Distinct().Count());
        Assert.Equal(all.Count, all.Select(p => (p.Beast, p.Hide, p.Height, p.Horns, p.Spines, p.Glow)).Distinct().Count());
    }

    [Fact]
    public void Across_many_worlds_they_vary_every_way_they_can()
    {
        var many = Enumerable.Range(1, 400).Select(i => StarPeoples.Of(i * 7919)).ToList();
        Assert.Equal(StarPeoples.Beasts.Length, many.Select(p => p.Beast).Distinct().Count());
        Assert.True(many.Select(p => p.Hide).Distinct().Count() >= StarPeoples.Hides.Length - 1);
        Assert.Equal(4, many.Select(p => p.Horns).Distinct().Count());
        Assert.Contains(many, p => p.Glow);
        Assert.Contains(many, p => !p.Glow);
        Assert.Contains(many, p => p.Spines == 0);
        Assert.Contains(many, p => p.Spines >= 5);
        Assert.Contains(many, p => p.Height < 0.9f);
        Assert.Contains(many, p => p.Height > 1.25f);
        Assert.True(many.Select(p => p.Name).Distinct().Count() > 300);
    }

    [Fact]
    public void One_of_them_is_a_little_their_own()
    {
        var p = StarPeoples.Of(TheVoid.Neighbours[0]);
        var some = Enumerable.Range(0, 12).Select(n => StarPeoples.One(p, n)).ToList();
        Assert.True(some.Select(s => s.Height).Distinct().Count() > 3);
        Assert.All(some, s => Assert.InRange(s.Height / p.Height, 0.93f, 1.07f));
        Assert.Equal(StarPeoples.One(p, 3), StarPeoples.One(p, 3));
    }
}
