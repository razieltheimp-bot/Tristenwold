using Godot;

namespace Tristinwold.Game;

/// <summary>A shapeshifter in a beast's body: harder hitting and harder to hurt, until they change again.</summary>
public partial class Player
{
    /// <summary>The shapes this hero knows (see <see cref="Tristinwold.World.ForestBook"/>): the game fills this in.</summary>
    public Func<IReadOnlyList<string>>? Shapes { get; set; }

    /// <summary>The shape they've worn the most (the game fills this in): what a half-form reaches for out of beast form.</summary>
    public Func<string?>? FavouriteShape { get; set; }

    /// <summary>What a half-form would merge them with right now, or is merged with: the beast they're wearing, else their favourite.</summary>
    public string? HalfFormKind => _hybrid ?? _form ?? FavouriteShape?.Invoke() ?? Shapes?.Invoke().FirstOrDefault();

    string? _hybrid;
    double _hybridMight = 1;

    string? _form;
    Body? _own, _beast;
    double _formMight = 1;

    public string? Form => _form;

    /// <summary>Seconds for a beast body to mend from nothing, out of it.</summary>
    public const double BeastMends = 30;

    double _beastBody = -1, _beastBodyMax; // -1: never yet worn
    bool _beastMending;

    /// <summary>
    /// The beast body's own health, spent before the shapeshifter's: what's left of it, and all it has. It's the same
    /// body whichever shape it takes (shifting doesn't make it whole), and it mends only while they're in their own.
    /// </summary>
    public double BeastBody => _form is not null ? Math.Max(0, _beastBody) : 0;
    public double BeastBodyMax => _form is not null ? _beastBodyMax : 0;

    /// <summary>Broken (killed in it), the beast body can't be worn again until it's whole.</summary>
    public double BeastMendingFor => _beastMending ? Math.Max(0, (_beastBodyMax - _beastBody) / _beastBodyMax * BeastMends) : 0;

    void TickBeastBody(double delta)
    {
        if (_form is not null || _beastBody < 0 || _beastBody >= _beastBodyMax) return;
        _beastBody = Math.Min(_beastBodyMax, _beastBody + _beastBodyMax / BeastMends * delta);
        if (_beastBody >= _beastBodyMax && _beastMending)
        {
            _beastMending = false;
            Said?.Invoke("Your beast body is whole again: you can take its shape.");
        }
    }

    /// <summary>
    /// Killed in a beast's shape, the shapeshifter isn't: the beast falls away from them and they stand up out of it,
    /// themselves again and whole; and the beast body has to mend before it can be worn again.
    /// </summary>
    void BeastBreaks()
    {
        LeaveBeastForm();
        _beastBody = 0;
        _beastMending = true;
        Stats.Heal(Stats.MaxHealth);
        LastHitBy = null;
        Effects.Burst(GetParent(), GlobalPosition + Vector3.Up, Tristinwold.Deviant.DamageKind.Poison, 2.4f);
        Said?.Invoke($"The beast's body falls away from you, and you stand up out of it, yourself and whole. It needs {BeastMends:0} seconds to mend before you can wear it again.");
    }

    /// <summary>On to the next shape studied, and after the last, back to their own body.</summary>
    void Shift(double might)
    {
        if (_possessing) return; // in a half-form: one body at a time
        if (_form is null && _beastMending) { Said?.Invoke($"Your beast body is still mending: {BeastMendingFor:0} seconds more."); return; }
        var shapes = Shapes?.Invoke() ?? [];
        var next = _form is null ? shapes.FirstOrDefault() : shapes.SkipWhile(s => s != _form).Skip(1).FirstOrDefault();
        Effects.Burst(GetParent(), GlobalPosition + Vector3.Up, Tristinwold.Deviant.DamageKind.Poison, 1.6f);
        if (_form is not null)
        {
            Stats.DamageMult /= _formMight;
            Stats.Armor -= 20;
            _beast?.QueueFree();
            _beast = null;
            if (_own is not null) Wear(_own);
            _own = null;
        }
        _form = next;
        if (next is null) { Said?.Invoke("You come back to yourself."); return; }
        _own = Figure;
        _beast = Body.For(next);
        AddChild(_beast);
        Wear(_beast);
        _formMight = 1 + might;
        Stats.DamageMult *= _formMight;
        Stats.Armor += 20;
        _beastBodyMax = Stats.MaxHealth * Math.Clamp(0.75 + might * 0.5, 0.75, 1.5); // a beast's bulk: as much again as their own, near enough
        _beastBody = _beastBody < 0 ? _beastBodyMax : Math.Min(_beastBody, _beastBodyMax); // the same body as last time, as hurt as it was
        Said?.Invoke($"You take the shape: {Tristinwold.World.ForestBook.ShapeName(next)}.");
    }

    /// <summary>Back to their own body from a beast's, if they're in one (before a half-form, which is built on their own).</summary>
    void LeaveBeastForm()
    {
        if (_form is null) return;
        Stats.DamageMult /= _formMight;
        Stats.Armor -= 20;
        _beast?.QueueFree();
        _beast = null;
        if (_own is not null) Wear(_own);
        _own = null;
        _form = null;
    }

    /// <summary>
    /// The shapeshifter's limit break: the beast they're wearing as they call it, or else the one they've worn the most,
    /// and their own people in one body, standing tall, furred, with the beast's head and tail, stronger than either,
    /// for a while; then back to themselves, and the gauge to fill again. The beast forms stay as long as they like;
    /// this one doesn't.
    /// </summary>
    bool HalfForm(double seconds, double might)
    {
        if (HalfFormKind is not { } kind) { Said?.Invoke("You know no beast's shape yet."); return false; }
        LeaveBeastForm();
        _hybrid = kind;
        var (race, sex) = (Appearance?.Race ?? "human", Appearance?.Sex == "Female" ? Tristinwold.World.Sex.Female : Tristinwold.World.Sex.Male);
        var seed = (ulong)Company.GetHashCode();
        _hybridMight = 1 + might;
        Fit();
        Effects.Burst(GetParent(), GlobalPosition + Vector3.Up, Tristinwold.Deviant.DamageKind.Poison, 2.2f);
        Possess(() => (Body?)Tristinwold.Game.Figure.Human($"hybrid:{kind}", race, sex, Tristinwold.World.LifeStage.Adult, seed, Hybrids.Fur(kind)) ?? Body.For(kind), 1.12f, seconds, () =>
        {
            _hybrid = null;
            Fit();
            Effects.Burst(GetParent(), GlobalPosition + Vector3.Up, Tristinwold.Deviant.DamageKind.Poison, 1.6f);
            Said?.Invoke("You come back to yourself.");
        });
        Said?.Invoke($"The half-form: {Hybrids.Name(kind)}!");
        return true;
    }
}

/// <summary>The half-forms a shapeshifter can hold: what each beast lends the body, by name and by colour of coat.</summary>
public static class Hybrids
{
    public static string Name(string kind) => kind switch
    {
        "wolf" => "the Wolf-Blooded", "ice_wolf" => "the Frost-Blooded", "bear" => "the Bear-Blooded", "boar" => "the Boar-Blooded", "giant_rat" => "the Rat-Blooded",
        "fox" => "the Fox-Blooded", "mud_crab" => "the Shell-Blooded", "deathcrest_ape" => "the Crest-Blooded", _ => kind,
    };

    /// <summary>The beast alone, from a kind that may carry a hide of its own ("wolf:3ac8b0": the peoples of other worlds, see StarPeoples).</summary>
    public static string Kind(string spec) => spec.IndexOf(':') is var cut and >= 0 ? spec[..cut] : spec;

    /// <summary>What a beast-headed people of another world wear over their hides ("kind:hide:cloth"), if they wear anything.</summary>
    public static Color? Cloth(string spec) => spec.Split(':') is [_, _, var cloth, ..] ? new Color(cloth) : null;

    public static Color Fur(string kind) => kind.Split(':') is [_, var hide, ..] ? new Color(hide) : new(kind switch
    {
        "wolf" => "#5a5a60", "ice_wolf" => "#d8e4f0", "bear" => "#4a3222", "boar" => "#4a3a30", "giant_rat" => "#6a5848",
        "fox" => "#c0602a", "mud_crab" => "#6a7a5a", "deathcrest_ape" => "#3a2a24", _ => "#5a5a60",
    });
}
