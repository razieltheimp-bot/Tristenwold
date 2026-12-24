using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Tristinwold.Shared;

/// <summary>
/// The game's link to the shared world over the HTTP gateway: join once, then sync, posting what
/// the game has to say and collecting what is waiting for it. Plain HTTPS gets through anything a
/// web page does, so this is how phones reach a server through a Cloudflare tunnel. Messages are
/// only dropped from the outbox once the server has them. Each is numbered, so a server that had
/// them already (it took them, but its answer never came) doesn't take them twice.
/// <para>
/// What it must never do is send the same thing for ever. A sync the server won't take used to be sent again a second
/// later, after joining again, with everything still in it: a save that had outgrown what the server takes kept one
/// game joining once a second for days. So: a sync carries only so much at a time; a message bigger than this server
/// takes isn't sent at all, and the game's told (<see cref="TryTakeRefused"/>); one the server answers "too large" or
/// "can't read that" to is given up the same way; only the newest save waiting goes; and the wait between tries
/// starts over only when a sync has got through, not when a join has.
/// </para>
/// <para>
/// It syncs twice a second while the game is busy (another hero about, a fight on), and only every
/// few seconds while it isn't: every request through Cloudflare counts against the server's daily
/// allowance, and one idle game syncing twice a second all day would spend it alone. Anything but a
/// position (a word, a trade, a save) goes out at once either way.
/// </para>
/// </summary>
public sealed class HttpGameClient : IGameLink
{
    readonly ConcurrentQueue<Message> _inbox = new();
    readonly ConcurrentQueue<(long Number, Message Message)> _outbox = new();
    /// <summary>Given up on: the server can't take them. Still counted as unsent till the game takes them from here.</summary>
    readonly Queue<Message> _refused = new();
    /// <summary>The most this server takes in one message: the old limit until its welcome says more.</summary>
    volatile int _most = Wire.OldMaxLineBytes;
    /// <summary>About the most one sync carries, when there's more than one message to go (one alone goes whatever its size, up to what the server takes).</summary>
    public int SyncBudget { get; init; } = 2 * 1024 * 1024;
    /// <summary>This run of the game, and how many messages it has had to say: the server takes each number once.</summary>
    readonly string _run = Guid.NewGuid().ToString("N");
    long _said;
    readonly CancellationTokenSource _cts = new();
    readonly Func<Hello> _hello;
    readonly HttpClient _http;
    Task? _loop;
    volatile bool _sending;
    volatile bool _busy = true;
    readonly SemaphoreSlim _wake = new(0);

    public ClientStatus Status { get; private set; } = ClientStatus.Disconnected;
    public string? LastError { get; private set; }
    /// <summary>Between syncs while busy; never closer together than this.</summary>
    public TimeSpan Interval { get; init; } = TimeSpan.FromMilliseconds(500);
    /// <summary>Between syncs while nothing's going on (well inside the gateway's session timeout).</summary>
    public TimeSpan IdleInterval { get; init; } = TimeSpan.FromSeconds(5);

    public HttpGameClient(string address, Func<Hello> hello, HttpMessageHandler? handler = null)
    {
        _hello = hello;
        _http = new HttpClient(handler ?? new HttpClientHandler()) { BaseAddress = new Uri(address.TrimEnd('/') + "/"), Timeout = TimeSpan.FromSeconds(15) };
    }

    /// <summary>Busy (another hero about, a fight on) syncs at <see cref="Interval"/>; idle, at <see cref="IdleInterval"/>.</summary>
    public void Pace(bool busy)
    {
        var was = _busy;
        _busy = busy;
        if (busy && !was) Wake(); // something's started: don't sit out the rest of an idle wait
    }

    void Wake()
    {
        if (_wake.CurrentCount == 0) _wake.Release();
    }

    public void Start() => _loop ??= Task.Run(() => RunAsync(_cts.Token));

    public void Send(Message message)
    {
        if (Status == ClientStatus.Rejected) return;
        lock (_gate) _outbox.Enqueue((++_said, message)); // numbered in the order they'll be sent
        if (message is not Moved) Wake(); // only a position can wait for the next sync
    }

    public bool TryReceive(out Message message) => _inbox.TryDequeue(out message!);

    public bool TryTakeRefused(out Message message)
    {
        lock (_gate) return _refused.TryDequeue(out message!);
    }

    /// <summary>What's on its way in a sync that hasn't been answered, then what's waiting behind it (each with its size on the wire).</summary>
    readonly List<(long Number, Message Message, int Bytes)> _pending = [];
    readonly object _gate = new();

    public IReadOnlyList<Message> Unsent
    {
        get { lock (_gate) return [.. _refused, .. _pending.Select(p => p.Message), .. _outbox.Select(o => o.Message)]; }
    }

    /// <summary>Gives up on one message waiting to go (under the gate): the server can't take it, and the game's to be told.</summary>
    void Refuse(int index, string why)
    {
        _refused.Enqueue(_pending[index].Message);
        _pending.RemoveAt(index);
        LastError = why;
    }

    async Task RunAsync(CancellationToken ct)
    {
        var delay = TimeSpan.FromSeconds(1);
        string? session = null;
        var single = false; // one message to a sync, while finding the one the server won't take
        var pending = _pending; // only this loop changes it; the game only reads it, under the gate
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (session is null)
                {
                    Status = ClientStatus.Connecting;
                    var (code, joined) = await PostAsync("v1/join", Wire.Encode(_hello()), ct).ConfigureAwait(false);
                    Take(joined);
                    if (code == HttpStatusCode.Forbidden || joined.Messages.Any(m => m is Rejected))
                    {
                        Status = ClientStatus.Rejected;
                        LastError ??= "The server turned us away.";
                        return;
                    }
                    if (code != HttpStatusCode.OK || joined.Session is null) throw new HttpRequestException(joined.Error ?? $"join failed ({(int)code})");
                    session = joined.Session; // the wait between tries starts over when a sync gets through, not here: see the class's notes
                }

                while (_wake.CurrentCount > 0) _wake.Wait(0); // whatever woke us goes out with this sync
                List<(long Number, Message Message, int Bytes)> batch;
                bool more;
                lock (_gate)
                {
                    while (_outbox.TryDequeue(out var m)) pending.Add((m.Number, m.Message, Encoding.UTF8.GetByteCount(Wire.Encode(m.Message))));
                    // Only the latest position matters; the ones before it would only be played back late.
                    for (var i = pending.FindLastIndex(m => m.Message is Moved) - 1; i >= 0; i--)
                        if (pending[i].Message is Moved) pending.RemoveAt(i);
                    // And only the newest save: each is the whole of the character, and the ones before it are spent.
                    for (var i = pending.FindLastIndex(m => m.Message is SaveProgress) - 1; i >= 0; i--)
                        if (pending[i].Message is SaveProgress) pending.RemoveAt(i);
                    // More than this server takes in one message never goes: it would only be turned away, every time.
                    for (var i = pending.Count - 1; i >= 0; i--)
                        if (pending[i].Bytes > _most - Wire.Headroom)
                            Refuse(i, $"The server can't take a message that large ({pending[i].Bytes / 1048576.0:0.0} MB).");
                    // So much at a time, oldest first, and always at least one.
                    var count = 0;
                    for (long sum = 0; count < pending.Count && (count == 0 || !single && sum + pending[count].Bytes <= SyncBudget); count++) sum += pending[count].Bytes;
                    batch = pending.GetRange(0, count);
                    more = count < pending.Count;
                }
                _sending = batch.Count > 0;
                var (status, synced) = await PostAsync("v1/sync", JsonSerializer.Serialize(new SyncRequest(session, [.. batch.Select(p => p.Message)], _run, [.. batch.Select(p => p.Number)]), Wire.Options), ct).ConfigureAwait(false);
                if (status == HttpStatusCode.Unauthorized) { session = null; continue; } // timed out: join again, keep what we had to say
                // Only the game server's own word counts for a "can't read that": something in between (a tunnel's error page) saying 400 isn't it.
                var unreadable = status == HttpStatusCode.BadRequest && synced.Error is { } said && said.StartsWith("bad json", StringComparison.Ordinal);
                if ((status == HttpStatusCode.RequestEntityTooLarge || unreadable) && batch.Count > 0)
                {
                    // The server itself says it can't take this (too large, or it can't read it): sending it again won't help.
                    // With several in the sync they go one at a time, to find the one; that one is given up, and the game told.
                    lock (_gate)
                    {
                        if (batch.Count == 1 && pending.Count > 0 && pending[0].Number == batch[0].Number)
                            Refuse(0, status == HttpStatusCode.RequestEntityTooLarge ? "The server said that was too large to take." : $"The server couldn't read that ({synced.Error}).");
                        else single = true;
                    }
                    continue;
                }
                if (status != HttpStatusCode.OK) throw new HttpRequestException(synced.Error ?? $"sync failed ({(int)status})");
                lock (_gate) pending.RemoveRange(0, Math.Min(batch.Count, pending.Count)); // nothing but this loop takes from the front
                single = false;
                delay = TimeSpan.FromSeconds(1); // a sync has got through: the link's good
                _sending = false;
                Take(synced);
                if (more) continue; // the rest of what's waiting, straight away
                await Task.Delay(Interval, ct).ConfigureAwait(false);
                if (!_busy && IdleInterval > Interval) await _wake.WaitAsync(IdleInterval - Interval, ct).ConfigureAwait(false);
                continue;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                LastError = ex.Message;
            }
            Status = ClientStatus.Disconnected;
            session = null;
            try { await Task.Delay(delay, ct).ConfigureAwait(false); } catch (OperationCanceledException) { break; }
            delay = TimeSpan.FromSeconds(Math.Min(30, delay.TotalSeconds * 2));
        }
        Status = ClientStatus.Disconnected;
    }

    void Take(SyncResponse response)
    {
        foreach (var m in response.Messages)
        {
            if (m is Rejected r) { Status = ClientStatus.Rejected; LastError = Wire.Explain(r.Reason); }
            if (m is Welcome w)
            {
                _most = Wire.MostFor(w.Flags);
                Status = ClientStatus.Connected;
            }
            _inbox.Enqueue(m);
        }
    }

    async Task<(HttpStatusCode, SyncResponse)> PostAsync(string path, string json, CancellationToken ct)
    {
        using var res = await _http.PostAsync(path, new StringContent(json, Encoding.UTF8, "application/json"), ct).ConfigureAwait(false);
        var body = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        SyncResponse parsed;
        try { parsed = JsonSerializer.Deserialize<SyncResponse>(body, Wire.Options) ?? new SyncResponse(null, []); }
        catch (JsonException) { parsed = new SyncResponse(null, [], $"{(int)res.StatusCode} {res.ReasonPhrase}"); } // a tunnel's error page, say
        return (res.StatusCode, parsed);
    }

    public void Dispose()
    {
        // Give the last messages (a final save, say) a chance to go out with one more sync.
        for (var i = 0; i < 75 && (!_outbox.IsEmpty || _sending) && Status == ClientStatus.Connected; i++) Thread.Sleep(20);
        _cts.Cancel();
        try { _loop?.Wait(TimeSpan.FromSeconds(2)); } catch (AggregateException) { }
        _cts.Dispose();
        _http.Dispose();
        _wake.Dispose();
    }
}
