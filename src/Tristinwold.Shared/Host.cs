namespace Tristinwold.Shared;

/// <summary>Somewhere to send a player's messages: a TCP connection or an HTTP session's mailbox.</summary>
public interface IClientSink
{
    /// <summary>Must not block; called with the host's lock held.</summary>
    void Send(Message message);

    /// <summary>Ends this connection (a newer login for the same player has replaced it). Must not block.</summary>
    void Close() { }
}

/// <summary>
/// Runs a <see cref="ServerCore"/> for real connections: one lock around the rules, delivery to
/// every connected player, Vann's voice, and saving. The TCP listener and the HTTP gateway (which
/// browsers and phones use) both go through it.
/// </summary>
public sealed class SharedWorldHost(
    ServerCore core,
    Action save,
    IVannVoice? voice = null,
    Action<string>? log = null,
    bool spoilers = false,
    AccountStore? accounts = null)
{
    readonly Dictionary<string, string> _accountOf = new(StringComparer.OrdinalIgnoreCase);
    readonly Lock _gate = new();
    readonly Dictionary<string, IClientSink> _sinks = new(StringComparer.OrdinalIgnoreCase);
    readonly Action<string> _log = log ?? (_ => { });

    /// <summary>The time, for telling how often something's been logged (a test's own clock).</summary>
    public Func<DateTime> Now { get; init; } = () => DateTime.UtcNow;

    /// <summary>A player's logins over a session of their own that was still open: when the minute being counted began, how many were logged in it, how many went unlogged, and when the last was.</summary>
    readonly Dictionary<string, (DateTime Since, int Told, int Quiet, DateTime Last)> _again = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The most logins over an open session that get a line each, in any one minute.</summary>
    public const int MostAgainLines = 3;

    /// <summary>
    /// A login over a session that was still open is worth a line: now and then it's a game that crashed and came back.
    /// But a game that's turned away straight after joining joins again a second later, and again, for as long as it's
    /// left running, and a line a second buried the log (and grew it without end). The first few in a minute get their
    /// line; after that it's one line a minute, saying how many there were.
    /// </summary>
    void LogJoinedAgain(string player)
    {
        var now = Now();
        var (since, told, quiet, last) = _again.GetValueOrDefault(player);
        if (told == 0 || now - last > TimeSpan.FromMinutes(1)) (since, told, quiet) = (now, 0, 0); // the first in a while: counted afresh
        if (told < MostAgainLines)
        {
            _log($"{player} joined again: an older session was still open (closed or lost without a goodbye); ended, and the new login takes its place.");
            _again[player] = (since, told + 1, quiet, now);
            return;
        }
        quiet++;
        if (now - since >= TimeSpan.FromMinutes(1))
        {
            _log($"{player} has joined again {quiet} more time{(quiet == 1 ? "" : "s")} in the last minute, each over a session of its own that was still open: its game keeps starting over. Look at that game (its link is being dropped straight after it joins); the server's fine.");
            (since, quiet) = (now, 0);
        }
        _again[player] = (since, told, quiet, now);
    }

    public ServerCore Core => core;

    /// <summary>
    /// The least time between two writes of the world to disk. Every change used to write the whole of it there and then,
    /// with the lock held and the game that sent it waiting on the answer: a hero wearing down a shared deviant sends a blow
    /// four times a second, and a server with a big world spent the whole fight writing, until games gave up waiting on it.
    /// Now a change is written at the next tick once this long has passed since the last write, and when the server stops.
    /// </summary>
    public TimeSpan SaveEvery { get; init; } = TimeSpan.FromSeconds(5);
    long _savedAt = long.MinValue;

    /// <summary>Raised (outside the lock) when a company arrives or leaves, for notifications.</summary>
    public event Action<string>? Joined, Left;

    /// <summary>Logging in and managing characters, before joining.</summary>
    public AccountReply Account(AccountRequest request)
    {
        if (accounts is null) return new AccountReply(false, "This server doesn't keep accounts.", null, []);
        if (!core.PasswordOk(request.ServerPassword)) return new AccountReply(false, "Wrong server password.", null, []);
        lock (_gate)
        {
            var reply = accounts.Handle(request, name => core.Known(name) && accounts.OwnerOf(name) is null);
            if (request.Action is "register" or "create" && reply.Ok) _log($"Account {request.Account.Trim()}: {request.Action}{(request.Character is { } c ? $" {c.Name.Trim()}" : "")}.");
            return reply;
        }
    }

    /// <returns>The player's name, or null if the server turned them away (already told via the sink).</returns>
    public string? Join(Hello hello, IClientSink sink)
    {
        lock (_gate)
        {
            // A character that belongs to an account can only be played by that account, logged in.
            var owner = accounts?.OwnerOf(hello.Player);
            var refusal = accounts is null ? null : owner switch
            {
                null when hello.Account is not null => "That character isn't on your account.",
                not null when !string.Equals(owner, hello.Account, StringComparison.OrdinalIgnoreCase) || !accounts!.Holds(owner, hello.Token)
                    => $"{hello.Player.Trim()} belongs to an account. Log in to play as them.",
                _ => null,
            };
            if (refusal is not null && core.PasswordOk(hello.Password))
            {
                _log($"Rejected {hello.Player}: {refusal}");
                sink.Send(new Rejected(refusal));
                return null;
            }
            _sinks.TryGetValue(hello.Player.Trim(), out var stale);
            var outgoing = core.Connect(hello);
            if (outgoing.Count > 0 && outgoing[0].Message is Rejected rejected)
            {
                _log($"Rejected {hello.Player}: {rejected.Reason}");
                sink.Send(rejected);
                return null;
            }
            var player = hello.Player.Trim();
            var again = stale is not null && stale != sink;
            if (again) stale!.Close();
            _sinks[player] = sink;
            if (owner is not null) _accountOf[player] = owner;
            else _accountOf.Remove(player);
            if (again) LogJoinedAgain(player); // one line, and not one a second from a game that keeps starting over
            else _log($"{player} joined.");
            Deliver(outgoing);
            SaveIfDirty();
        }
        Joined?.Invoke(hello.Player.Trim());
        return hello.Player.Trim();
    }

    public void Receive(string player, Message message)
    {
        if (message is SaveProgress save)
        {
            lock (_gate)
                if (_accountOf.TryGetValue(player, out var account)) accounts?.Store(account, player, save);
            return;
        }
        lock (_gate)
        {
            Deliver(core.Handle(player, message));
            SaveIfDirty();
        }
    }

    /// <summary>Only the sink that joined last counts, so a stale connection can't log a player out.</summary>
    public void Leave(string player, IClientSink sink)
    {
        lock (_gate)
        {
            if (!_sinks.TryGetValue(player, out var current) || current != sink) return;
            _sinks.Remove(player);
            Deliver(core.Disconnect(player));
            SaveIfDirty();
            _log($"{player} left.");
        }
        Left?.Invoke(player);
    }

    public void Tick()
    {
        lock (_gate)
        {
            Deliver(core.Tick());
            SaveIfDirty();
        }
    }

    public string Dm(string line)
    {
        lock (_gate)
        {
            if (line.Trim().Equals("save", StringComparison.OrdinalIgnoreCase))
            {
                core.Dirty = true;
                SaveIfDirty(now: true);
                return "Saved.";
            }
            var (reply, outgoing) = core.Dm(line);
            Deliver(outgoing);
            SaveIfDirty();
            return reply;
        }
    }

    public void SaveNow()
    {
        lock (_gate)
        {
            core.Dirty = true;
            SaveIfDirty(now: true);
        }
    }

    // Lock held. A change waits for the next write that's due (see SaveEvery); the accounts' file keeps its own time.
    void SaveIfDirty(bool now = false)
    {
        try { accounts?.Flush(now); }
        catch (Exception ex) { _log($"Could not save the accounts: {ex.Message}"); }
        if (!core.Dirty) return;
        if (!now && _savedAt != long.MinValue && Environment.TickCount64 - _savedAt < SaveEvery.TotalMilliseconds) return;
        core.Dirty = false;
        _savedAt = Environment.TickCount64;
        try { save(); }
        catch (Exception ex) { _log($"Could not save the campaign: {ex.Message}"); }
    }

    /// <summary>A snapshot of the city that nothing else holds: the same on the wire, whatever happens to the city next.</summary>
    public static CitySnapshot Frozen(CitySnapshot s) => (CitySnapshot)Wire.Decode(Wire.Encode(s));

    // Lock held. Vann's lines go out once his voice has worded them.
    void Deliver(IReadOnlyList<Outgoing> outgoing)
    {
        foreach (var o in outgoing)
        {
            if (voice is not null && o.Scene is not null && o.Message is Notice notice)
                _ = VoiceAsync(o, notice, [.. core.State.VannMemory]);
            else
                Send(o);
        }
    }

    async Task VoiceAsync(Outgoing o, Notice notice, List<string> recent)
    {
        string? line = null;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            line = await voice!.SpeakAsync(o.Scene!, recent, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { }
        lock (_gate) Send(o with { Message = notice with { Text = line ?? notice.Text } });
    }

    ChatLine? _printed;

    // Lock held.
    void Send(Outgoing o)
    {
        // The city as it stands now, copied while nothing can change it. Sent as the live city, it was written out later,
        // outside the lock, while the world went on changing under it; when that went wrong the whole batch it was in was
        // lost, blows between heroes and all.
        var message = o.Message is CitySnapshot city ? Frozen(city) : o.Message;
        foreach (var (name, sink) in _sinks)
        {
            var wanted = o.To is null
                ? !name.Equals(o.Except, StringComparison.OrdinalIgnoreCase)
                : name.Equals(o.To, StringComparison.OrdinalIgnoreCase);
            if (wanted) sink.Send(message);
        }
        // The chat, once a line however many it goes to: whoever runs the server reads along (whispers only with spoilers).
        if (o.Message is Chat { Line: var line } && !ReferenceEquals(line, _printed) && (spoilers || line.Channel != ChatChannel.Whisper))
        {
            _printed = line;
            _log($"[{(line.Channel == ChatChannel.Guild ? line.Guild : line.Channel == ChatChannel.Whisper ? $"to {line.To}" : line.Channel.ToString().ToLowerInvariant())}] {line.From}{(line.Bot ? " (bot)" : "")}: {line.Text}");
        }
        // The host may be playing too: only public news is printed, unless asked for spoilers.
        if (o.Message is Notice { Kind: not NoticeKind.Error } n && (spoilers || (o.To is null && n.Kind != NoticeKind.Vann)))
            _log($"{(o.To is null ? "all" : o.To)}: {(n.From is null ? "" : n.From + ": ")}{n.Text}");
    }
}
