// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Explores every line of the learner's one turn in a puzzle lesson: every legal action and every answer to every question, the
/// sparring partner and the automatic continues played by <see cref="VCardLessonRun"/> exactly as in the lesson.
/// </summary>
/// <remarks>
/// <para>
/// <b>Replay, not a copy.</b> Each line is played again from the start of the match: the lesson is deterministic (stacked decks,
/// pinned seed, the bot's pinned seed), so a path of choice indices reaches the same table every time, and nothing has to be cloned
/// that the rules keep to themselves.
/// </para>
/// <para>
/// <b>Deduplicated by state.</b> Two lines that reach the same table - every zone in order (hands and discard piles as sets), every
/// card's counters, modifiers, tags and face, the open question and the learner's offers - and have played the same cards are one
/// node; the multiset of moves is part of the key so a "this turn" condition can never be folded away.
/// </para>
/// </remarks>
internal sealed class VCardPuzzleSearch
{
    /// <summary>One finished line: the moves, the table it ended the turn with, and how the round went.</summary>
    public sealed record Line(IReadOnlyList<int> Path, IReadOnlyList<string> Moves, string EndState, bool Won, bool Stuck, bool CoinFlipped,
        int LearnerPowerLevel, int SparringPowerLevel, string LearnerActive);

    private readonly VCardLesson _lesson;
    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);

    private VCardPuzzleSearch(VCardLesson lesson) => _lesson = lesson;

    /// <summary>A search that has explored nothing yet, for replaying single lines.</summary>
    public static VCardPuzzleSearch For(VCardLesson lesson, bool fresh = false) => new(lesson) { Fresh = fresh };

    /// <summary>Matches played from the start (one per edge of the search).</summary>
    public int Replays { get; private set; }

    /// <summary>Distinct decision points of the learner's turn.</summary>
    public int Nodes => _seen.Count;

    /// <summary>Every finished line, one per distinct last decision point and last move.</summary>
    public List<Line> Lines { get; } = [];

    /// <summary>Distinct tables the learner ended the turn with, and whether that table won.</summary>
    public Dictionary<string, bool> EndStates { get; } = new(StringComparer.Ordinal);

    /// <summary>Explores the lesson's Solve step completely.</summary>
    /// <param name="lesson">The lesson.</param>
    /// <param name="keyHoldsMoves">Keep two states apart that were reached with different cards.</param>
    /// <param name="maxDepth">A line longer than this fails the search: the turn would not end.</param>
    /// <remarks>
    /// Depth first. A node's snapshot is taken once and every child is the node restored plus one choice, so an edge costs one
    /// restore and one move; <see cref="Replay"/> plays a whole line from the start of the match, which the test uses to check
    /// a sample of lines against what the restored search found.
    /// </remarks>
    public static VCardPuzzleSearch Explore(VCardLesson lesson, bool keyHoldsMoves = false, int maxDepth = 16)
    {
        var search = new VCardPuzzleSearch(lesson) { KeyHoldsMoves = keyHoldsMoves };
        var (root, _) = search.Replay([]);
        var stack = new Stack<Pending>();
        search.Expand(root, [], [], stack, maxDepth);
        while (stack.Count > 0)
        {
            var next = stack.Pop();
            search.Replays++;
            var run = search.RestoreTo(next.Parent);
            var choices = Choices(run);
            Assert.Equal(next.Label, choices[next.Index].Label);
            choices[next.Index].Apply(run);
            int[] path = [.. next.Path, next.Index];
            List<string> moves = [.. next.Moves, next.Label];
            if (IsFinished(run))
            {
                search.Finish(run, path, moves, next.Board, next.Levels);
                continue;
            }

            search.Expand(run, path, moves, stack, maxDepth);
        }

        return search;
    }

    private sealed record Pending(MatchSnapshot Parent, int[] Path, List<string> Moves, string Board, (int, int, string) Levels, int Index, string Label);

    private void Expand(VCardLessonRun run, int[] path, List<string> moves, Stack<Pending> stack, int maxDepth)
    {
        var choices = Choices(run);
        var board = BoardKey(run);
        var key = board + "|offers:" + string.Join(";", choices.Select(choice => choice.Label))
                  + (KeyHoldsMoves ? "|moves:" + string.Join(";", moves.Order(StringComparer.Ordinal)) : "");
        if (!_seen.Add(key))
            return;
        Assert.True(path.Length < maxDepth, $"A line is longer than {maxDepth} moves: {string.Join(" / ", moves)}");
        var snapshot = MatchSnapshotter.Capture(run.Engine);
        var levels = (run.PowerLevel(run.Learner).Total, run.PowerLevel(run.Opponent).Total,
            run.State.Zone(VCardRules.ActiveSpot(run.Learner)).Order.Select(run.NameOf).FirstOrDefault() ?? "");
        for (var index = choices.Count - 1; index >= 0; index--)
            stack.Push(new Pending(snapshot, path, moves, board, levels, index, choices[index].Label));
    }

    private VCardLessonRun RestoreTo(MatchSnapshot snapshot)
    {
        var run = _run!;
        // The session only needs its step back: HasFailed is read from the turn number again by the next look at the table.
        Assert.True(MatchSnapshotter.TryRestore(run.Engine, snapshot, out var error), error);
        run.Engine.LeereViewCache();
        run.Session.Restore(_solveIndex);
        run.Settle();
        return run;
    }

    /// <summary>The cards played so far are part of a state's key (safer, slower; the test checks both give the same answer).</summary>
    public bool KeyHoldsMoves { get; init; }

    /// <summary>Play every line from the start of the match (slow; the snapshot is checked against it).</summary>
    public bool Fresh { get; init; }

    private void Finish(VCardLessonRun run, int[] path, List<string> moves, string board, (int Learner, int Sparring, string Active) levels)
    {
        (_learnerLevel, _sparringLevel, _learnerActive) = levels;
        var won = Won(run);
        var line = new Line(path, moves, board + "|" + moves[^1], won, run.Session.IsStuck(run.Engine.Outcome, run.Engine.Outcome == MatchOutcome.PlayerAWin),
            run.State.RandomOutcomes.LastSequence > _coinsAtStart, _learnerLevel, _sparringLevel, _learnerActive);
        Lines.Add(line);
        if (EndStates.TryGetValue(board, out var before))
            Assert.True(before == won, $"The same table both won and did not: {string.Join(" / ", moves)}");
        EndStates[board] = won;
    }

    private VCardLessonRun? _run;
    private MatchSnapshot? _start;
    private int _solveIndex;
    private long _coinsAtStart;
    private int _learnerLevel, _sparringLevel;
    private string _learnerActive = "";

    /// <summary>Plays the lesson up to its Solve step, then the given choices.</summary>
    public (VCardLessonRun Run, List<string> Moves) Replay(IReadOnlyList<int> path)
    {
        Replays++;
        if (Fresh || _run is null)
        {
            _run = Begin(_lesson);
            _start = MatchSnapshotter.Capture(_run.Engine);
            _solveIndex = _run.Session.Index;
        }
        else
        {
            RestoreTo(_start!);
        }

        var run = _run;
        _coinsAtStart = run.State.RandomOutcomes.LastSequence;
        var moves = new List<string>();
        foreach (var index in path)
        {
            var choices = Choices(run);
            Assert.True(index < choices.Count, $"The replay went another way after {string.Join(" / ", moves)}.");
            // The Power Levels the round's combat compares: read before the last move (the end of the turn) is made.
            _learnerLevel = run.PowerLevel(run.Learner).Total;
            _sparringLevel = run.PowerLevel(run.Opponent).Total;
            _learnerActive = run.State.Zone(VCardRules.ActiveSpot(run.Learner)).Order.Select(run.NameOf).FirstOrDefault() ?? "";
            moves.Add(choices[index].Label);
            choices[index].Apply(run);
        }

        return (run, moves);
    }

    /// <summary>The lesson up to the learner's own decisions in the Solve step.</summary>
    public static VCardLessonRun Begin(VCardLesson lesson)
    {
        var run = new VCardLessonRun(lesson);
        for (var guard = 0; guard < 20 && run.Session.Current is { Kind: not VCardTutorialKind.Solve } step; guard++)
        {
            run.AnswerQuestions();
            if (step.Kind == VCardTutorialKind.Read)
                Assert.True(run.Session.Advance(), step.Id);
            else
                run.Settle();
        }

        Assert.Equal(VCardTutorialKind.Solve, run.Session.Current?.Kind);
        run.Settle();
        return run;
    }

    /// <summary>True once the turn is over: the round's combat was won, or the try failed, or the match ended.</summary>
    public static bool IsFinished(VCardLessonRun run) =>
        Won(run) || run.Session.HasFailed || run.Engine.Outcome is not null || Choices(run).Count == 0;

    /// <summary>The Solve step is behind the learner: they won the round's combat.</summary>
    public static bool Won(VCardLessonRun run) =>
        run.Session.IsComplete || run.Session.Current is { Kind: not VCardTutorialKind.Solve } current
        && run.Lesson.Steps.ToList().FindIndex(step => step.Kind == VCardTutorialKind.Solve) < run.Lesson.Steps.ToList().IndexOf(current);

    /// <summary>What the learner may do now: answer the open question any legal way, or take any offered action.</summary>
    public static IReadOnlyList<(string Label, Action<VCardLessonRun> Apply)> Choices(VCardLessonRun run)
    {
        var state = run.State;
        var result = new List<(string, Action<VCardLessonRun>)>();
        if (run.Engine.Outcome is not null)
            return result;
        if (state.PendingDecisions.Count > 0)
        {
            var request = state.PendingDecisions[0];
            if (request.Player != run.Learner)
                return result;
            var enabled = request.Options.Where(option => option.Enabled).ToList();
            for (var size = request.MinSelections; size <= Math.Min(request.MaxSelections, enabled.Count); size++)
            {
                foreach (var picks in Combinations(enabled, size))
                {
                    var ids = picks.Select(option => option.Id).ToArray();
                    result.Add(($"answer: {request.Prompt} -> {string.Join(", ", picks.Select(option => option.Label))}", target =>
                    {
                        var open = target.State.PendingDecisions[0];
                        Assert.True(target.Engine.SubmitAnswer(new DecisionAnswer(open.Id, ids)).Accepted);
                        target.Settle();
                    }));
                }
            }

            return result;
        }

        if (state.PriorityPlayer != run.Learner)
            return result;
        var offers = run.Engine.ViewFor(run.Learner).LegalActions.Where(offer => offer.Action.Player == run.Learner).ToList();
        for (var index = 0; index < offers.Count; index++)
        {
            var label = offers[index].Label;
            var at = index;
            result.Add((label, target =>
            {
                var again = target.Engine.ViewFor(target.Learner).LegalActions.Where(offer => offer.Action.Player == target.Learner).ToList();
                Assert.Equal(label, again[at].Label);
                target.Play(again[at]);
            }));
        }

        return result;
    }

    private static IEnumerable<List<DecisionOption>> Combinations(List<DecisionOption> options, int size, int start = 0)
    {
        if (size == 0)
        {
            yield return [];
            yield break;
        }

        for (var index = start; index <= options.Count - size; index++)
        {
            foreach (var rest in Combinations(options, size - 1, index + 1))
                yield return [options[index], .. rest];
        }
    }

    /// <summary>The table as text: every zone, every card's face, counters, modifiers and tags, and the open question.</summary>
    public static string BoardKey(VCardLessonRun run)
    {
        var state = run.State;
        var text = new StringBuilder();
        text.Append(state.TurnNumber).Append('/').Append(state.Phase).Append('/').Append(state.ActivePlayer.Value).Append('|');
        foreach (var zone in state.Zones.OrderBy(zone => zone.Id.ToString(), StringComparer.Ordinal))
        {
            if (zone.Count == 0)
                continue;
            var cards = zone.Order.Select(id => CardKey(state.Cards.Get(id)));
            if (zone.Kind is ZoneKind.Hand or ZoneKind.Graveyard)
                cards = cards.Order(StringComparer.Ordinal);
            text.Append(zone.Id).Append(':').AppendJoin(',', cards).Append(';');
        }

        foreach (var request in state.PendingDecisions)
            text.Append("|ask:").Append(request.Player.Value).Append(request.Prompt).Append(':').AppendJoin(',', request.Options.Select(option => option.Label));
        return text.ToString();
    }

    private static string CardKey(CardInstance card)
    {
        var text = new StringBuilder(card.DefinitionId);
        if (card.IsFaceDown) text.Append("~down");
        if (card.IsTapped) text.Append("~tapped");
        foreach (var counter in card.Counters.OrderBy(counter => counter.Type, StringComparer.Ordinal))
            text.Append('~').Append(counter.Type).Append('=').Append(counter.Amount);
        foreach (var modifier in card.StatModifiers.GroupBy(modifier => modifier.Stat).OrderBy(group => group.Key, StringComparer.Ordinal))
            text.Append('~').Append(modifier.Key).Append(modifier.Sum(item => item.Delta));
        foreach (var tag in card.Tags.Order(StringComparer.Ordinal))
            text.Append("~#").Append(tag);
        return text.ToString();
    }
}
