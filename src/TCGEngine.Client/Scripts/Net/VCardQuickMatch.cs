// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Server;

namespace TCGEngine.Client.Net;

/// <summary>
/// Sets up a local VCard match against the VCard bot on the client's own loopback server: a private room in the
/// chosen VCard format, a bot on the second seat, each seat dealt one of the module's starter decks, ready, start.
/// </summary>
/// <remarks>
/// <para>
/// <b>The same path a player takes by hand, in order.</b> Every step is an ordinary room command the server
/// answers (create, seat a bot, choose a deck, choose the bot's deck, ready, start); nothing is decided here that
/// the room would not decide for a click. Each answer is checked before the next command, and a missing or
/// different answer stops the setup with an exception instead of carrying on with a half-built room.
/// </para>
/// <para>
/// <b>Never retried.</b> A request that is not confirmed in time may still have been delivered; repeating a
/// start would be a second match. The caller reports the failure and leaves the server to its own cleanup.
/// </para>
/// </remarks>
public sealed class VCardQuickMatch(Func<ClientMessage, CancellationToken, Task> send)
{
    private sealed class Pending(string requestId, Type[] expected)
    {
        public string RequestId { get; } = requestId;
        public Type[] Expected { get; } = expected;
        public Dictionary<Type, ServerMessage> Replies { get; } = new();
        public TaskCompletionSource<IReadOnlyDictionary<Type, ServerMessage>> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private readonly object _gate = new();
    private Pending? _pending;
    private bool _started;

    /// <summary>Receives only messages from the connection that owns this setup.</summary>
    public void Observe(ServerMessage message)
    {
        lock (_gate)
        {
            var pending = _pending;
            if (pending is null || message.RequestId != pending.RequestId || pending.Completion.Task.IsCompleted) return;
            if (message is ActionRejectedMessage or ErrorMessage)
            {
                // Remote prose can name a deck's cards; the UI shows a local, translated failure instead.
                pending.Completion.TrySetException(new InvalidOperationException("The server refused the VCard setup."));
                return;
            }
            var type = message.GetType();
            if (!pending.Expected.Contains(type)) return;
            pending.Replies.TryAdd(type, message);
            if (pending.Expected.All(pending.Replies.ContainsKey))
                pending.Completion.TrySetResult(new Dictionary<Type, ServerMessage>(pending.Replies));
        }
    }

    public async Task<ViewMessage> StartAsync(string sessionId, string roomName, string gameFormat, string playerDeck,
        string botDeck, bool openingHandAssist = false, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(gameFormat);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_started) throw new InvalidOperationException("This VCard setup has already started.");
            _started = true;
        }

        var created = await ExchangeAsync(new CreateLobbyMessage
        {
            Name = roomName, Format = LobbyFormat.Duel, GameFormat = gameFormat, MaxPlayers = 2,
            TurnLimitSeconds = 0, Private = true, AllowSpectators = false, Teams = false,
            OpeningHandAssist = openingHandAssist,
        }, cancellationToken, typeof(LobbyStateMessage));
        var room = ((LobbyStateMessage)created[typeof(LobbyStateMessage)]).Lobby;
        var lobbyId = room.LobbyId;
        Validate(room, lobbyId, sessionId, gameFormat, openingHandAssist);

        var bot = await ExchangeAsync(new SetSeatBotMessage { LobbyId = lobbyId, Seat = 1, IsBot = true },
            cancellationToken, typeof(LobbyStateMessage));
        room = ((LobbyStateMessage)bot[typeof(LobbyStateMessage)]).Lobby;
        Validate(room, lobbyId, sessionId, gameFormat, openingHandAssist);
        if (!room.Seats[1].Occupied || !room.Seats[1].IsBot)
            throw new InvalidDataException("The VCard bot seat was not confirmed.");

        var own = await ExchangeAsync(new ChooseDeckMessage { LobbyId = lobbyId, DeckId = playerDeck },
            cancellationToken, typeof(LobbyStateMessage));
        room = ((LobbyStateMessage)own[typeof(LobbyStateMessage)]).Lobby;
        Validate(room, lobbyId, sessionId, gameFormat, openingHandAssist);
        if (room.Seats[0].DeckId != playerDeck) throw new InvalidDataException("The own deck was not confirmed.");

        var theirs = await ExchangeAsync(new ChooseDeckMessage { LobbyId = lobbyId, DeckId = botDeck, Seat = 1 },
            cancellationToken, typeof(LobbyStateMessage));
        room = ((LobbyStateMessage)theirs[typeof(LobbyStateMessage)]).Lobby;
        Validate(room, lobbyId, sessionId, gameFormat, openingHandAssist);
        if (room.Seats[1].DeckId != botDeck) throw new InvalidDataException("The bot's deck was not confirmed.");

        var ready = await ExchangeAsync(new SetReadyMessage { LobbyId = lobbyId, Ready = true },
            cancellationToken, typeof(LobbyStateMessage));
        room = ((LobbyStateMessage)ready[typeof(LobbyStateMessage)]).Lobby;
        Validate(room, lobbyId, sessionId, gameFormat, openingHandAssist);
        if (!room.ReadyToStart) throw new InvalidDataException("The VCard room did not confirm that it can start.");

        var started = await ExchangeAsync(new StartMatchMessage { LobbyId = lobbyId }, cancellationToken, typeof(ViewMessage));
        var view = (ViewMessage)started[typeof(ViewMessage)];
        if (view.LobbyId != lobbyId || view.View is null || view.View.Players.Count != 2
            || view.View.Viewer.Value != 0 || view.View.Outcome is not null)
            throw new InvalidDataException("The server did not confirm a playable VCard match.");
        return view;
    }

    private static void Validate(LobbyView room, string lobbyId, string sessionId, string gameFormat, bool openingHandAssist)
    {
        if (string.IsNullOrWhiteSpace(lobbyId) || room.LobbyId != lobbyId || room.HostSessionId != sessionId
            || room.GameId != "vcard" || room.GameFormat != gameFormat || room.Format != LobbyFormat.Duel
            || room.Started || room.MaxPlayers != 2 || room.Seats.Count != 2 || room.Seats[0].SessionId != sessionId
            || !room.Private || room.AllowSpectators || room.OpeningHandAssist != openingHandAssist)
            throw new InvalidDataException("The server did not confirm the requested local VCard room.");
    }

    private async Task<IReadOnlyDictionary<Type, ServerMessage>> ExchangeAsync(ClientMessage command,
        CancellationToken cancellationToken, params Type[] expected)
    {
        command = command with { RequestId = "quick-vcard-" + Guid.NewGuid().ToString("N") };
        var pending = new Pending(command.RequestId, expected);
        lock (_gate)
        {
            if (_pending is not null) throw new InvalidOperationException("A VCard setup request is already pending.");
            _pending = pending;
        }
        try
        {
            await send(command, cancellationToken);
            return await QuickMatchAnswer.WaitAsync(pending.Completion.Task,
                "The VCard setup was not confirmed before its deadline.", cancellationToken);
        }
        finally
        {
            lock (_gate) { if (ReferenceEquals(_pending, pending)) _pending = null; }
        }
    }
}
