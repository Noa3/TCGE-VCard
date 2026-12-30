// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

public sealed partial class MatchRoom
{
    private readonly ChatChannel _chat = new();

    /// <summary>Whether the session at a seat signed in as an operator; the registry knows, the room only shows it.</summary>
    public Func<string, bool>? IsOperatorSession { get; init; }

    public bool TryReadChat(Session session, out ChatStateMessage? state)
    {
        lock (_gate)
        {
            state = null;
            if (!IsChatMember(session)) return false;
            state = new ChatStateMessage { RoomId = LobbyId, Entries = _chat.Read() };
            return true;
        }
    }

    private bool IsChatMember(Session session) => session.LobbyId == LobbyId
        && session.Sink is not null && _sinks.TryGetValue(session.Id, out var sink)
        && ReferenceEquals(sink, session.Sink)
        && _seats.Any(s => s.SessionId == session.Id && !s.IsBot && s.Connected);

    public bool TryChat(Session session, string requestId, string text, out ChatAcceptedMessage? ack, out string? error)
    {
        lock (_gate)
        {
            ack = null; error = "Chat access denied.";
            if (!IsChatMember(session)) return false;

            // A free throw is typed as a chat command - /roll, /roll d20, /roll 3d8, /flip,
            // /flip 3 (TableRolls.TryParseCommand owns the grammar). A line it recognizes is never
            // posted as the player's own text: the server draws the result and posts one
            // server-authored line everybody reads instead, through the SAME path a deck-start
            // refusal already uses (TrySystemChat) - no new wire shape, no new ChatEntry field.
            // TrySystem's existing convention (SenderName "System", the subject named inside the
            // sentence) was already the server's way to speak in this transcript; a throw needed
            // nothing added to it.
            if (TableRolls.TryParseCommand(text, out var kind, out var sides, out var count, out var refusal))
                return TryRollCommand(session, requestId, kind, sides, count, refusal, out ack, out error);

            if (!_chat.TrySend(session, requestId, text, out var entry, out var added, out error)) return false;
            ack = new ChatAcceptedMessage { RequestId = requestId, RoomId = LobbyId, Sequence = entry!.Sequence, Notice = error };
            if (added)
            {
                var update = new ChatStateMessage { RoomId = LobbyId, Entries = _chat.Read() };
                foreach (var seat in _seats.Where(s => !s.IsBot && s.Connected && s.SessionId is not null))
                    if (_sinks.TryGetValue(seat.SessionId!, out var target)) target.Send(update);
            }
            return true;
        }
    }

    /// <summary>
    /// The recognized-command branch of <see cref="TryChat"/>, split out for readability. Called
    /// already under <c>_gate</c> and after <see cref="IsChatMember"/> passed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A refusal is rejected to the sender alone and never posted</b> - a malformed or
    /// out-of-range command is a mistake the sender made, not a line the table needs to read, so it
    /// is answered the same way any other rejected chat send is: an error back to the one session
    /// that sent it, nothing added to the transcript.
    /// </para>
    /// <para>
    /// <b>The suspension gate runs before the command is even looked at.</b> A player already
    /// muted by <see cref="ChatModeration"/> for severe language must not get a side door into the
    /// transcript through a command - the same <c>TrySend(false, ...)</c> call ordinary chat makes
    /// is made here, with the same "not severe" argument, because a throw command is not itself
    /// language the filter judges.
    /// </para>
    /// </remarks>
    private bool TryRollCommand(Session session, string requestId, TableRollKind kind, int sides, int count,
        string? refusal, out ChatAcceptedMessage? ack, out string? error)
    {
        ack = null;

        if (!session.Moderation.TrySend(false, out error))
            return false;

        if (refusal is not null)
        {
            error = refusal;
            return false;
        }

        // IsChatMember already proved a connected, non-bot seat holds this session; FirstOrDefault
        // is only ever null here against a future membership shape this method does not yet know.
        var seat = _seats.FirstOrDefault(s => s.SessionId == session.Id);
        if (seat is null)
        {
            error = "Only a seated player may throw.";
            return false;
        }

        if (!TableRollQuotaFor(seat.Index).TryTake())
        {
            error = "Table-roll rate limit: please wait.";
            return false;
        }

        var sentence = TableRollSentence(seat.DisplayName, kind, sides, count);

        if (!TrySystemChat(sentence))
        {
            error = "The throw could not be posted.";
            return false;
        }

        error = null;
        ack = new ChatAcceptedMessage { RequestId = requestId, RoomId = LobbyId, Sequence = _chat.Read()[^1].Sequence, Notice = null };
        return true;
    }
}
