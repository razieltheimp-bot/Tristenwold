using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Everyone can be killed (see <see cref="Person"/> and <see cref="Succession"/>): demons up from the Rift, raiders,
/// bandits, or the hero (only while ready to fight, B, as with other players). Killed, someone else takes their place a while later, the same work and the same errands, a
/// new name and face; and that's kept for the whole server, so a post that's changed hands in one hero's world has in
/// everyone's. For a hero who does the killing, it's a crime: a bounty, infamy, and the town remembers.
/// </summary>
public partial class Main
{
    /// <summary>How much of a price on the head striking someone puts there, and killing them.</summary>
    public const int AssaultBounty = 40;

    void WireMortals()
    {
        Person.GenerationOf = id => _city.Generation(id);
        Person.Spared = p => p.Npc.Id.StartsWith(Watch.NpcMark, StringComparison.Ordinal) || p.Npc.Id.StartsWith(Keeping.NpcMark, StringComparison.Ordinal) || p.Npc.Id.StartsWith("store:", StringComparison.Ordinal) // and another hero's, keeping their shop
            || p.Npc.Id.StartsWith("drifter:", StringComparison.Ordinal) || _bonds.Any(b => b.Id == p.Npc.Id) || SharedFolk.Contains(p);
        Person.Slain = Fell;
        _player.Bystander = BystanderAhead;
        _player.StruckPerson += Assaulted;
    }

    /// <summary>Everyone about who can be struck: the town's people, the hand-placed ones, the dwarf cities' folk.</summary>
    IEnumerable<Person> Mortals => _places.People.Concat(_townsfolk).Where(p => IsInstanceValid(p) && !p.Hidden && p.Mortal);

    /// <summary>
    /// Who the hero's basic strike would land on, if not a foe. Only while ready to fight (B), the same switch that
    /// lets a hero's blows reach other players: otherwise a swing near townsfolk just swings.
    /// </summary>
    Person? BystanderAhead(Vector3 at, Vector3 forward, double range)
    {
        if (!_drawn) return null;
        Person? best = null;
        var near = (float)range + 0.6f;
        foreach (var p in Mortals)
        {
            var to = p.GlobalPosition - at;
            if (Math.Abs(to.Y) > 2.5f) continue;
            to.Y = 0;
            var d = to.Length();
            if (d >= near || d > 1.0f && Mathf.RadToDeg(forward.AngleTo(to.Normalized())) > 40) continue;
            (near, best) = (d, p);
        }
        return best;
    }

    /// <summary>The hero's struck someone who isn't a foe: a crime, and the town sees it; killed, it's murder.</summary>
    void Assaulted(Person person, double damage, bool killed)
    {
        var npc = person.Npc;
        var town = TownHere(person.GlobalPosition) ?? npc.HomeId;
        if (killed)
        {
            _standing.Evil(6, $"murdered {npc.Name}, {npc.Occupation}");
            _standing.Wanted(Standing.MurderBounty);
            Repute.Deed(-6, town);
            _city.Renown = Math.Max(0, _city.Renown - 8);
            _hud.Toast($"You've killed {npc.Name}. Murder: {Standing.MurderBounty} crowns on your head, and {(town is null ? "people" : PlaceName(town))} won't forget it.", 7);
        }
        else if (!_struck.Contains(npc.Id))
        {
            _struck.Add(npc.Id);
            _standing.Evil(2, $"attacked {npc.Name} in the street");
            _standing.Wanted(AssaultBounty);
            Repute.Harmed(npc.Id, npc.Name, "attacked them");
            Repute.Deed(-2, town);
            _hud.Toast($"\"Help! Murder!\" {npc.Name} cries out. {AssaultBounty} crowns on your head for it.", 5);
        }
        SyncOutlaw();
        Sound.Ui("error", -6);
    }
    readonly HashSet<string> _struck = [];

    string PlaceName(string town) => _city.PlaceCalled(ReputationBook.Key(town));

    /// <summary>Someone's been killed: the post changes hands, for everyone, and anyone near hears of it.</summary>
    void Fell(Person person, string? by, bool byHero)
    {
        _struck.Remove(person.Npc.Id);
        DoCity(CityAction.NpcFell(person.Npc.Id, by)); // (the post is the id: the same for every holder)
        if (_player.GlobalPosition.DistanceTo(person.GlobalPosition) < 60 && !byHero)
            _hud.Toast($"{person.Npc.Name}, {person.Npc.Occupation}, has been killed{(by is { Length: > 0 } ? $" by {by}" : "")}.", 5);
    }
}
