using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;

namespace Tristinwold.Shared;

/// <summary>Newline-delimited JSON messages over a stream. Writes are serialised; reads are one at a time.</summary>
public sealed class LineConnection(Stream stream) : IDisposable
{
    readonly StreamReader _reader = new(stream, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: false, bufferSize: 16 * 1024, leaveOpen: true);
    readonly SemaphoreSlim _writeLock = new(1, 1);

    /// <summary>The next message, or null when the other side hung up.</summary>
    public async Task<Message?> ReadAsync(CancellationToken ct)
    {
        var line = await _reader.ReadLineAsync(ct).ConfigureAwait(false);
        if (line is null) return null;
        if (line.Length > Wire.MaxLineBytes) throw new InvalidDataException("message too large");
        return Wire.Decode(line);
    }

    public Task WriteAsync(Message message, CancellationToken ct) => WriteAsync(Wire.Encode(message), ct);

    /// <summary>A message already encoded (its size was wanted first).</summary>
    public async Task WriteAsync(string encoded, CancellationToken ct)
    {
        var bytes = Encoding.UTF8.GetBytes(encoded + "\n");
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
            await stream.FlushAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public void Dispose()
    {
        _reader.Dispose();
        stream.Dispose();
        _writeLock.Dispose();
    }
}

public enum ClientStatus { Disconnected, Connecting, Connected, Rejected }

/// <summary>A game's link to the shared world, over TCP (<see cref="GameClient"/>) or HTTPS (<see cref="HttpGameClient"/>).</summary>
public interface IGameLink : IDisposable
{
    ClientStatus Status { get; }
    string? LastError { get; }
    void Start();
    void Send(Message message);
    bool TryReceive(out Message message);

    /// <summary>What's been given to the link and hasn't reached the server yet, oldest first: for a game being shut to keep, rather than lose.</summary>
    IReadOnlyList<Message> Unsent => [];

    /// <summary>
    /// A message the link gave up on because this server can't take one that size (see <see cref="Wire.MostFor"/>): the
    /// game is told, rather than the link sending it for ever. Until the game takes it here it still counts as
    /// <see cref="Unsent"/>, so nothing takes it for delivered.
    /// </summary>
    bool TryTakeRefused(out Message message) { message = null!; return false; }

    /// <summary>
    /// Whether the game is busy (another hero about, a fight on): an HTTPS link syncs quickly then and slowly
    /// otherwise, to spare the server's daily allowance of requests. A TCP link is always live and ignores it.
    /// </summary>
    void Pace(bool busy) { }

    /// <summary>"host:port" for TCP, or an http(s):// address (a Cloudflare tunnel, say) for the HTTP gateway.</summary>
    static IGameLink Open(string address, Func<Hello> hello)
    {
        if (address.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || address.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return new HttpGameClient(address, hello);
        var colon = address.LastIndexOf(':');
        return colon > 0 && int.TryParse(address[(colon + 1)..], out var port)
            ? new GameClient(address[..colon], port, hello)
            : new GameClient(address, Wire.DefaultPort, hello);
    }
}

/// <summary>
/// The in-game side of the connection. Runs on background threads and reconnects on its
/// own. The game thread drains <see cref="TryReceive"/> once a frame; nothing here ever
/// touches game memory.
/// </summary>
public sealed class GameClient : IGameLink
{
    readonly ConcurrentQueue<Message> _inbox = new();
    readonly ConcurrentQueue<Message> _outbox = new();
    readonly ConcurrentQueue<Message> _refused = new();
    /// <summary>The most this server takes in one message: the old limit until its welcome says more.</summary>
    volatile int _most = Wire.OldMaxLineBytes;
    /// <summary>A connection has to have lasted this long before the next one is tried at once again.</summary>
    public TimeSpan SteadyAfter { get; init; } = TimeSpan.FromSeconds(10);
    readonly CancellationTokenSource _cts = new();
    readonly Func<Hello> _hello;
    readonly string _host;
    readonly int _port;
    Task? _loop;

    public ClientStatus Status { get; private set; } = ClientStatus.Disconnected;
    public string? LastError { get; private set; }

    /// <param name="hello">Built fresh for each (re)connect, so it carries the current party.</param>
    public GameClient(string host, int port, Func<Hello> hello)
    {
        _host = host;
        _port = port;
        _hello = hello;
    }

    public void Start() => _loop ??= Task.Run(() => RunAsync(_cts.Token));

    public void Send(Message message)
    {
        if (Status != ClientStatus.Rejected) _outbox.Enqueue(message);
    }

    public IReadOnlyList<Message> Unsent => [.. _refused, .. _outbox];

    public bool TryReceive(out Message message) => _inbox.TryDequeue(out message!);

    public bool TryTakeRefused(out Message message) => _refused.TryDequeue(out message!);

    async Task RunAsync(CancellationToken ct)
    {
        var delay = TimeSpan.FromSeconds(1);
        while (!ct.IsCancellationRequested)
        {
            long welcomedAt = -1;
            try
            {
                Status = ClientStatus.Connecting;
                using var tcp = new TcpClient { NoDelay = true };
                await tcp.ConnectAsync(_host, _port, ct).ConfigureAwait(false);
                using var conn = new LineConnection(tcp.GetStream());
                await conn.WriteAsync(_hello(), ct).ConfigureAwait(false);

                using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var writer = PumpOutboxAsync(conn, linked.Token);
                while (await conn.ReadAsync(ct).ConfigureAwait(false) is { } message)
                {
                    if (message is Rejected r)
                    {
                        Status = ClientStatus.Rejected;
                        LastError = Wire.Explain(r.Reason);
                        _inbox.Enqueue(message);
                        return; // a rejection won't fix itself by retrying
                    }
                    if (message is Welcome w)
                    {
                        _most = Wire.MostFor(w.Flags);
                        Status = ClientStatus.Connected;
                        welcomedAt = Environment.TickCount64;
                    }
                    _inbox.Enqueue(message);
                }
                linked.Cancel();
                await writer.ConfigureAwait(false);
                LastError = "Server closed the connection.";
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
            }
            Status = ClientStatus.Disconnected;
            // Only a connection that held is tried again at once. One that's welcomed and dropped straight after (the
            // server not liking what it was then sent, say) used to start the wait over each time, and so joined once a
            // second for as long as the game ran; now each such try waits longer than the last, up to half a minute.
            if (welcomedAt >= 0 && Environment.TickCount64 - welcomedAt >= SteadyAfter.TotalMilliseconds) delay = TimeSpan.FromSeconds(1);
            try { await Task.Delay(delay, ct).ConfigureAwait(false); } catch (OperationCanceledException) { break; }
            delay = TimeSpan.FromSeconds(Math.Min(30, delay.TotalSeconds * 2));
        }
        Status = ClientStatus.Disconnected;
    }

    async Task PumpOutboxAsync(LineConnection conn, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                while (_outbox.TryPeek(out var message))
                {
                    var line = Wire.Encode(message);
                    // More than this server takes in one message: it would drop the connection on it, every time. The game's told instead.
                    if (Encoding.UTF8.GetByteCount(line) > _most - Wire.Headroom) _refused.Enqueue(message);
                    else await conn.WriteAsync(line, ct).ConfigureAwait(false);
                    _outbox.TryDequeue(out _); // only this pump takes from it
                }
                await Task.Delay(20, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch (IOException) { }
    }

    public void Dispose()
    {
        // Give the last messages (a final save, say) a moment to go out.
        for (var i = 0; i < 75 && !_outbox.IsEmpty && Status == ClientStatus.Connected; i++) Thread.Sleep(20);
        _cts.Cancel();
        try { _loop?.Wait(TimeSpan.FromSeconds(2)); } catch (AggregateException) { }
        _cts.Dispose();
    }
}
