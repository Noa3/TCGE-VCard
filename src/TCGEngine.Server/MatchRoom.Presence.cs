// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Server;

public sealed partial class MatchRoom
{
    public TimeProvider PresenceClock { get; set; } = TimeProvider.System;
    private string _presenceKey = "";
    private long _presenceRevision;

    /// <summary>
    /// The last state broadcast, so an unchanged table stays quiet.
    /// </summary>
    /// <remarks>
    /// <b>What "changed" means is the whole seat list, not a flag.</b> A disconnect, a rejoin,
    /// a forfeit and a decision to start waiting all show up here, and a revision counter alone
    /// would miss the ones that do not bump it. The string is compared, so a change that reaches
    /// the client always reaches it.
    /// </remarks>
    private string _lastPresenceSent = "";
    private bool? _waitForReconnect;
    private int? _loneConnectedSeat;
    private bool _presencePaused;
    private bool _choiceRequired;

    private bool ActiveSeat(Seat seat) => Engine is not null && seat.Index < Engine.State.Players.Count
        && !Engine.State.Players[seat.Index].HasLost;

    // All callers already own _gate. A seat change invalidates both an old choice and in-flight commands.
    private void RefreshPresence()
    {
        var key = string.Join(";", _seats.Select(s => $"{s.Index}:{s.Connected}:{s.HeldForDisconnect}:{ActiveSeat(s)}"));
        if (_presenceKey != key)
        {
            _presenceKey = key; _presenceRevision++; _waitForReconnect = null;
            _passiveBlockedState = null; _passiveBlockedReason = null;
        }
        var running = Started && Engine is not null && Engine.Outcome is null;
        var present = _seats.Where(s => !s.IsBot && s.Connected && ActiveSeat(s)).ToArray();
        var absent = running && _seats.Any(s => !s.IsBot && s.HeldForDisconnect && ActiveSeat(s));
        _loneConnectedSeat = absent && present.Length == 1 ? present[0].Index : null;
        _choiceRequired = _loneConnectedSeat is not null && _waitForReconnect is null;
        _presencePaused = absent && (present.Length == 0 || (_loneConnectedSeat is not null && _waitForReconnect != false));
        if (_presencePaused) foreach (var seat in _seats) Uhr.Halt(seat.PlayerId);
    }

    public MatchPresenceView PresenceFor(string sessionId)
    {
        lock (_gate)
        {
            RefreshPresence();
            var now = PresenceClock.GetUtcNow();
            return new MatchPresenceView
            {
                Players = _seats.Where(s => s.Occupied).Select(s => new PlayerPresenceView(s.Index, s.Connected, s.IsBot,
                    s.HeldForDisconnect && s.DisconnectedAt is { } at ? (int)Math.Clamp((now-at).TotalSeconds,0,int.MaxValue) : null)).ToArray(),
                Revision = _presenceRevision, WaitingForReconnect = _presencePaused, ChoiceRequired = _choiceRequired,
                CanChoose = _loneConnectedSeat is { } index && _seats[index].SessionId == sessionId,
                BlockedReason = _passiveBlockedReason,
            };
        }
    }

    public bool TrySetReconnectPolicy(string sessionId, long revision, bool wait, out string? error)
    {
        lock (_gate)
        {
            RefreshPresence(); error = null;
            if (_loneConnectedSeat is not { } index || _seats[index].SessionId != sessionId)
            { error = "Only the last connected active player can choose whether to wait."; return false; }
            if (revision != _presenceRevision)
            { error = "Player presence changed. Choose again using the current table state."; return false; }
            _waitForReconnect = wait; _presenceRevision++; RefreshPresence();
            return true;
        }
    }

    /// <summary>Advance transport clocks and at most one passive absence step under the same room lock.</summary>
    public bool TickPresenceAndClock()
    {
        lock (_gate)
        {
            RefreshPresence();
            if (!Started || Engine is null || Engine.Outcome is not null || _presencePaused) return false;
            Uhr.TurnNumber = Engine.State.TurnNumber;
            var timed = IsWaitingOnHuman(out var player) && _seats[(int)player.Value].Connected ? player : PlayerId.None;
            foreach (var seat in _seats) if (seat.PlayerId != timed) Uhr.Halt(seat.PlayerId);
            if (timed.IsValid && Uhr.Ueberwacht)
            {
                Uhr.BeginneUhr(timed);
                if (Uhr.Rest(timed) <= 0) { ForfeitOnTime(timed); RefreshPresence(); return true; }
            }
            return TryRunOneDisconnectedAction();
        }
    }

    private string? _passiveBlockedReason;
    private DateTimeOffset _nextPassiveAction;
    private string? _passiveBlockedState;

    public bool TryRunOneDisconnectedAction()
    {
        lock (_gate)
        {
            RefreshPresence();
            if (Engine is null || Engine.Outcome is not null || _presencePaused || !Started) return false;
            var pending = Engine.State.PendingDecisions.FirstOrDefault();
            var owner = pending?.Player ?? StepOwner(Engine.State);
            if (!owner.IsValid || (int)owner.Value >= _seats.Count || !_seats[(int)owner.Value].HeldForDisconnect)
            { var had = _passiveBlockedReason is not null; _passiveBlockedReason = null; return had; }
            var stateKey=$"{Engine.State.TurnNumber}:{Engine.State.LogicalTime}:{Engine.State.Phase}:{owner}:{pending?.Id}";
            if (_passiveBlockedState==stateKey) return false;
            var now = PresenceClock.GetUtcNow();
            if (now < _nextPassiveAction) return false;
            _nextPassiveAction = now.AddMilliseconds(750);
            ActionResult? result = null;
            // A lost connection does not authorize a strategic answer on a human's behalf.
            // Preserve every question for its owner; the existing grace-period forfeit handles
            // permanent departure. Passive priority/combat steps remain available without a question.
            if (pending is null)
            {
                var legal = Engine.Rules.GetLegalActions(Engine.State,owner);
                var action = legal.FirstOrDefault(a => a.Action is PassPriorityAction)
                    ?? legal.FirstOrDefault(a => a.Action is DeclareAttackersAction { Attackers.Count: 0 })
                    ?? legal.FirstOrDefault(a => a.Action is DeclareBlockersAction { Assignments.Count: 0 })
                    ?? legal.FirstOrDefault(a => a.Action is AssignCombatDamageAction);
                if (action is not null) result = Engine.Submit(action.Action);
            }
            if (result?.Accepted == true) { _passiveBlockedReason = null; _passiveBlockedState = null; RefreshPresence(); return true; }
            // Never guess a spell/ability or leak a private decision through a public error.
            const string blocked = "A required decision has no supported passive answer. Waiting for that player to reconnect.";
            var changed = _passiveBlockedReason != blocked; _passiveBlockedReason = blocked; _passiveBlockedState = stateKey; return changed;
        }
    }
    /// <summary>Sends each seated session its own view of who is at the table.</summary>
    /// <remarks>
    /// <para>
    /// <b>Per session, not one message for the room.</b> <see cref="MatchPresenceView.CanChoose"/>
    /// and <see cref="MatchPresenceView.WaitingForReconnect"/> are answers about the reader, so a
    /// broadcast would tell two players at one table contradictory things about the same field.
    /// </para>
    /// <para>
    /// <b>Cheap enough to call every tick.</b> That is what makes it correct: a presence feature
    /// that is refreshed by whoever remembered to refresh it is a presence feature that shows a
    /// player who left as still seated until something else happened to the room.
    /// </para>
    /// </remarks>
    public void BroadcastPresence()
    {
        lock (_gate)
        {
            if (!Started || Engine is null)
                return;

            // Only when something actually changed. The pump loop calls this every tick, and a
            // message per tick is a message every 25 ms to every client at the table - 40 of them
            // per second for a presence that says the same thing it said a moment ago. Measured
            // on a duel that had not moved: 1194 messages for 4 board views.
            // RefreshPresence first: it is what advances _presenceRevision, and reading the
            // revision before calling it would see the previous tick's value and never match
            // itself - which is a send on every tick, exactly what this is here to prevent.
            RefreshPresence();

            var schluessel = string.Join("|", _seats.Select(s =>
                $"{s.Index}:{s.Connected}:{s.HeldForDisconnect}:{s.IsBot}:{ActiveSeat(s)}"))
                + "#" + _presenceRevision + "#" + _waitForReconnect + "#" + _presencePaused
                + "#" + _passiveBlockedReason;

            if (_lastPresenceSent == schluessel)
                return;

            _lastPresenceSent = schluessel;

            foreach (var (sessionId, sink) in _sinks)
            {
                var sitz = _seats.FirstOrDefault(s => s.SessionId == sessionId);
                if (sitz is null)
                    continue;

                sink.Send(new MatchPresenceMessage
                {
                    LobbyId = LobbyId,
                    Presence = PresenceFor(sessionId),
                });
            }
        }
    }
}
