// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>
/// The entry a rollback point is taken from.
///
/// A snapshot on its own is only half of rollback: to take one back you also have to know how many
/// actions produced it, so the replay log can be cut to match. Keeping the two together means the
/// state and the history can never drift apart, which is exactly the drift that makes a recorded
/// game lie about what happened.
/// </summary>
/// <param name="Snapshot">The state at this point.</param>
/// <param name="ActionCount">How many actions had been submitted when the snapshot was taken.</param>
/// <param name="Label">What the point is for, for diagnostics.</param>
public sealed record RollbackPoint(MatchSnapshot Snapshot, int ActionCount, string Label);

/// <summary>
/// Names one point in a <see cref="RollbackHistory"/> without holding on to it.
///
/// Carries the action count as well as the index, because a rewind can replace the point at an index
/// with a different one - and then the index alone would name a game that never happened.
/// </summary>
/// <param name="PointIndex">Where the point is in the list.</param>
/// <param name="ActionCount">How many actions it was taken at.</param>
public readonly record struct RollbackToken(int PointIndex, int ActionCount);

/// <summary>
/// Undo over a match's own history.
///
/// This is deliberately a *list of states* rather than a re-simulation. Replaying the action log
/// would need the same card data and rules version, would re-run every effect, and would be slower
/// the further back you went - to redo a move you just made, it would replay the whole game. A
/// snapshot costs a few kilobytes and restores in one assignment, which is what makes "take that back"
/// something a player can actually do while a match is running.
///
/// The trade is that a snapshot holds whole states, so a long game at a large history depth costs
/// real memory. The default depth is small for that reason, and the bound is enforced rather than
/// left to whoever configures it.
/// </summary>
public sealed class RollbackHistory
{
    private readonly List<RollbackPoint> _points = new();
    private readonly MatchEngine _engine;
    private int _appliedCount;

    /// <summary>
    /// The index of the point the engine currently reflects.
    ///
    /// Tracked rather than derived from the list length. Deriving it - assuming the newest point is
    /// where we are standing - is wrong the moment a rollback happens, because the rollback moves us
    /// to an *older* point while the list still has newer ones behind it. The second "undo" would
    /// then land on the same state as the first, which is worse than having no undo at all: the
    /// player presses the button and nothing happens.
    /// </summary>
    private int _standingOn = -1;

    public RollbackHistory(MatchEngine engine, int maxPoints = 64)
    {
        ArgumentNullException.ThrowIfNull(engine);

        if (maxPoints < 1)
            throw new ArgumentOutOfRangeException(nameof(maxPoints), "A history with no points cannot be taken back to.");

        _engine = engine;
        MaxPoints = maxPoints;
    }

    /// <summary>How many points are kept. The oldest is dropped when this is exceeded.</summary>
    public int MaxPoints { get; }

    public IReadOnlyList<RollbackPoint> Points => _points;

    /// <summary>How many actions have been applied since the newest point was taken.</summary>
    public int ActionsSinceLastPoint => _engine.SubmittedActionCount - _appliedCount;

    /// <summary>How many points a rewind can still step back through.</summary>
    public int PointCount => _points.Count;

    /// <summary>
    /// Where a rewind of <paramref name="steps"/> would land right now.
    ///
    /// Null when there is nowhere to go. A client cannot work this out on its own: the points are the
    /// room's bookkeeping, and a client that guessed would either promise a position it cannot deliver
    /// or refuse a rewind that would have worked. Reporting the landing point is what lets a UI offer
    /// "go back" honestly, and let a test check the result without having to reconstruct the room's
    /// history in the client.
    /// </summary>
    public RollbackPoint? TargetOf(int steps)
    {
        if (steps < 1 || _points.Count == 0)
            return null;

        return _points[Math.Max(0, _standingOn - steps)];
    }

    /// <summary>
    /// Takes a rollback point.
    ///
    /// A point is a restore *and* a log checkpoint, so taking one rewinds the history bookkeeping too.
    /// Without that, taking a point after a rollback would cut the replay log at the wrong place and
    /// produce a game record that disagrees with the state.
    /// </summary>
    /// <summary>
    /// A token naming one specific point, so a rewind asked for later can be checked against the
    /// promise made about this one.
    ///
    /// A preview is only worth showing if pressing the button gets there. In a match with a bot the
    /// game moves on between the two - the bot takes its turn, a player draws - and the point one press
    /// back reaches can change underneath the answer. A client shown one position and delivered another
    /// was told something false, and a rollback nobody can trust is worse than no rollback at all.
    /// </summary>
    public bool TryPeekToken(int steps, out RollbackToken token, out string? error)
    {
        token = default;

        if (TargetOf(steps) is not { } target)
        {
            error = "There is no point to go back to.";
            return false;
        }

        token = new RollbackToken(_points.IndexOf(target), target.ActionCount);
        error = null;
        return true;
    }

    /// <summary>
    /// Describes a point without making the engine be there.
    ///
    /// Restoring the room's own engine and putting it back does not work. A restore is not symmetric:
    /// it cuts the replay log to where the snapshot says the log was, and the log is the only record
    /// of what happened, so putting the present back afterwards restores a *state* onto a *log* that
    /// has already been cut. The room would be left describing one game while its history said
    /// another, and the next snapshot would record that disagreement as fact.
    ///
    /// A peek therefore gets an engine of its own, restores into that, and throws it away.
    /// </summary>
    /// <param name="token">The point, named earlier by <see cref="TryPeekToken"/>.</param>
    /// <param name="read">Called with a scratch engine standing on the point.</param>
    public bool TryPeek<T>(RollbackToken token, Func<MatchEngine, T> read, out T? value, out string? error)
    {
        value = default;
        error = null;

        if (token.PointIndex < 0 || token.PointIndex >= _points.Count)
        {
            error = "That point is no longer there.";
            return false;
        }

        // The action count is checked as well as the index: a rewind can put a different point at the
        // same index, and the index alone would then name a game that never happened.
        if (_points[token.PointIndex].ActionCount != token.ActionCount)
        {
            error = "That point has been replaced.";
            return false;
        }

        var rules = _engine.Rules.CreateSnapshotRules();
        if (rules is null || ReferenceEquals(rules, _engine.Rules))
        {
            error = "This rules module cannot inspect snapshots with isolated state.";
            return false;
        }

        var viewBuilder = _engine.CreateSnapshotViewBuilder();
        if (viewBuilder is null)
        {
            error = "This view policy cannot inspect snapshots with isolated state.";
            return false;
        }

        // Setup and RestoreCounters mutate a rules instance as well as MatchState. Sharing the
        // live instance would silently rewind its choices even if the read callback throws.
        var scratch = new MatchEngine(
            _engine.Config,
            rules,
            decks: _engine.ExportReplay().Decks.ToDictionary(d => d.Player.ToString(), d => (IReadOnlyList<string>)d.CardIds),
            rng: null,
            seed: _engine.Seed,
            viewBuilder: viewBuilder,
            cardDataVersion: _engine.CardDataVersion);

        if (!MatchSnapshotter.TryRestore(scratch, _points[token.PointIndex].Snapshot, out error))
            return false;

        value = read(scratch);
        return true;
    }

    public RollbackPoint Take(string label = "")
    {
        var point = new RollbackPoint(MatchSnapshotter.Capture(_engine), _engine.SubmittedActionCount, label);

        _points.Add(point);
        _appliedCount = point.ActionCount;

        // Taking a point means the engine is standing on it.
        _standingOn = _points.Count - 1;

        // Bounded on purpose. An unbounded history is an unbounded memory cost, and the failure mode
        // is a process that dies during a long game rather than one that runs out of room quietly.
        while (_points.Count > MaxPoints)
        {
            _points.RemoveAt(0);
            _standingOn--;
        }

        return point;
    }

    /// <summary>
    /// Puts the newest point back into the engine.
    ///
    /// False when there is nothing to go back to, which is a normal answer rather than an error: a
    /// player who rolls back before anything has happened gets their position back, not an error.
    /// </summary>
    public bool TryRollback(out string? error) => TryRollback(1, out error);

    /// <summary>
    /// Rewinds to a point named earlier, and refuses if that point is no longer the one it was.
    ///
    /// This is the honest form of a rewind against a promise. In a match with a bot the game moves on
    /// between the question and the press, so "one step back" can name a different position when the
    /// button is pressed than it did when it was offered. Taking the token the preview produced makes
    /// that a refusal with a reason instead of a rewind to somewhere else.
    /// </summary>
    public bool TryRollback(RollbackToken token, out string? error)
    {
        error = null;

        if (token.PointIndex < 0 || token.PointIndex >= _points.Count)
        {
            error = "That point is no longer there.";
            return false;
        }

        if (_points[token.PointIndex].ActionCount != token.ActionCount)
        {
            error = "The game has moved on since that point was offered.";
            return false;
        }

        // Land on the token's own point, not on a step count from wherever the history has got to.
        var target = token.PointIndex;

        if (target < 0)
        {
            error = "There is no point to go back to.";
            return false;
        }

        var point = _points[target];

        if (!MatchSnapshotter.TryRestore(_engine, point.Snapshot, out error))
            return false;

        // Everything after the point is not history any more.
        _points.RemoveRange(target + 1, _points.Count - target - 1);
        _appliedCount = point.ActionCount;
        _standingOn = target;
        return true;
    }

    public bool TryRollback(int steps, out string? error)
    {
        error = null;

        if (steps < 1)
        {
            error = "A rollback goes back at least one point.";
            return false;
        }

        if (_points.Count == 0)
        {
            error = "There is nothing to roll back to yet.";
            return false;
        }

        // Counted from where we are standing, not from the end of the list. A player who has already
        // gone back once and presses undo again means "one further back", and counting from the end
        // would answer "the same place again".
        var target = Math.Max(0, _standingOn - steps);
        var point = _points[target];

        if (!MatchSnapshotter.TryRestore(_engine, point.Snapshot, out error))
            return false;

        // Everything after the point is not history any more. Keeping it would mean a later rollback
        // could restore a branch that was abandoned, which is not a state the game ever passed through.
        if (target < _points.Count - 1)
            _points.RemoveRange(target + 1, _points.Count - target - 1);

        _appliedCount = point.ActionCount;
        _standingOn = target;
        return true;
    }

    /// <summary>
    /// Forgets every point, without touching the current state.
    ///
    /// The applied position moves with the list. Leaving it behind would mean the next point taken is
    /// measured against a point that no longer exists, and a rollback after a clear would cut the
    /// replay log at a position from before the clear - quietly discarding actions the game actually
    /// played.
    /// </summary>
    public void Clear()
    {
        _points.Clear();
        _appliedCount = _engine.SubmittedActionCount;
        _standingOn = -1;
    }

    /// <summary>
    /// The state as JSON, for saving and loading a rollback point across a restart.
    ///
    /// Snapshots are stored as text rather than held only in memory because a rollback that does not
    /// survive a crash is not a rollback; it is a rewind button.
    /// </summary>
    public string Serialize(RollbackPoint point) => SnapshotJson.Serialize(point.Snapshot);
}
