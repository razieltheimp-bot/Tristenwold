using Godot;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

public partial class SelfTest
{
    /// <summary>
    /// Every class's signature move, limit break and levelled moves have a look of their own (--movefx-only): no two
    /// classes sharing a move's id share its look; cast, each puts its pieces into the world, and a few seconds later
    /// every piece is gone.
    /// </summary>
    async Task MoveFxTest()
    {
        var p = main.PlayerNode;
        await Teleport(new Vector3(-150, 0, -120));
        foreach (var d in Classes.All)
        {
            Check(MoveFx.Has(d.Id, d.Signature.Id), $"{d.Name}'s {d.Signature.Name} has a look of its own ({MoveFx.KeyFor(d.Id, d.Signature.Id)})");
            Check(MoveFx.Has(d.Id, d.Limit.Id), $"{d.Name}'s limit, {d.Limit.Name}, has a look of its own ({MoveFx.KeyFor(d.Id, d.Limit.Id)})");
            foreach (var advance in Advances.Of(d.Id).Where(x => x.Style != MoveStyle.Passive))
                Check(MoveFx.Has(d.Id, advance.Move.Id), $"{d.Name}'s {advance.Move.Name} has a look of its own");
        }
        foreach (var (a, b, move) in new[] { ("Wizard", "Stormdruid", "blast"), ("MartialArtist", "Shapeshifter", "flying_kick"), ("Warlock", "Spiritcaller", "drain_life") })
            Check(MoveFx.KeyFor(a, move) != MoveFx.KeyFor(b, move), $"the {a}'s and the {b}'s {move} look different ({MoveFx.KeyFor(a, move)}, {MoveFx.KeyFor(b, move)})");

        Enemy? foe = null;
        var cast = 0;
        foreach (var d in Classes.All)
        {
            p.Join(d.Id);
            p.Fit();
            await Frames(3);
            var moves = new List<Ability> { d.Signature, p.Limit };
            moves.AddRange(Advances.Of(d.Id).Where(x => x.Style != MoveStyle.Passive).Select(x => x.Move));
            foreach (var a in moves)
            {
                if (foe is null || !IsInstanceValid(foe) || foe.State == EnemyState.Dead)
                {
                    if (foe is not null && IsInstanceValid(foe)) foe.QueueFree();
                    foe = Spawn("bandit_chief", p.GlobalPosition - p.GlobalTransform.Basis.Z * 2.2f + Vector3.Up * 0.3f);
                    foe.Carried = true; // it stands still: the test does the casting
                    await Frames(3);
                }
                var ahead = -p.GlobalTransform.Basis.Z with { Y = 0 };
                foe.GlobalPosition = p.GlobalPosition + ahead.Normalized() * 2.2f + Vector3.Up * 0.3f;
                p.Face(foe.GlobalPosition);
                foe.Stats.Heal(1e9);
                p.Stats.Heal(1e9);
                p.Stats.Restore(1e9, 1e9);
                p.CoolForTest();
                var limit = a == p.Limit;
                if (limit) p.Stats.GainLimit(100);
                var key = MoveFx.KeyFor(limit ? p.Hero.UltimateOf : d.Id, a.Id) ?? "?";
                MoveFx.Played.Clear();
                await Frames(1);
                p.Use(a);
                await Frames(2);
                var played = MoveFx.Played.Contains(key) && MoveFx.Live(p, key) > 0;
                await Until(() => MoveFx.Pieces(p, key) > 0, 1.2);
                Check(played && MoveFx.Pieces(p, key) > 0, $"{d.Name}: {a.Name} plays its own look ({key}, {MoveFx.Pieces(p, key)} pieces)");
                cast++;
                if (p.Possessing) p.Unpossess();
                await Frames(8);
            }
        }
        if (foe is not null && IsInstanceValid(foe)) foe.QueueFree();
        p.Join("Paladin");
        await Until(() => MoveFx.Live(p) == 0, 10);
        Check(MoveFx.Live(p) == 0, $"{cast} moves cast, and every piece of every look is gone again");
    }
}
