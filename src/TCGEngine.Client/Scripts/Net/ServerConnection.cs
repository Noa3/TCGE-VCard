// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using TCGEngine.Server;

namespace TCGEngine.Client.Net;

/// <summary>
/// The one thing this client does that a second multiplayer implementation would do differently:
/// it speaks the server's own protocol. There is no second wire format, no host-mode fork and no
/// client-side authority - a private game is the same binary pointed at a different address, and
/// that is the whole reason it can be the same code.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the protocol types come from the server assembly.</b> A hand-written copy of the message
/// records in the client would compile happily and then disagree with the server at runtime, on the
/// first field that changed shape. Referencing the assembly makes that a build error instead.
/// </para>
/// <para>
/// <b>One object is one connection.</b> <see cref="State"/> says <c>Disconnected</c> when it ends and nothing here retries.
/// Coming back to a running match is <see cref="MatchReturn"/>, which opens a new one with the seat's token.
/// </para>
/// </remarks>
public sealed class ServerConnection : IDisposable
{
    private readonly Action<ServerMessage> _dispatch;

    /// <param name="dispatch">
    /// Hands a message to the thread that owns the scene tree. Injected so this class carries no
    /// Godot dependency and can be driven from a test with no engine running.
    /// </param>
    public ServerConnection(Action<ServerMessage>? dispatch = null)
        => _dispatch = dispatch ?? (_ => { });

    private ClientWebSocket? _socket;
    private System.Net.Http.HttpMessageInvoker? _handshake;
    private CancellationTokenSource? _cts;
    private KnownCardsReceiver _knownCards = new();
    private bool _overNetwork;
    private Timer? _heartbeat;
    private Task? _pump;

    /// <summary>Where we are connected, or tried to connect.</summary>
    public string Address { get; private set; } = "ws://127.0.0.1:5000/ws";

    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;

    /// <summary>The HTTP status a server refused the connection with (503 full, 429 too many from here); 0 when it never answered.</summary>
    public int RefusedWith { get; private set; }

    /// <summary>Why the connection ended. Empty while connected.</summary>
    public string LastError { get; private set; } = string.Empty;

    /// <summary>The session the server gave us. Every later message carries it.</summary>
    public string SessionId { get; private set; } = string.Empty;
    private volatile string? _replayToken;

    public string? ReplayAuthorizationFor(string httpAddress)
    {
        if (!IsConnected || !Uri.TryCreate(httpAddress, UriKind.Absolute, out var target)
            || !Uri.TryCreate(Address, UriKind.Absolute, out var socket)) return null;
        return target.Scheme == (socket.Scheme == "wss" ? "https" : "http")
            && target.IdnHost.Equals(socket.IdnHost, StringComparison.OrdinalIgnoreCase)
            && target.Port == socket.Port && target.UserInfo.Length == 0 ? _replayToken : null;
    }

    public string DisplayName { get; private set; } = string.Empty;

    /// <summary>Raised for every server message, on the Godot main thread.</summary>
    public event Action<ServerMessage>? Message;

    /// <summary>Raised when the connection ends, for whatever reason.</summary>
    public event Action<ConnectionState>? StateChanged;

    public bool IsConnected => State == ConnectionState.Connected;

    /// <summary>
    /// Connects and keeps reading until the socket closes.
    /// </summary>
    /// <remarks>
    /// Throws on failure rather than swallowing: a connect that failed is something the UI has to
    /// show, and a silent retry loop is how a client ends up looking connected while talking to
    /// nobody.
    /// </remarks>
    public async Task ConnectAsync(string address, string displayName, CancellationToken cancellationToken = default)
    {
        Address = address;
        DisplayName = displayName;
        _replayToken = null;

        State = ConnectionState.Connecting;
        StateChanged?.Invoke(State);

        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _socket = new ClientWebSocket();
        _knownCards = new KnownCardsReceiver(); _overNetwork = !new Uri(address).IsLoopback;
        if (_overNetwork)
        {
            _socket.Options.DangerousDeflateOptions = new WebSocketDeflateOptions();
#if NET9_0_OR_GREATER
            // A line that died without a word (a phone that changed its network) is noticed after half a minute at most.
            _socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(10); _socket.Options.KeepAliveTimeout = TimeSpan.FromSeconds(15);
#endif
        }
        // Hello may carry a one-use account proof: a redirect must never choose its recipient. The handler also knows the way to
        // the official server, whose address this class never sees.
        _handshake = new System.Net.Http.HttpMessageInvoker(OfficialServer.Handler());
        _socket.Options.CollectHttpResponseDetails = true;

        try
        {
            await _socket.ConnectAsync(new Uri(address),_handshake,_cts.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            RefusedWith = (int)_socket.HttpStatusCode;
            State = ConnectionState.Failed;
            LastError = ex.Message;
            StateChanged?.Invoke(State);
            throw;
        }

        State = ConnectionState.Connected;
        StateChanged?.Invoke(State);

        var socket = _socket; var token = _cts.Token;
        _pump = Task.Run(() => PumpAsync(socket, token));
    }

    private async Task PumpAsync(ClientWebSocket socket, CancellationToken token)
    {
        var buffer = new byte[64 * 1024];

        try
        {
            while (socket.State == WebSocketState.Open && !token.IsCancellationRequested)
            {
                using var message = new MemoryStream();
                WebSocketReceiveResult result;

                do
                {
                    result = await socket.ReceiveAsync(buffer, token).ConfigureAwait(false);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        if (socket.State == WebSocketState.CloseReceived)
                            await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", token).ConfigureAwait(false);
                        return;
                    }

                    if (result.MessageType != WebSocketMessageType.Text
                        || message.Length + result.Count > CardBackPixels.MaxServerMessageBytes)
                    {
                        socket.Abort();
                        throw new InvalidDataException($"Server message exceeded the supported size or type: type={result.MessageType}; bytes={message.Length + result.Count}; limit={CardBackPixels.MaxServerMessageBytes}.");
                    }
                    message.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                var json = Encoding.UTF8.GetString(message.ToArray());
                var parsed = JsonSerializer.Deserialize<ServerMessage>(json, WireProtocol.Options);
                if (parsed is null)
                    continue;

                parsed = _knownCards.Restore(parsed);

                if (parsed is WelcomeMessage session && ReferenceEquals(socket, _socket) && !token.IsCancellationRequested)
                {
                    SessionId = session.SessionId;
                    _replayToken = session.ReplayToken;
                    if (_overNetwork) _heartbeat = new Timer(_ => Beat(), null, HeartbeatMessage.Every, HeartbeatMessage.Every);
                }

                // Handed to the main thread. Touching a scene tree from a background task is the
                // classic way to get a crash that only happens sometimes, on somebody else's machine.
                // The dispatcher is injected rather than a Godot CallDeferred, because this class is
                // deliberately not a Node: it must be constructible in a test with no engine running.
                _dispatch(parsed);
            }
        }
        catch (OperationCanceledException)
        {
            // An intentional close. Not an error.
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            State = ConnectionState.Failed;
        }
        finally
        {
            if (ReferenceEquals(socket, _socket)) _replayToken = null;
            if (State != ConnectionState.Failed)
            State = ConnectionState.Disconnected;

            StateChanged?.Invoke(State);
        }
    }


    private readonly SemaphoreSlim _sendGate = new(1, 1);

    /// <summary>Sends a client message. Throws when not connected, rather than dropping it.</summary>
    public async Task SendAsync(ClientMessage message, CancellationToken cancellationToken = default)
    {
        if (_socket is null || State != ConnectionState.Connected)
            throw new InvalidOperationException("Not connected.");

        var json = JsonSerializer.Serialize(message, message.GetType(), WireProtocol.Options);

        var bytes = Encoding.UTF8.GetBytes(json);
        if (bytes.Length > CardBackPixels.MaxClientMessageBytes)
            throw new InvalidDataException("Client message exceeded the supported size.");
        var socket = _socket;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        await _sendGate.WaitAsync(deadline.Token).ConfigureAwait(false);
        try
        {
            if (!ReferenceEquals(socket, _socket) || socket.State != WebSocketState.Open)
                throw new InvalidOperationException("Connection changed before the message could be sent.");
            var flags = WebSocketMessageFlags.EndOfMessage;
            if (WireTransport.CarriesSecret(message)) flags |= WebSocketMessageFlags.DisableCompression;
            await socket.SendAsync(bytes.AsMemory(), WebSocketMessageType.Text, flags, deadline.Token).ConfigureAwait(false);
        }
        finally { _sendGate.Release(); }
    }

    /// <summary>Says that this end is alive. Also worth doing right after the app woke up: on a dead line it brings the error at once.</summary>
    public async void Beat()
    {
        try { if (_overNetwork && IsConnected) await SendAsync(new HeartbeatMessage()).ConfigureAwait(false); }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or InvalidOperationException or ObjectDisposedException or IOException)
        { /* The pump reports the end of the connection. */ }
    }

    /// <summary>Notify the server through a bounded WebSocket close handshake, never a concession.</summary>
    public async Task DisconnectAsync()
    {
        var socket = _socket;
        if (socket is null) return;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            await _sendGate.WaitAsync(deadline.Token).ConfigureAwait(false);
            try
            {
                if (socket.State == WebSocketState.Open)
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Client disconnected", deadline.Token).ConfigureAwait(false);
            }
            finally { _sendGate.Release(); }
            if (_pump is not null) await _pump.WaitAsync(deadline.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or WebSocketException or ObjectDisposedException)
        { socket.Abort(); }
        finally { Dispose(); }
    }

    public void Dispose()
    {
        _replayToken = null;
        _heartbeat?.Dispose(); _heartbeat = null;
        _cts?.Cancel();

        try
        {
            _socket?.Dispose();
        }
        catch (Exception)
        {
            // A socket that is already gone throws on dispose. Nothing to do about it.
        }

        _cts?.Dispose();
        _handshake?.Dispose();_handshake=null;
        _socket = null;
        _cts = null;
        _pump = null;
    }
}

public enum ConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Failed,
}
