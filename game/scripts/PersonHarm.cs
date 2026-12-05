using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Everyone can die (see <see cref="Succession"/>): townsfolk, shopkeepers, quest givers. Demons, raiders, bandits and
/// anything else hostile that comes close strikes them; heroes can cut them down. Killed, they fall where they stand,
/// and a while later someone else is there in their place: the same work and the same errands, another name and face.
/// It's the same for everyone on the server: killed in someone else's world, they're someone else in yours too.
/// </summary>
public partial class Person
{
    /// <summary>How hurt they can get before they die: the guards and the dwarves take the most.</summary>
    public double MaxHealth => Npc.Race == "dwarf" ? 140 : Role == Defender.Guards || (Look ?? "") is "guard" or "warmaster" ? 160 : Npc.Age is > 0 and < 14 ? 40 : 80;
    public double Health { get; private set; } = -1;
    public bool Dead { get; private set; }
    /// <summary>Which holder of this post they are: 0 the first, 1 the one after them, and so on.</summary>
    public int Generation { get; private set; }
    Npc? _first;
    double _hitBy, _backIn, _lookedUp;

    /// <summary>How long a post stands empty after its holder is killed.</summary>
    public const double ReplacedAfter = 90;

    /// <summary>The game's hooks: how many times a post has changed hands (for everyone), and what to do when someone's killed.</summary>
    public static Func<string, int>? GenerationOf;
    public static Action<Person, string?, bool>? Slain;
    /// <summary>Who can't be killed: the hero's own people (on watch, keeping a place), drifters, the immortals.</summary>
    public static Func<Person, bool>? Spared;

    public bool Mortal => !Captive && Spared?.Invoke(this) != true;

    /// <summary>The face they wear: the post's own the first time, and another for each who comes after.</summary>
    ulong FaceSeed => (ulong)WorldGen.StableHash(Generation > 0 ? $"{(_first ?? Npc).Id}#{Generation}" : Npc.Id);

    void BuildFigure()
    {
        if (Figure is not null && IsInstanceValid(Figure)) { RemoveChild(Figure); Figure.QueueFree(); }
        var look = Look ?? LookFor(Npc, Captive);
        Figure = (Generation == 0 && Humans.BuiltOn(look) is { } drifter ? Tristinwold.Game.Figure.Human(look, drifter) : null)
            ?? (Humans.Enabled ? Tristinwold.Game.Figure.Human(look, Npc.Race, Npc.Sex, Ageing.Stage(Npc.Race, Math.Max(1, Npc.Age)), FaceSeed) : null)
            ?? Tristinwold.Game.Body.For(look);
        AddChild(Figure);
    }

    /// <summary>The post's holder now: the first one, or whoever's taken over since they were killed.</summary>
    void TakeOver()
    {
        _first ??= Npc;
        var gen = GenerationOf?.Invoke(_first.Id) ?? 0;
        if (gen <= Generation && Health >= 0) return;
        Generation = gen;
        Npc = Succession.Successor(_first, gen);
        Health = MaxHealth;
    }

    /// <summary>
    /// Dead, and waiting to be replaced; or alive, and someone hostile close enough to strike them; or killed in
    /// another hero's world, and someone else here now. True while they're dead (nothing else to do).
    /// </summary>
    bool Mortality(double delta)
    {
        if (Dead)
        {
            if ((_backIn -= delta) > 0) return true;
            Return();
            return false;
        }
        if ((_lookedUp -= delta) <= 0)
        {
            _lookedUp = 3 + GD.Randf();
            if ((GenerationOf?.Invoke((_first ?? Npc).Id) ?? 0) > Generation) { TakeOver(); BuildFigure(); RefreshPlate(); } // killed somewhere else: someone else now
        }
        if (!Mortal || (_hitBy -= delta) > 0) return false;
        _hitBy = 0.5;
        Survey(GetTree());
        foreach (var e in Menace)
        {
            if (!Standing(e) || e.Allied || e.Friendly || e.Watch || e.Leader is not null || e.Bond is not null) continue;
            if (e.GlobalPosition.DistanceTo(GlobalPosition) > e.Kind.Reach + 1.2f) continue;
            _hitBy = Math.Max(0.8, e.Kind.AttackSeconds * 1.4);
            e.Figure.Attack();
            Harm(e.Kind.Damage * (e.Named || e.DeviantId is not null ? 2.2 : 1.4), e.Stats.Name, false);
            break;
        }
        return Dead;
    }

    /// <summary>Struck: by a demon, a raider, a bandit, or a hero. Down to nothing, they die.</summary>
    public void Harm(double damage, string? by, bool byHero)
    {
        if (Dead || !Mortal || damage <= 0) return;
        if (Health < 0) Health = MaxHealth;
        Health -= damage;
        Figure.Hurt();
        if (Health > 0)
        {
            if (_fear is Fear.Calm or Fear.Returning && !byHero) Panic();
            return;
        }
        Die(by, byHero);
    }

    void Die(string? by, bool byHero)
    {
        Dead = true;
        Health = 0;
        _backIn = ReplacedAfter;
        _fear = Fear.Calm;
        _foe = null;
        Figure.Die();
        _layer = CollisionLayer;
        CollisionLayer = 0;
        _plate.Visible = false;
        var body = Figure;
        GetTree().CreateTimer(6).Timeout += () => { if (IsInstanceValid(body) && Dead) body.Visible = false; };
        Slain?.Invoke(this, by, byHero);
    }

    /// <summary>The post filled again: someone else, at the same spot.</summary>
    void Return()
    {
        Dead = false;
        TakeOver();
        Health = MaxHealth;
        if (_home != Vector3.Zero) GlobalPosition = _home;
        BuildFigure();
        CollisionLayer = _layer == 0 ? 1 : _layer;
        _plate.Visible = true;
        RefreshPlate();
    }

    void RefreshPlate() => Mark(_plate.Text.StartsWith("! ", StringComparison.Ordinal));

    // ---- for the self-test ----
    public void ReturnNowForTest() => _backIn = 0;
}
