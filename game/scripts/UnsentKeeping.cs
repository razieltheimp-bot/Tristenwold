using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Shared;

namespace Tristinwold.Game;

/// <summary>
/// What the game still had to tell its server when it was last saved, kept on this device beside the save (see
/// <see cref="UnsentBook"/>): the things done to the city while the link was down, and, for a logged-in character,
/// the save itself. A game shut while the server couldn't be reached starts again from where it was shut, and what
/// was done goes to the server then, rather than all of it being lost.
/// </summary>
public partial class Main
{
    /// <summary>The mark of the save the server's known to hold, and of the one last written here.</summary>
    string _serverHas = UnsentBook.Mark(null), _localMark = "";
    /// <summary>The mark of the save on this device as the server would hold it (without the city): what <see cref="_serverHas"/> is set beside.</summary>
    string _localSent = "";
    bool _unsentKept, _saveOnItsWay;
    double _unsentTick;
    string? _resumeNote;

    string UnsentPath => _savePath + ".unsent";

    /// <summary>
    /// Starting: the save to play. Usually the one given (the server's, for a logged-in character); the one on this
    /// device instead, when the game was shut before the server could be told of it and the server's heard nothing
    /// since. What was done to the city and never sent is held again, to go with the server's first word.
    /// </summary>
    string? ResumeUnsent(string? stored, bool scripted)
    {
        _serverHas = UnsentBook.Mark(Choice.Save);
        if (!Godot.FileAccess.FileExists(UnsentPath)) return stored;
        var local = Godot.FileAccess.FileExists(_savePath) ? Godot.FileAccess.GetFileAsString(_savePath) : null;
        var kept = scripted ? null : UnsentBook.FromJson(Godot.FileAccess.GetFileAsString(UnsentPath));
        var (useLocal, actions) = UnsentBook.Resume(kept, SharedWorld, Choice.Account is not null, Choice.Save, local);
        if (!useLocal && actions.Count == 0)
        {
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(UnsentPath)); // another server, another save, or the server's moved on: it's no use now
            return stored;
        }
        _unsentKept = true;
        _unshared.AddRange(actions);
        var things = actions.Count == 0 ? "" : $" {actions.Count} thing{(actions.Count == 1 ? "" : "s")} you did in the city go{(actions.Count == 1 ? "es" : "")} to the server now.";
        _resumeNote = useLocal
            ? $"The server never got your last save, so you're carrying on from the one on this device.{things}"
            : $"The server couldn't be reached when you last stopped.{things}";
        return useLocal ? local : stored;
    }

    /// <summary>Said once the game's up: that it picked up from this device's save, or has things to send.</summary>
    void TellResumed()
    {
        if (_resumeNote is not { } note) return;
        _resumeNote = null;
        _hud.Toast(note, 12);
        _hud.Log(note);
    }

    /// <summary>
    /// With a save just written: what the server hasn't had is written beside it, or the note taken away when it has
    /// everything. Messages given to a link that's up are on their way and aren't counted, unless the game's leaving.
    /// </summary>
    void KeepUnsent(string json, bool leaving = false)
    {
        if (_client is null) return;
        _localMark = UnsentBook.Mark(json);
        _localSent = UnsentBook.Mark(_forServer ?? json);
        var held = _unshared.ToList();
        if (leaving || _client.Status != ClientStatus.Connected)
            held.AddRange(_client.Unsent.OfType<CityTrade>().Select(t => t.Action));
        if (UnsentBook.Keep(SharedWorld, Choice.Account is not null, _serverHas, _localMark, held, _localSent) is not { } keep)
        {
            DropUnsent();
            return;
        }
        using var file = Godot.FileAccess.Open(UnsentPath, Godot.FileAccess.ModeFlags.Write);
        file?.StoreString(keep.ToJson());
        _unsentKept = true;
    }

    void DropUnsent()
    {
        if (!_unsentKept) return;
        _unsentKept = false;
        if (Godot.FileAccess.FileExists(UnsentPath)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(UnsentPath));
    }

    /// <summary>The server has this save for certain (it said so, or the link's handed it over).</summary>
    void ServerHasSave(string json)
    {
        _serverHas = UnsentBook.Mark(json);
        _saveOnItsWay = false;
    }

    /// <summary>Once a second: a save that's reached the server is noted, and with nothing left to send the note beside the save goes.</summary>
    void TendUnsent(double delta)
    {
        if (_client is null || (_unsentTick += delta) < 1) return;
        _unsentTick = 0;
        if (_client.Status != ClientStatus.Connected) return;
        var waiting = _client.Unsent;
        if (_saveOnItsWay && _lastSent is not null && !waiting.Any(m => m is SaveProgress)) ServerHasSave(_lastSent);
        if (_unsentKept && _unshared.Count == 0 && !waiting.Any(m => m is CityTrade) && (Choice.Account is null || _localSent == _serverHas)) DropUnsent();
    }

    /// <summary>Leaving, with the link shut: whatever it never sent is kept beside the last save.</summary>
    void LeaveUnsent(string json)
    {
        if (_client is null) return;
        if (_saveOnItsWay && _lastSent is not null && !_client.Unsent.Any(m => m is SaveProgress)) ServerHasSave(_lastSent);
        KeepUnsent(json, leaving: true);
    }

    // ---- for the self-test ----
    public UnsentBook? UnsentKeptForTest => Godot.FileAccess.FileExists(UnsentPath) ? UnsentBook.FromJson(Godot.FileAccess.GetFileAsString(UnsentPath)) : null;
    public int HeldForServerForTest => _unshared.Count;
    public void TendUnsentForTest() => TendUnsent(1);
    /// <summary>Plays as a logged-in character (or not), as far as saving goes.</summary>
    public void AccountForTest(string? account) => Choice = Choice with { Account = account };
    public void LinkRefusedForTest(Message m) => LinkRefused(m);
}
