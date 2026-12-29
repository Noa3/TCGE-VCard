// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net.Http;
using System.Net.WebSockets;
using TCGEngine.Server;

namespace TCGEngine.Client.Net;

/// <summary>
/// Comes back to a running match after the connection was lost: a new connection, a hello with the seat's token, the seat itself. Nothing of
/// it touches the screen; the table stays as it is until <see cref="Back"/> is there. No Godot type, so tests drive it against a real server.
/// </summary>
public sealed class MatchReturn(string address, string displayName, string lobbyId, string token)
{
    /// <summary>What one try brought. Exactly one of the two is set for an answer; neither when the server could not be reached.</summary>
    /// <param name="Seat">The seat is ours again.</param>
    /// <param name="Refusal">The server's reason why there is nothing to come back to; trying again is pointless.</param>
    public sealed record Result(Back? Seat, string? Refusal)
    {
        public static Result Unreachable { get; } = new(null, null);
    }

    /// <summary>The new connection with the two answers the client's model needs. Messages that came after them wait for <see cref="Attach"/>.</summary>
    public sealed class Back(ServerConnection connection, WelcomeMessage welcome, LobbyStateMessage room, Mailbox mailbox)
    {
        public ServerConnection Connection => connection;
        public WelcomeMessage Welcome => welcome;
        public LobbyStateMessage Room => room;

        /// <summary>Hands over everything that arrived meanwhile, in order, and from now on every message directly.</summary>
        public void Attach(Action<ServerMessage> receiver) => mailbox.Attach(receiver);
    }

    /// <summary>Holds messages until somebody listens.</summary>
    public sealed class Mailbox
    {
        private readonly object _gate = new();
        private readonly Queue<ServerMessage> _waiting = new();
        private Action<ServerMessage>? _receiver;
        private string? _asked;
        private TaskCompletionSource<ServerMessage>? _answer;

        public void Post(ServerMessage message)
        {
            lock (_gate)
            {
                if (_asked is not null && message.RequestId == _asked) { _asked = null; _answer!.TrySetResult(message); }
                else if (_receiver is { } receiver) receiver(message);
                else _waiting.Enqueue(message);
            }
        }

        public Task<ServerMessage> AnswerTo(string request)
        {
            lock (_gate)
            {
                _asked = request; _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
                return _answer.Task;
            }
        }

        public void Attach(Action<ServerMessage> receiver)
        {
            lock (_gate)
            {
                while (_waiting.TryDequeue(out var message)) receiver(message);
                _receiver = receiver;
            }
        }
    }

    /// <summary>How long one try may take, all of it.</summary>
    public static TimeSpan TryLimit { get; } = TimeSpan.FromSeconds(12);

    /// <summary>The pause before a try, by its number: at once, then longer and longer, never more than ten seconds.</summary>
    public static TimeSpan PauseBefore(int attempt) => TimeSpan.FromSeconds(attempt switch { <= 0 => 0, 1 => 1, 2 => 2, 3 => 4, 4 => 7, _ => 10 });

    /// <exception cref="OperationCanceledException">Only when <paramref name="cancel"/> asked for it.</exception>
    public async Task<Result> TryAsync(CancellationToken cancel)
    {
        var mailbox = new Mailbox(); var connection = new ServerConnection(mailbox.Post);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel); limit.CancelAfter(TryLimit);
        // The connection outlives this try, so it must not hang on the try's own deadline.
        using var lost = limit.Token.Register(connection.Dispose);
        try
        {
            await connection.ConnectAsync(address, displayName, CancellationToken.None);
            var hello = await Ask(new HelloMessage { RequestId = NewId(), DisplayName = displayName, ReturnLobbyId = lobbyId, RejoinToken = token });
            if (hello is not WelcomeMessage welcome) return Refused(hello);
            if (welcome.Protocol != WireTransport.Version) { connection.Dispose(); return new(null, "The match you want to return to no longer exists."); }
            var room = await Ask(new RejoinLobbyMessage { RequestId = NewId(), LobbyId = lobbyId, RejoinToken = token });
            if (room is not LobbyStateMessage { Lobby.Started: true } seat || seat.Lobby.LobbyId != lobbyId) return Refused(room);
            lost.Unregister();
            return new(new Back(connection, welcome, seat, mailbox), null);
        }
        catch (Exception ex) when (ex is OperationCanceledException or WebSocketException or HttpRequestException or IOException
            or InvalidOperationException or ObjectDisposedException)
        {
            connection.Dispose();
            cancel.ThrowIfCancellationRequested();
            return Result.Unreachable;
        }

        async Task<ServerMessage> Ask(ClientMessage message)
        {
            var answer = mailbox.AnswerTo(message.RequestId);
            await connection.SendAsync(message, limit.Token);
            return await answer.WaitAsync(limit.Token);
        }

        Result Refused(ServerMessage answer)
        {
            connection.Dispose();
            return answer switch { ErrorMessage e => new(null, e.Reason), ActionRejectedMessage r => new(null, r.Reason), _ => Result.Unreachable };
        }
    }

    private static string NewId() => Guid.NewGuid().ToString("N");
}
