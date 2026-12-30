// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using TCGEngine.Core;

namespace TCGEngine.Server;

/// <summary>
/// The WebSocket endpoint: one connection is one session.
///
/// Two rules hold for everything below. First, a client message is never trusted for identity - the
/// session id in a message is checked against the connection, so a client cannot act as another
/// player by writing their id. Second, no state ever leaves except through
/// <see cref="MatchEngine.ViewFor"/>, so hidden information cannot leak through a side channel.
/// </summary>
public sealed partial class WebSocketSession : ISessionSink
{
    private readonly WebSocket _socket;
    private readonly LobbyRegistry _registry;
    private readonly KnownCardsSender _knownCards = new();
    private readonly CancellationTokenSource _closing = new();

    // <b>Account sign-in is not wired up in this server, and these say so.</b>
    //
    // The code below already reads as fail-closed: a ticket is refused when the store or the pool
    // is missing, and a guest name is only checked against the store when there is one. What was
    // missing were the fields themselves - the handler was written before the feature behind it, and
    // the file has not compiled since.
    //
    // Declaring them as "not configured" is the answer that keeps the security property the
    // comments above argue for: with no store and no pool, every account ticket is rejected and
    // every seat is a guest. Declaring a type here would mean inventing an interface the rest of the
    // server has never heard of, and a null check that looks configured but is not.
    private readonly AccountStore? _store = null;
    private readonly AccountTickets? _tickets = null;
    private readonly bool _secureTransport = false;
    private readonly bool _replayTransport;

    /// <summary>Bounded, hashed, short-lived credentials; issuing requires verified server identity.</summary>
    public sealed class AccountTickets
    {
        private readonly object _gate = new();
        private readonly Dictionary<string, (string Account, DateTimeOffset Expires)> _pending = new();
        private readonly TimeProvider _clock;
        private readonly int _capacity;
        public AccountTickets(TimeProvider? clock = null, int capacity = 1024)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
            _clock = clock ?? TimeProvider.System; _capacity = capacity;
        }

        public bool TryIssue(string? account, out string? ticket) => TryIssue(account, out ticket, out _);

        public bool TryIssue(string? account, out string? ticket, out DateTimeOffset expiresAt)
        {
            ticket = null;
            expiresAt = default;
            if (string.IsNullOrWhiteSpace(account) || account.Length > 128) return false;
            lock (_gate)
            {
                var now = _clock.GetUtcNow();
                foreach (var key in _pending.Where(pair => pair.Value.Expires <= now).Select(pair => pair.Key).ToArray())
                    _pending.Remove(key);
                // Never invalidate another user's still-valid ticket to admit a new login.
                if (_pending.Count >= _capacity) return false;
                string token, hash;
                do
                {
                    token = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
                    hash = Hash(token);
                } while (_pending.ContainsKey(hash));
                expiresAt = now.AddMinutes(2);
                _pending.Add(hash, (account, expiresAt));
                ticket = token; return true;
            }
        }

        public bool TryConsume(string? ticket, out string? account)
        {
            account = null;
            if (ticket is null || ticket.Length != 64 || !ticket.All(c => c is >= '0' and <= '9' or >= 'A' and <= 'F'))
                return false;
            lock (_gate)
            {
                if (!_pending.Remove(Hash(ticket), out var item) || item.Expires <= _clock.GetUtcNow()) return false;
                account = item.Account; return true;
            }
        }

        private static string Hash(string ticket) => Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(Encoding.ASCII.GetBytes(ticket)));
    }

    public WebSocketSession(WebSocket socket, LobbyRegistry registry)
    {
        _socket = socket;
        _registry = registry;
    }

    public WebSocketSession(WebSocket socket, LobbyRegistry registry, AccountStore store,
        AccountTickets tickets, bool secureTransport) : this(socket, registry, store, tickets, secureTransport, false) { }

    public WebSocketSession(WebSocket socket, LobbyRegistry registry, AccountStore store,
        AccountTickets tickets, bool secureTransport, bool replayLoopback) : this(socket, registry)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _tickets = tickets ?? throw new ArgumentNullException(nameof(tickets));
        _secureTransport = secureTransport;
        _replayTransport = secureTransport || replayLoopback;
    }

    /// <summary>How many messages a second this connection may send, 0 for any number.</summary>
    public int MessagesPerSecond { get; init; }

    /// <summary>How long a connection may stay without having said who it is.</summary>
    public TimeSpan HelloLimit { get; init; } = TimeSpan.FromSeconds(30);

    private Session? _session;
    /// <summary>The client sends heartbeats, so silence means that it is gone.</summary>
    private bool _beating;

    /// <summary>The room whose seat token is on its way to the client.</summary>
    private string? _tokenUnderway;

    /// <summary>Something came from the client after its new seat token went out, so the line stood: the token before it is worth nothing any more.</summary>
    private void ConfirmReturnToken()
    {
        if (_tokenUnderway is not { } room || _session is not { } session) return;
        _tokenUnderway = null; _registry.ForgetSpentToken(session, room);
    }

    /// <summary>Ends a connection whose player came back on another one.</summary>
    internal void Abandon() => _socket.Abort();

    public string? LobbyId => _session?.LobbyId;

    /// <summary>Most messages that may wait for one slow reader. A view is tens of kilobytes, a chat line a few bytes.</summary>
    internal const int MaxQueuedMessages = 512;

    /// <summary>Most bytes that may wait for one slow reader; several of the largest views of a big game fit.</summary>
    internal const long MaxQueuedBytes = 16 * 1024 * 1024;

    /// <summary>One socket send that takes longer than this ends the connection.</summary>
    internal TimeSpan SendTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>How long a deliberate close waits for what was queued before it.</summary>
    internal static readonly TimeSpan CloseGrace = TimeSpan.FromSeconds(3);

    private readonly object _queueGate = new();
    private readonly System.Threading.Channels.Channel<(byte[] Bytes, bool Secret)> _outbound =
        System.Threading.Channels.Channel.CreateUnbounded<(byte[], bool)>(new() { SingleReader = true });
    private long _queuedBytes;
    private int _queuedMessages;
    private bool _queueClosed;
    private Task? _writer;

    /// <summary>
    /// Queues a message and returns at once. It never waits for the socket and never throws: rooms call it
    /// while holding their lock, so a reader that stopped reading must not be able to hold anybody up.
    /// </summary>
    public void Send(ServerMessage message)
    {
        var overflow = false;
        lock (_queueGate)
        {
            if (_queueClosed || _socket.State != WebSocketState.Open) return;
            byte[] bytes;
            try
            {
                // Shrunk and serialized in queue order: what may be left out depends on what went out before.
                bytes = Encoding.UTF8.GetBytes(WireProtocol.Serialize(message is ViewMessage view ? _knownCards.Shrink(view) : message));
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException)
            {
                return;
            }

            if (_queuedMessages >= MaxQueuedMessages || (_queuedMessages > 0 && _queuedBytes + bytes.Length > MaxQueuedBytes))
                overflow = true;
            else
            {
                _queuedMessages++;
                _queuedBytes += bytes.Length;
                _outbound.Writer.TryWrite((bytes, WireTransport.CarriesSecret(message)));
                _writer ??= Task.Run(WriteLoopAsync);
            }
        }

        if (overflow) EndConnection();
    }

    /// <summary>Queues a message, kept for callers that await a send.</summary>
    public Task SendAsync(ServerMessage message)
    {
        Send(message);
        return Task.CompletedTask;
    }

    /// <summary>The only place that writes to the socket: one writer, so frames never interleave.</summary>
    private async Task WriteLoopAsync()
    {
        try
        {
            await foreach (var (bytes, secret) in _outbound.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                lock (_queueGate) { _queuedMessages--; _queuedBytes -= bytes.Length; }
                if (_socket.State != WebSocketState.Open) throw new WebSocketException();
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
                limit.CancelAfter(SendTimeout);
                var flags = WebSocketMessageFlags.EndOfMessage;
                if (secret) flags |= WebSocketMessageFlags.DisableCompression;
                await _socket.SendAsync(bytes.AsMemory(), WebSocketMessageType.Text, flags, limit.Token).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException)
        {
            EndConnection();
        }
    }

    /// <summary>
    /// The connection cannot be served any more (full queue, send too slow, socket gone): the seat is reported
    /// offline and the socket is aborted, so the receive loop ends and the ordinary disconnect path runs.
    /// </summary>
    private void EndConnection()
    {
        lock (_queueGate)
        {
            _queueClosed = true;
            _outbound.Writer.TryComplete();
            while (_outbound.Reader.TryRead(out _)) { }
            _queuedMessages = 0; _queuedBytes = 0;
        }

        if (_session is { } s)
        {
            s.Sink = null;
            s.ConnectedSince = DateTimeOffset.UtcNow;
        }

        try { _closing.Cancel(); } catch (ObjectDisposedException) { }
        try { _socket.Abort(); } catch (ObjectDisposedException) { }
    }

    /// <summary>Stops taking messages and waits a short, bounded time for the queued ones to go out.</summary>
    private async Task FlushAsync()
    {
        Task? writer;
        lock (_queueGate)
        {
            _queueClosed = true;
            _outbound.Writer.TryComplete();
            writer = _writer;
        }

        if (writer is null) return;
        if (await Task.WhenAny(writer, Task.Delay(CloseGrace)).ConfigureAwait(false) != writer) EndConnection();
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _closing.Token);

        try
        {
            // No greeting before the handshake. A welcome without a session id is a message the
            // client cannot act on - it has no identity to present - and a client that waits for the
            // session id before sending anything would wait forever. The server speaks first only
            // after the client has said hello.
            var buffer = new byte[16 * 1024];
            using var accumulated = new MemoryStream();
            // Runs from the first heartbeat on; every message winds it up again.
            using var silence = new Timer(_ => _socket.Abort());
            using var greeting = new Timer(_ => { if (_session is null) _socket.Abort(); }, null, HelloLimit, Timeout.InfiniteTimeSpan);
            var allowance = new MessageAllowance(MessagesPerSecond);

            while (_socket.State == WebSocketState.Open && !linked.Token.IsCancellationRequested)
            {
                accumulated.SetLength(0);

                WebSocketReceiveResult received;
                do
                {
                    received = await _socket.ReceiveAsync(buffer, linked.Token).ConfigureAwait(false);

                    if (received.MessageType == WebSocketMessageType.Close)
                    {
                        ConfirmReturnToken();
                        await CloseAsync("Bye.").ConfigureAwait(false);
                        return;
                    }

                    // Bound the complete UTF-8 message before buffering or parsing, including
                    // fragments that never finish. Aborting does not wait on an untrusted close reply.
                    if (received.MessageType != WebSocketMessageType.Text
                        || accumulated.Length + received.Count > CardBackPixels.MaxClientMessageBytes)
                    {
                        _socket.Abort();
                        return;
                    }

                    accumulated.Write(buffer, 0, received.Count);
                }
                while (!received.EndOfMessage);

                var text = Encoding.UTF8.GetString(accumulated.ToArray());
                ConfirmReturnToken();
                await HandleAsync(text).ConfigureAwait(false);
                if (_beating) silence.Change(HeartbeatMessage.SilenceLimit, Timeout.InfiniteTimeSpan);
                if (allowance.Take() is var pause && pause > TimeSpan.Zero) await Task.Delay(pause, linked.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Shutdown.
        }
        catch (WebSocketException)
        {
            // The peer vanished. Ordinary on a network.
        }
        finally
        {
            await FlushAsync().ConfigureAwait(false);
            Detach();
        }
    }

    private async Task HandleAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        ClientMessage? message;
        try
        {
            message = WireProtocol.Deserialize<ClientMessage>(text);
        }
        catch (JsonException)
        {
            // Malformed input is rejected, not fatal. A client that sends rubbish must not be able to
            // end the connection, or one bad build would make a game unplayable.
            await Reject(null, "The message could not be parsed as JSON.").ConfigureAwait(false);
            return;
        }

        if (message is HeartbeatMessage) { _beating = true; return; }

        if (message is null)
        {
            await Reject(null, "The message named no known type, or carried no type field at all.")
                .ConfigureAwait(false);
            return;
        }

        // The session id in the message is only accepted before the handshake, and after that the
        // connection's own session is the identity. Checking rather than trusting is the whole point.
        if (message is not HelloMessage && _session is null)
        {
            await Reject(message.RequestId, "Say hello first.").ConfigureAwait(false);
            return;
        }

        if (message.SessionId.Length > 0
            && _session is { } known
            && !string.Equals(known.Id, message.SessionId, StringComparison.Ordinal))
        {
            await Reject(message.RequestId, "The session id does not match this connection.").ConfigureAwait(false);
            return;
        }

        try
        {
            await DispatchAsync(message).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // A handler that throws is a server bug; it must not kill the connection, and it must say
            // what happened rather than closing silently.
            var reference = ServerFaultDiagnostics.Report(ServerFaultStage.WebSocketDispatch, ex);
            await Reject(message.RequestId, $"An unexpected server error occurred. Reference: {reference}.").ConfigureAwait(false);
        }
    }

    private async Task DispatchAsync(ClientMessage message)
    {
        switch (message)
        {
            case SetCardBackMessage back:
                if (!_registry.TrySetCardBack(_session!, back.LobbyId, back.RequestId, back.Rgb, out var backState, out var backError))
                    await Reject(back.RequestId, backError!).ConfigureAwait(false);
                else await SendAsync(backState! with { RequestId = back.RequestId }).ConfigureAwait(false);
                break;
            case RequestCardBacksMessage backs:
                if (!_registry.TryReadCardBacks(_session!, backs.LobbyId, out var backsState, out var backsError))
                    await Reject(backs.RequestId, backsError!).ConfigureAwait(false);
                else await SendAsync(backsState! with { RequestId = backs.RequestId }).ConfigureAwait(false);
                break;
            case SendChatMessage chat:
                if (!_registry.TryChat(_session!, chat.RoomId, chat.RequestId, chat.Text, out var accepted, out var chatError))
                    await Reject(chat.RequestId, chatError!).ConfigureAwait(false);
                else await SendAsync(accepted!).ConfigureAwait(false);
                break;
            case ReadChatMessage read:
                if (!_registry.TryReadChat(_session!, read.RoomId, out var history))
                    await Reject(read.RequestId, "Chat access denied.").ConfigureAwait(false);
                else await SendAsync(history! with { RequestId = read.RequestId }).ConfigureAwait(false);
                break;
            case ListLobbyUsersMessage users:
                if (!_registry.TryListUsers(_session!, out var roster))
                    await Reject(users.RequestId, "Lobby access denied.").ConfigureAwait(false);
                else await SendAsync(roster! with { RequestId = users.RequestId }).ConfigureAwait(false);
                break;
            case HelloMessage hello:
            {
                // Two players with the same name make every view, every log line and every replay
                // ambiguous, so the name is claimed before the session exists. A name that is
                // merely reserved is not taken: the list of names in use is a separate endpoint, so
                // a client can say "already in use" as the player types rather than after a round
                // trip.
                if (hello.Protocol != WireTransport.Version)
                {
                    await Reject(message.RequestId, hello.Protocol < WireTransport.Version
                        ? "Your game is older than this server. Update the game to play here."
                        : "Your game is newer than this server. The server has to be updated first.").ConfigureAwait(false);
                    break;
                }

                // Somebody who lost the connection comes back to the match. The seat's token is the proof, so neither the name nor an
                // account ticket is asked for again, and a dead connection that still holds the seat is let go of.
                if (!string.IsNullOrEmpty(hello.RejoinToken))
                {
                    if (!_registry.TryClaimReturn(hello.ReturnLobbyId, hello.RejoinToken, out var seatName, out var seatAccount)
                        || (seatAccount is not null && !_secureTransport))
                    {
                        await Reject(message.RequestId, "The match you want to return to no longer exists.").ConfigureAwait(false);
                        break;
                    }
                    await WelcomeAsync(message.RequestId, seatName, seatAccount).ConfigureAwait(false);
                    break;
                }

                var name = (hello.DisplayName ?? string.Empty).Trim();

                if (name.Length == 0)
                {
                    await Reject(message.RequestId, "A display name is required.").ConfigureAwait(false);
                    break;
                }

                if (!_registry.IsNameFree(name))
                {
                    await Reject(message.RequestId,
                        $"The name '{name}' is in use. Pick another one.").ConfigureAwait(false);
                    break;
                }

                // CR for the account handshake: a ticket that was presented and could not be
                // proven is refused, and the connection ends. It does NOT fall through to a guest.
                //
                // <b>Why this is the important branch.</b> Falling through is the one behaviour that
                // makes an account system decorative: the client asked to be a named account, the proof failed,
                // and it gets a seat anyway - as a guest who chose the name. Every account-only
                // feature then works for whoever guessed the name, and the ban list, which is
                // keyed on accounts, applies to nobody.
                string? konto = null;

                // A registered account name is not available as a guest name. Without this a guest
                // can sit under "CanonicalPilot" and every account-only rule - the ban list, the
                // ownership of replays, the name on a scoreboard - applies to whoever typed the
                // name last. The seat is refused rather than renamed, because a client that asked
                // for a name and got a different one is a client that will show the wrong name.
                if (_store is not null && _store.Exists(name) && string.IsNullOrEmpty(hello.AccountTicket))
                {
                    await Reject(message.RequestId,
                        $"The name '{name}' belongs to an account. Sign in, or pick another name.")
                        .ConfigureAwait(false);
                    break;
                }

                // A name the policy refuses (a blocked word, one that poses as staff, one that looks like an operator's) is not
                // given to a guest. The refusal says so without repeating the name. An account's own name is not judged here:
                // somebody whose account was made before the list may still sign in and is shown as "Player".
                if (string.IsNullOrEmpty(hello.AccountTicket) && !_registry.IsNameAllowed(name))
                {
                    if (_registry.IsOperatorName(name))
                        await Reject(message.RequestId, $"The name '{name}' belongs to an account. Sign in, or pick another name.")
                            .ConfigureAwait(false);
                    else
                        await Reject(message.RequestId, "That name is not allowed.").ConfigureAwait(false);
                    break;
                }

                if (!string.IsNullOrEmpty(hello.AccountTicket))
                {
                    if (_store is null || _tickets is null || !_secureTransport)
                    {
                        await Reject(message.RequestId,
                            "An account ticket needs a secure transport and a configured account store.")
                            .ConfigureAwait(false);
                        break;
                    }

                    // TryConsume takes the ticket out of the pool, so it is one use by
                    // construction: a replayed ticket is already gone and the second attempt
                    // fails without a second comparison.
                    if (!_tickets.TryConsume(hello.AccountTicket, out var belegtesKonto))
                    {
                        // Deliberately without detail: whether the ticket was unknown, expired or
                        // already used is not something a stranger gets to find out by trying.
                        await Reject(message.RequestId, "The account ticket is not valid.").ConfigureAwait(false);
                        break;
                    }

                    konto = belegtesKonto;

                    // The account's own spelling, not the one the client typed. A login for
                    // "canonicalpilot" proved the account "CanonicalPilot", and a session that kept
                    // the typed form would show a name that does not match the account everywhere
                    // else - and would collide with a guest who typed it the other way round.
                    name = belegtesKonto;
                }

                await WelcomeAsync(message.RequestId, name, konto).ConfigureAwait(false);
                break;
            }

            case ListLobbiesMessage list:
                await SendAsync(new LobbyListMessage
                {
                    RequestId = list.RequestId,
                    Lobbies = _registry.ListLobbies(_session!, list.IncludeFinished),
                }).ConfigureAwait(false);
                break;

            case CreateLobbyMessage create:
            {
                var lobby = _registry.CreateLobby(
                    _session!,
                    create.Name,
                    create.Format,
                    create.MaxPlayers,
                    false,
                    create.Teams,
                    create.DeckId,
                    create.AllowSpectators,
                    create.StartingLife,
                    _registry.AllowClientSeed ? create.Seed : 0UL,
                    create.Private,
                    create.Rollback,
                    create.Password,
                    out var error,
                    create.GameFormat,
                    create.TurnLimitSeconds,
                    mulliganRule: create.MulliganRule,
                    openingHandAssist: create.OpeningHandAssist,
                    supervillainRumble: create.SupervillainRumble
                    );

                if (error is not null)
                {
                    await Reject(create.RequestId, error).ConfigureAwait(false);
                    break;
                }

                // The host has to have a connection to hold a seat, so the room is joined here rather
                // than in the registry: the registry cannot see the sink.
                if (create.DeckId is not null || !_registry.JoinSeated(_session!, lobby.LobbyId, out error))
                {
                    // Joining may legitimately have happened inside CreateLobby when the host had a
                    // sink; either way this is only an error when neither path seated them.
                    if (error is not null)
                    {
                        await Reject(create.RequestId, error).ConfigureAwait(false);
                        break;
                    }
                }

                await SendAsync(new LobbyStateMessage
                {
                    RequestId = create.RequestId,
                    Lobby = _registry.GetLobby(lobby.LobbyId) ?? lobby,
                }).ConfigureAwait(false);
                break;
            }

            case JoinLobbyMessage join:
            {
                if (!_registry.TryJoin(_session!, join.LobbyId, join.DeckId, join.AsBot, join.Password, out var lobby, out var error))
                {
                    await Reject(join.RequestId, error!).ConfigureAwait(false);
                    break;
                }

                await SendAsync(new LobbyStateMessage
                {
                    RequestId = join.RequestId,
                    Lobby = lobby,
                }).ConfigureAwait(false);
                break;
            }

            case RejoinTokenMessage holen:
            {
                if (_registry.TryRejoinToken(_session!, holen.LobbyId, out var token, out var tokenFehler) is false)
                {
                    await Reject(holen.RequestId, tokenFehler!).ConfigureAwait(false);
                    break;
                }

                await SendAsync(new RejoinTokenIssuedMessage
                {
                    RequestId = holen.RequestId,
                    LobbyId = holen.LobbyId,
                    RejoinToken = token,
                }).ConfigureAwait(false);
                _tokenUnderway = holen.LobbyId;
                break;
            }

            case RejoinLobbyMessage rejoin:
            {
                // The token is the credential here, and it is the client's to have kept. The server
                // issued it to the one session that lost its socket, and the room consumes it on
                // use - a name would not survive the check, because a name is public and a
                // disconnected session has already released it.
                if (_registry.TryRejoin(_session!, rejoin.LobbyId, rejoin.RejoinToken, this,
                        out var lobby, out var error) is false)
                {
                    await Reject(rejoin.RequestId, error!).ConfigureAwait(false);
                    break;
                }

                await SendAsync(new LobbyStateMessage
                {
                    RequestId = rejoin.RequestId,
                    Lobby = lobby,
                }).ConfigureAwait(false);
                break;
            }

            case LeaveLobbyMessage leave:
            {
                if (!_registry.TryLeave(_session!, out var error))
                {
                    await Reject(leave.RequestId, error!).ConfigureAwait(false);
                    break;
                }

                await SendAsync(new LobbyStateMessage
                {
                    RequestId = leave.RequestId,
                    Lobby = LobbyView.Empty,
                }).ConfigureAwait(false);
                break;
            }

            case RefreshDeckInventoryMessage refresh:
            {
                var room = _registry.GetRoom(refresh.LobbyId);
                if (_session!.LobbyId != refresh.LobbyId || room is null)
                { await Reject(refresh.RequestId, "Du bist nicht in diesem Raum.").ConfigureAwait(false); break; }
                var view = room.Snapshot();
                await SendAsync(new DeckInventoryMessage
                {
                    RequestId = refresh.RequestId, LobbyId = view.LobbyId, GameId = view.GameId,
                    GameFormat = view.GameFormat, Decks = _registry.AvailableDecksFor(_session!, view.GameId),
                    DeckNames = _registry.DeckNamesFor(_session!, view.GameId),
                }).ConfigureAwait(false);
                break;
            }
            case ImportDeckMessage import:
            {
                var geladen = _registry.ImportDeckPersist(
                    _session!, import.Name, import.Text, import.LobbyId, import.TargetSeat, out var importError);

                if (importError is not null)
                {
                    await Reject(import.RequestId, importError).ConfigureAwait(false);
                    break;
                }

                if (!geladen.Registered)
                {
                    await Reject(import.RequestId, geladen.Unresolved.Count > 0
                        ? $"None of these cards are in this server's catalogue: "
                            + $"{string.Join(", ", geladen.Unresolved)}"
                        : "No cards could be read from that deck.").ConfigureAwait(false);
                    break;
                }

                // The deck is in the pool now, so the lobby offers it like any other - which is
                // the whole point: the seat that imported it selects it by id like any other,
                // and cannot end up at the table with a deck the rules module does not know.
                await SendAsync(new DeckImportedMessage
                {
                    RequestId = import.RequestId,
                    DeckId = geladen.DeckId,
                    Name = geladen.Name,
                    Format = geladen.Format,
                    Cards = geladen.CardsRegistered,
                    Unresolved = geladen.Unresolved,
                    FinishesNotKept = geladen.FinishesNotKept,
                    PrintingsReplaced = geladen.PrintingsReplaced,
                    // Die Liste mitschicken: AvailableDecks kommt sonst nur im Willkommen,
                    // und ein Spieler saehe sein frisch importiertes Deck erst nach einer
                    // neuen Verbindung. Gemessen, nicht vermutet.
                    AvailableDecks = _registry.AvailableDecksFor(_session!).ToList(),
                    DeckNames = _registry.DeckNamesFor(_session!),
                }).ConfigureAwait(false);

                await SendAsync(new LobbyStateMessage
                {
                    RequestId = import.RequestId,
                    Lobby = _registry.ViewFor(_session!),
                }).ConfigureAwait(false);

                break;
            }

            case ChooseDeckMessage deck:
            {
                // A seat number makes this a host assigning a bot seat's deck; no seat keeps the
                // original meaning, "this is my deck". The host check lives in the registry.
                string? error;
                int? bracket = null;
                var ok = deck.Seat is { } seatZiel
                    ? _registry.TryAssignBotDeck(_session!, deck.LobbyId, seatZiel, deck.DeckId, bracket, out error)
                    : _registry.TryChooseDeck(_session!, deck.LobbyId, deck.DeckId, bracket, out error);

                if (!ok)
                {
                    await Reject(deck.RequestId, error!).ConfigureAwait(false);
                    break;
                }

                await SendAsync(new LobbyStateMessage
                {
                    RequestId = deck.RequestId,
                    Lobby = _registry.GetLobby(deck.LobbyId) ?? LobbyView.Empty,
                }).ConfigureAwait(false);
                break;
            }

            case SetSeatBotMessage seatBot:
            {
                if (!_registry.TrySetBot(_session!, seatBot.LobbyId, seatBot.Seat, seatBot.IsBot, out var error))
                {
                    await Reject(seatBot.RequestId, error!).ConfigureAwait(false);
                    break;
                }

                await SendAsync(new LobbyStateMessage
                {
                    RequestId = seatBot.RequestId,
                    Lobby = _registry.GetLobby(seatBot.LobbyId) ?? LobbyView.Empty,
                }).ConfigureAwait(false);
                break;
            }

            case SetReadyMessage ready:
            {
                if (!_registry.TrySetReady(_session!, ready.Ready, out var error))
                {
                    await Reject(ready.RequestId, error!).ConfigureAwait(false);
                    break;
                }

                await SendAsync(new LobbyStateMessage
                {
                    RequestId = ready.RequestId,
                    Lobby = _registry.ViewFor(_session!),
                }).ConfigureAwait(false);
                break;
            }

            case SetReconnectPolicyMessage policy:
            {
                // The revision travels with the decision, so a choice made against a table that
                // has since changed is refused rather than applied to a state it never saw.
                if (_registry.GetRoom(policy.LobbyId) is not { } presenceRoom)
                {
                    await Reject(policy.RequestId, "No such lobby.").ConfigureAwait(false);
                    break;
                }

                if (!presenceRoom.TrySetReconnectPolicy(
                        _session!.Id, policy.Revision, policy.Wait, out var policyError))
                {
                    await Reject(policy.RequestId, policyError!).ConfigureAwait(false);
                    break;
                }

                presenceRoom.BroadcastPresence();
                await SendAsync(new MatchPresenceMessage
                {
                    RequestId = policy.RequestId,
                    LobbyId = policy.LobbyId,
                    Presence = presenceRoom.PresenceFor(_session.Id),
                }).ConfigureAwait(false);
                break;
            }

            case KickSeatMessage kick:
            {
                if (!_registry.TryKick(_session!, kick.LobbyId, kick.Seat, out var error))
                {
                    await Reject(kick.RequestId, error!).ConfigureAwait(false);
                    break;
                }

                await SendAsync(new LobbyStateMessage
                {
                    RequestId = kick.RequestId,
                    Lobby = _registry.GetLobby(kick.LobbyId) ?? LobbyView.Empty,
                }).ConfigureAwait(false);
                break;
            }

            case SetLobbyNameMessage rename:
            {
                if (!_registry.TrySetLobbyName(_session!, rename.LobbyId, rename.Name, out var error))
                {
                    await Reject(rename.RequestId, error!).ConfigureAwait(false);
                    break;
                }

                await SendAsync(new LobbyStateMessage
                {
                    RequestId = rename.RequestId,
                    Lobby = _registry.GetLobby(rename.LobbyId) ?? LobbyView.Empty,
                }).ConfigureAwait(false);
                break;
            }

            case StartMatchMessage start:
            {
                if (!_registry.TryStart(_session!, start.LobbyId, out var error))
                {
                    // The room has already published its content-free notice. The host's correlated
                    // reason may contain card details only when the registry grants deck ownership.

                    await Reject(start.RequestId, error!).ConfigureAwait(false);
                    break;
                }

                var room = _registry.GetRoom(start.LobbyId);
                await SendAsync(room?.RequestedViewFor(_session!.Id, start.RequestId) ?? new ViewMessage
                {
                    RequestId = start.RequestId,
                    LobbyId = start.LobbyId,
                }).ConfigureAwait(false);
                break;
            }

            case SubmitActionMessage submit:
            {
                if (submit.Action is null)
                {
                    await Reject(submit.RequestId, "No action was sent.").ConfigureAwait(false);
                    break;
                }

                if (_registry.GetRoom(_session!.LobbyId ?? string.Empty) is not { } room)
                {
                    await Reject(submit.RequestId, "You are not in a game.").ConfigureAwait(false);
                    break;
                }

                // The engine validates. The server never decides that a move is legal.
                var result = room.Submit(_session.Id, submit.Action, out _);

                if (!result.Accepted)
                {
                    await SendAsync(new ActionRejectedMessage
                    {
                        RequestId = submit.RequestId,
                        Reason = result.Error ?? "The move was not accepted.",
                    }).ConfigureAwait(false);
                    break;
                }

                room.BroadcastViews();
                await SendAsync(new AckMessage { RequestId = submit.RequestId }).ConfigureAwait(false);
                break;
            }

            case SubmitDecisionMessage decision:
            {
                if (_registry.GetRoom(_session!.LobbyId ?? string.Empty) is not { } room)
                {
                    await Reject(decision.RequestId, "You are not in a game.").ConfigureAwait(false);
                    break;
                }

                var result = room.SubmitDecision(
                    _session.Id,
                    decision.DecisionId,
                    decision.SelectedOptionIds,
                    out _);

                if (!result.Accepted)
                {
                    await SendAsync(new ActionRejectedMessage
                    {
                        RequestId = decision.RequestId,
                        Reason = result.Error ?? "The answer was not accepted.",
                    }).ConfigureAwait(false);
                    break;
                }

                room.BroadcastViews();
                await SendAsync(new AckMessage { RequestId = decision.RequestId }).ConfigureAwait(false);
                break;
            }

            case SetBotSpeedMessage speed:
            {
                if (_registry.GetRoom(_session!.LobbyId ?? string.Empty) is not { } room)
                    await Reject(speed.RequestId, "You are not in a game.").ConfigureAwait(false);
                else if (!room.TrySetBotSpeed(_session.Id, speed.Fast, out var speedError))
                    await Reject(speed.RequestId, speedError!).ConfigureAwait(false);
                else await SendAsync(new AckMessage { RequestId = speed.RequestId }).ConfigureAwait(false);
                break;
            }

            case ConcedeMessage concede:
            {
                if (_registry.GetRoom(_session!.LobbyId ?? string.Empty) is not { } room)
                {
                    await Reject(concede.RequestId, "You are not in a game.").ConfigureAwait(false);
                    break;
                }

                // Conceding is submitted as an ordinary action, so it lands in the replay exactly like
                // any other move and a replayed match still ends.
                var result = room.Submit(
                    _session.Id,
                    new ConcedeAction { Player = RoomSeatPlayerId(room, _session.Id) },
                    out _);

                if (!result.Accepted)
                {
                    await SendAsync(new ActionRejectedMessage
                    {
                        RequestId = concede.RequestId,
                        Reason = result.Error ?? "Concede was refused.",
                    }).ConfigureAwait(false);
                    break;
                }

                room.BroadcastViews();
                await SendAsync(new AckMessage { RequestId = concede.RequestId }).ConfigureAwait(false);

                break;
            }

            case RollbackMessage rollback:
            {
                var room = _registry.GetRoom(rollback.LobbyId);
                if (room is null)
                {
                    await Reject(rollback.RequestId, $"There is no game '{rollback.LobbyId}'.").ConfigureAwait(false);
                    break;
                }

                // A save point and a rollback are one message but two different powers: marking
                // where you are changes nothing for anyone else, rewinding the match does.
                string? reason;
                PlayerView? restored = null;
                PlayerView? preview = null;
                RollbackToken? target = null;

                // A rewind sent with the token it was offered against is held to that point. One sent
                // without falls back to a step count, which is what a client that never asked for a
                // preview - or that asked before this existed - will do, and the room resolves it at
                // the moment of the press.
                var ok = rollback.SavePoint
                    ? room.TrySavePoint(_session!.Id, out reason, out restored, out preview, out var token) && (target = token) is not null
                    : rollback.Target is { } offered
                        ? room.TryRollback(_session!.Id, offered, out reason, out restored)
                        : room.TryRollback(_session!.Id, rollback.Steps, out reason, out restored);

                if (!ok)
                {
                    await Reject(rollback.RequestId, reason ?? "The match could not be rewound.")
                        .ConfigureAwait(false);

                    break;
                }

                // Everyone gets the new state, not just the player who asked. A rollback that only
                // refreshed the asker's view would leave the others holding a board that is no longer
                // real - and a client that trusts its view is exactly how that goes unnoticed.
                room.BroadcastViews();
                await SendAsync(room.RollbackState(_session!.Id) with
                {
                    RequestId = rollback.RequestId,
                    View = restored,
                    RewindPreview = preview,
                    RewindTarget = target,
                }).ConfigureAwait(false);
                break;
            }

            case SaveReplayMessage keep:
            {
                var room = _registry.GetRoom(keep.LobbyId);
                if (room is null)
                {
                    await Reject(keep.RequestId, $"There is no game '{keep.LobbyId}'.").ConfigureAwait(false);
                    break;
                }

                if (keep.Save)
                {
                    if (!_registry.ConfirmReplayFor(_session!, room, out var problem))
                    {
                        await Reject(keep.RequestId, problem ?? "The replay could not be saved.")
                            .ConfigureAwait(false);
                        break;
                    }
                }
                else
                {
                    if (!room.DeclineReplay(_session!.Id, out var problem))
                    {
                        await Reject(keep.RequestId, problem ?? "The replay could not be declined.")
                            .ConfigureAwait(false);
                        break;
                    }
                }

                // Everyone is told where the file is, or that there is not going to be one. Only the
                // host could have saved it, so a broadcast is what keeps the other client from waiting
                // for a file that will never appear.
                room.BroadcastViews();
                break;
            }

            case RematchMessage again:
            {
                var room = _registry.GetRoom(again.LobbyId);
                if (room is null)
                {
                    await Reject(again.RequestId, $"There is no game '{again.LobbyId}'.").ConfigureAwait(false);
                    break;
                }

                // Host-only, and for the same reason a rewind is: a rematch ends the game everyone has
                // been playing. One player must not be able to end it for the other.
                if (!room.TryRematch(_session!.Id, out var why))
                {
                    await Reject(again.RequestId, why ?? "The game could not be restarted.").ConfigureAwait(false);
                    break;
                }

                // The lobby is pushed before anything else, because a client that is told about a new
                // game while it still holds the old one has no way to tell which is which.
                await SendAsync(new LobbyStateMessage { RequestId = again.RequestId, Lobby = room.Snapshot() }).ConfigureAwait(false);
                room.BroadcastViews();
                break;
            }

            case RequestViewMessage view:
            {
                var room = _registry.GetRoom(view.LobbyId);
                await SendAsync(room?.RequestedViewFor(_session!.Id, view.RequestId) ?? new ViewMessage
                {
                    RequestId = view.RequestId,
                    LobbyId = view.LobbyId,
                }).ConfigureAwait(false);
                break;
            }

            default:
                // Limited events (WebSocketSession.Limited.cs).
                await Reject(message.RequestId, $"Unknown message type '{message.GetType().Name}'.").ConfigureAwait(false);
                break;
        }
    }

    /// <summary>Opens the session and tells the client who it is and what this server offers.</summary>
    private async Task WelcomeAsync(string requestId, string name, string? konto)
    {
        _session = _registry.CreateSession(name, konto);
        _session.Sink = this;
        _session.LobbyId = null;

        await SendAsync(new WelcomeMessage
        {
            RequestId = requestId,
            SessionId = _session.Id,
            // An account is welcomed under its own name, which is what a client checks the sign-in against; others see the
            // session's display name, which is "Player" where the account's name is one the list refuses.
            DisplayName = konto ?? _session.DisplayName,
            AuthenticatedAccount = konto,
            ReplayToken = _replayTransport ? _session.ReplayToken : null,
            ServerVersion = ServerInfo.Version,
            // Die Flatlist bleibt fuer Clients, die nur das Standardspiel spielen, und enthaelt
            // deshalb genau dessen Decks. Eine Liste mit den Decks aller Spiele wuerde
            // einem solchen Client Formate anbieten, die er nicht spielen kann.
            AvailableDecks = _registry.AvailableDecksFor(_session!).ToList(),

            // Die Decks aller Spiele, nach Spiel getrennt. Eine flache Liste kann nicht
            // sagen, welcher Deck zu welchem Format gehoert - und ein Client eines Spiels, der
            // die Decks eines anderen sieht, waehlt eines davon und bekommt eine Fehlermeldung.
            // ToArray(), nicht ToList(): Dictionary<string, List<string>> ist keine
            // IReadOnlyDictionary<string, IReadOnlyList<string>>. Die Kopie ist einmalig und
            // die Nachricht geht in den Serialisierer - hier wird nichts mehr geaendert.
            AvailableDecksByGame = _registry.Spiele.AlleGames()
                .ToDictionary(
                    g => g.Id,
                    g => _registry.AvailableDecksFor(_session!, g.Id),
                    StringComparer.Ordinal),
            SupportsCardBacks = true,
            SupportsBotSpeed = _registry.BotPace > TimeSpan.Zero,

            // Die Formate aller angemeldeten Spiele, nicht nur des ersten. Der Client baut sein
            // Menue aus dieser Liste, also entscheidet sie, was spielbar ist - und ein
            // Server mit zwei Spielen, der nur die Formate des einen nennt, bietet das andere
            // nicht an: nicht schlecht und nicht hinter einem Schalter, gar nicht.
            AvailableGameFormats = _registry.Spiele.AlleGames()
                .SelectMany(g => g.Formats)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList(),
            TableLimits = _registry.Spiele.AlleGames()
                .Select(g => new GameTableLimits(g.Id, g.Formats.ToArray(), g.MinPlayers, g.MaxPlayers, g.TeamsAllowed))
                .ToArray(),
        }).ConfigureAwait(false);
    }

    private static PlayerId RoomSeatPlayerId(MatchRoom room, string sessionId)
    {
        var snapshot = room.Snapshot();
        var seat = snapshot.Seats.FirstOrDefault(s => s.SessionId == sessionId);
        return seat is null ? PlayerId.None : new PlayerId(seat.Index);
    }

    private Task Reject(string? requestId, string reason) =>
        SendAsync(new ErrorMessage { RequestId = requestId ?? string.Empty, Reason = reason });

    private async Task CloseAsync(string reason)
    {
        if (_socket.State is not (WebSocketState.Open or WebSocketState.CloseReceived))
            return;

        // What was queued before the close still goes out, for a bounded time.
        await FlushAsync().ConfigureAwait(false);
        if (_socket.State is not (WebSocketState.Open or WebSocketState.CloseReceived))
            return;

        try
        {
            using var limit = new CancellationTokenSource(CloseGrace);
            await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, reason, limit.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
            // Already gone, or the peer did not answer in time.
            try { _socket.Abort(); } catch (ObjectDisposedException) { }
        }
    }

    /// <summary>
    /// Releases the seat. A player who disconnects mid-match is recorded as lost rather than having
    /// the seat silently closed, so the remaining players are not left waiting for a turn that will
    /// never come.
    /// </summary>
    /// <summary>
    /// Called when the socket is gone, however it went.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The session is removed, not just detached.</b> Detaching only cleared the sink, so the
    /// session stayed in the registry forever: its display name stayed taken until the server
    /// restarted, which is why a player who reconnected could not get their own name back. This
    /// frees both, and hands the room over to the cleanup path.
    /// </para>
    /// <para>
    /// <b>A disconnect is not a smaller event than pressing "leave".</b> The player is just as gone
    /// from the table, and a room whose last player disconnected is exactly the room nobody should
    /// be able to click on.
    /// </para>
    /// </remarks>
    private void Detach()
    {
        if (_session is not { } session)
            return;

        session.Sink = null;
        _registry.RemoveSession(session.Id);
    }
}

public static class ServerInfo
{
    /// <summary>
    /// Reported in the handshake. A client can refuse to talk to a server whose rules version it does
    /// not understand, which is what stops a rules change from silently putting clients out of step
    /// mid-match.
    /// </summary>
    public const string Version = "0.1.0";
}
