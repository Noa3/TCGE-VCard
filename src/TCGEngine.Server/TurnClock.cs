// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Server;

/// <summary>
/// A clock for the seats of one room: how long each of them has been sitting on the same turn.
/// </summary>
/// <remarks>
/// <para>
/// <b>Here and not in the engine.</b> The engine is deterministic - a replay of the same actions
/// with the same seed produces the same game, and it has no clock at all. A time limit inside it
/// would make a replay depend on when it was recorded, and a rollback would have to rewind a timer
/// that ran in wall-clock time. So the clock lives beside the room, is fed by the loop that already
/// runs every 25 ms, and is never part of the match state.
/// </para>
/// <para>
/// <b>What "the same turn" means.</b> The clock is keyed by turn number, not by turn ownership: two
/// players share one turn number in a free-for-all and each of them gets the whole budget, because
/// it is their turn to think in. When the turn number moves, everybody's used time goes back to
/// zero. A player who disconnects and comes back has spent nothing, which is the only fair reading
/// of a clock that stopped while they were away.
/// </para>
/// <para>
/// <b>Zero means no limit.</b> That is what the room is created with by default, and it is why the
/// first version of this file checked for the field's existence rather than its value - a limit of
/// zero that silently meant "expire immediately" would end every game on the server.
/// </para>
/// </remarks>
public sealed class TurnClock
{
    private readonly object _gate = new();

    /// <summary>Seconds already spent, per seat, for the turn in <see cref="_turn"/>.</summary>
    private readonly Dictionary<PlayerId, int> _verbraucht = new();

    /// <summary>When each seat's clock started, for the seats currently running.</summary>
    private readonly Dictionary<PlayerId, DateTimeOffset> _seit = new();

    private int _turn = -1;

    /// <summary>The limit in seconds, or zero for no limit.</summary>
    public int LimitSeconds { get; }

    public TurnClock(int limitSeconds)
        : this(limitSeconds, static () => DateTimeOffset.UtcNow)
    {
    }

    /// <summary>
    /// A clock that reads time from somewhere else.
    /// </summary>
    /// <remarks>
    /// <b>For tests, and only for tests.</b> A turn limit that can only be exercised by waiting five
    /// real minutes is a limit nobody will test, and the two ways it can be wrong - starting on the
    /// wrong turn, and expiring a second early or late - are both invisible to a wall-clock test. The
    /// production constructor is the one with the single argument, so there is no way to reach the
    /// injected clock from a running server.
    /// </remarks>
    internal TurnClock(int limitSeconds, Func<DateTimeOffset> jetzt)
    {
        LimitSeconds = Math.Max(0, limitSeconds);
        _jetzt = jetzt;
    }

    internal static TurnClock ForTesting(int limitSeconds, Func<DateTimeOffset> jetzt) =>
        new(limitSeconds, jetzt);

    private readonly Func<DateTimeOffset> _jetzt;

    /// <summary>Whether this clock can end a game at all.</summary>
    public bool Ueberwacht => LimitSeconds > 0;

    /// <summary>How long a seat has been on this turn, in whole seconds.</summary>
    public int Verbraucht(PlayerId sitz)
    {
        if (Ueberwacht is false)
            return 0;

        lock (_gate)
        {
            var verbraucht = _verbraucht.GetValueOrDefault(sitz);

            return _seit.TryGetValue(sitz, out var seit)
                ? verbraucht + (int)(_jetzt() - seit).TotalSeconds
                : verbraucht;
        }
    }

    /// <summary>How many seconds a seat has left on this turn, or -1 when there is no limit.</summary>
    public int Rest(PlayerId sitz) => Ueberwacht is false ? -1 : Math.Max(0, LimitSeconds - Verbraucht(sitz));

    /// <summary>
    /// Starts the clock for a seat, or keeps it running.
    /// </summary>
    /// <remarks>
    /// Idempotent, because the room's loop calls it every 25 ms and a seat that is not on its own
    /// turn has to be able to start timing the moment the turn becomes its own. Calling it once per
    /// tick and storing the first timestamp is what makes that work without a separate event.
    /// </remarks>
    public void BeginneUhr(PlayerId sitz)
    {
        if (Ueberwacht is false)
            return;

        lock (_gate)
        {
            // A turn change clears the table. Nothing is carried over: the budget is per turn, and a
            // player who used four of five minutes on turn three starts turn four with five again.
            if (_turn != TurnNumber)
            {
                _turn = TurnNumber;
                _seit.Clear();
                _verbraucht.Clear();
            }

            if (_seit.ContainsKey(sitz) is false)
                _seit[sitz] = _jetzt();
        }
    }

    /// <summary>
    /// Freezes a seat's clock where it is, without touching anybody else's.
    /// </summary>
    /// <remarks>
    /// <b>Freeze, not forget.</b> A seat that is not on its turn keeps the time it has already spent
    /// on this turn; the running total is what the next time it becomes the player's turn is measured
    /// from. Deleting the entry instead would let a seat alternate between being timed and not timed
    /// and never accumulate - which is exactly what happens in free-for-all, where the player is
    /// handed priority and taken away again many times in one turn. The only thing that clears a
    /// seat is the turn changing.
    /// </remarks>
    public void Halt(PlayerId sitz)
    {
        if (Ueberwacht is false)
            return;

        lock (_gate)
        {
            if (_seit.TryGetValue(sitz, out var seit))
            {
                _verbraucht[sitz] = _verbraucht.GetValueOrDefault(sitz) + (int)(_jetzt() - seit).TotalSeconds;
                _seit.Remove(sitz);
            }
        }
    }

    /// <summary>
    /// Clears a seat's time entirely, for a seat that has left and is not coming back to this turn.
    /// </summary>
    /// <remarks>
    /// Different from <see cref="Halt"/> on purpose: a returning player has spent no time on a turn
    /// that ran without them, and charging them for it would turn a dropped connection into a loss.
    /// </remarks>
    public void Vergiss(PlayerId sitz)
    {
        lock (_gate)
        {
            _seit.Remove(sitz);
            _verbraucht.Remove(sitz);
        }
    }

    /// <summary>The current turn number, written by the room before it calls anything else.</summary>
    public int TurnNumber { get; set; } = 1;
}
