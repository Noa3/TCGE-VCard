// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Lesson 3, the puzzle: the whole of the learner's turn explored (<see cref="VCardPuzzleSearch"/>), and what that search found
/// pinned - wins exist, every win brings Arielle into the Active Spot with Hot Swap, the obvious lines lose or tie, no line flips a
/// coin, and the documented solution plays through the lesson the way the screen plays it.
/// </summary>
public sealed class VCardPuzzleLessonTests
{
    private static readonly VCardCatalog Catalogue = VCardCatalog.Load();

    private static readonly Lazy<VCardPuzzleSearch> Search = new(() => VCardPuzzleSearch.Explore(VCardPuzzleLesson.Lesson));


    /// <summary>Plays the first offer of the learner's that matches, and answers what it asks with the option named.</summary>
    private static void Play(VCardLessonRun run, string card, Func<PlayCardAction, bool>? where = null, string? answer = null)
    {
        var offer = run.Engine.ViewFor(run.Learner).LegalActions.First(offer => offer.Action is PlayCardAction play
            && run.DefinitionOf(play.Card) == card && (where?.Invoke(play) ?? true));
        run.Play(offer);
        while (run.State.PendingDecisions is [var request, ..] && request.Player == run.Learner)
        {
            var option = request.Options.First(option => option.Enabled && (answer is null || option.Label.StartsWith(answer, StringComparison.Ordinal)));
            Assert.True(run.Engine.SubmitAnswer(new DecisionAnswer(request.Id, [option.Id])).Accepted);
            run.Settle();
        }
    }

    private static void EndTurn(VCardLessonRun run) =>
        run.Play(run.Engine.ViewFor(run.Learner).LegalActions.First(offer => offer.Action is PassPriorityAction));

    private static (int Learner, int Sparring) Levels(VCardLessonRun run) =>
        (run.PowerLevel(run.Learner).Total, run.PowerLevel(run.Opponent).Total);

    /// <summary>
    /// The documented solution: Arielle onto the Backstage, Hot Swap with its +1 on Arielle, the Electric Mascot, Arielle's evolution, end the turn.
    /// </summary>
    internal static void Solve(VCardLessonRun run) => Solve(run, null);

    private static void Solve(VCardLessonRun run, List<(int, int)>? levels)
    {
        Play(run, VCardPuzzleLesson.Arielle, play => play.Targets.Count == 0);
        levels?.Add(Levels(run));
        Play(run, VCardPuzzleLesson.HotSwap, answer: "Arielle");
        levels?.Add(Levels(run));
        Play(run, VCardPuzzleLesson.Electrobytes);
        levels?.Add(Levels(run));
        Play(run, VCardPuzzleLesson.ArielleEvolved);
        levels?.Add(Levels(run));
        EndTurn(run);
    }

    [Fact]
    public void TheSparringTurnIsTheSameEveryTimeAndLeavesMonarchAheadAtEleven()
    {
        var first = VCardPuzzleSearch.Begin(VCardPuzzleLesson.Lesson);
        Assert.Equal(VCardPuzzleSearch.BoardKey(first), VCardPuzzleSearch.BoardKey(VCardPuzzleSearch.Begin(VCardPuzzleLesson.Lesson)));

        // It entered, evolved and played its Mascot: Monarch PL9, Gwub +1, Water over Fire +1.
        var (me, them) = (first.Learner, first.Opponent);
        Assert.Equal("vcard:rs-002", first.DefinitionOf(first.State.Zone(VCardRules.ActiveSpot(them)).Order.Single()));
        Assert.Equal("vcard:rs-129", first.DefinitionOf(first.State.Zone(VCardRules.MascotSpot(them)).Order.Single()));
        var theirs = first.PowerLevel(them);
        Assert.Equal((11, 9, 1, 1), (theirs.Total, theirs.ValueOf("Evolution"), theirs.ValueOf("MascotElementBonus"), theirs.ValueOf("ElementalAdvantage")));

        // The learner's turn, Main Phase, nothing asked: Trickywi face up with 8, the hand of the puzzle, Arielle from the Draw Phase.
        Assert.Equal((me, VCardRules.PhaseMain), (first.State.ActivePlayer, first.State.Phase));
        Assert.Empty(first.State.PendingDecisions);
        Assert.Equal(8, first.PowerLevel(me).Total);
        Assert.Equal(VCardPuzzleLesson.Trickywi, first.DefinitionOf(first.State.Zone(VCardRules.ActiveSpot(me)).Order.Single()));
        Assert.Equal(
            new[] { VCardPuzzleLesson.TrickywiEvolved, VCardPuzzleLesson.Rancid, VCardPuzzleLesson.Electrobytes, VCardPuzzleLesson.CriticalCondition, VCardPuzzleLesson.HotSwap, VCardPuzzleLesson.ArielleEvolved, VCardPuzzleLesson.Arielle }.Order(),
            first.State.Zone(ZoneId.Of(ZoneKind.Hand, me)).Order.Select(first.DefinitionOf).Order());
        Assert.Equal(0, first.State.Zone(VCardRules.WorldSpot).Count);
    }

    [Fact]
    public void EveryCardOfThePuzzleIsReadAndBothDecksAreLegal()
    {
        var lesson = VCardPuzzleLesson.Lesson;
        Assert.Null(lesson.Validate());
        Assert.Null(VCardDeckValidator.Validate(lesson.Format, lesson.LearnerDeck.Select(Catalogue.Require).ToList()));
        Assert.Null(VCardDeckValidator.Validate(lesson.Format, lesson.SparringDeck.Select(Catalogue.Require).ToList()));

        // The opening hands, the draws and what the turn can draw: whatever prints a rule, the reader runs.
        var rules = lesson.CreateRules(Catalogue);
        foreach (var id in lesson.LearnerDeck.Take(11).Concat(lesson.SparringDeck.Take(11)).Distinct())
        {
            var card = Catalogue.Require(id);
            if (card.TextKind is VCardTextKind.Rule or VCardTextKind.MaybeRule)
                Assert.True(rules.ReadingOf(id).Supported, $"{card.Name}: {rules.ReadingOf(id).Reason}");
        }
    }

    [Fact]
    public void TheWholeTurnIsSearchedAndEveryWinBringsArielleForwardWithHotSwapWithoutACoin()
    {
        var search = Search.Value;

        Assert.NotEmpty(search.Lines);
        Assert.Contains(search.Lines, line => line.Won);
        Assert.Contains(search.EndStates, end => !end.Value);

        // The idea, in every win: Hot Swap was played and Arielle fights. Every other line - the Mascot, evolving, Critical Condition,
        // anything without Hot Swap - does not win.
        Assert.All(search.Lines.Where(line => line.Won), line =>
        {
            Assert.Contains(line.Moves, move => move == "Play Hot Swap");
            Assert.Equal("Arielle", line.LearnerActive);
            Assert.True(line.LearnerPowerLevel > line.SparringPowerLevel, string.Join(" / ", line.Moves));
        });
        Assert.DoesNotContain(search.Lines, line => line.Won && !line.Moves.Contains("Play Hot Swap"));

        // Without Hot Swap the best is a tie, never more: the obvious lines come exactly level or one short.
        var withoutSwap = search.Lines.Where(line => !line.Moves.Contains("Play Hot Swap")).ToList();
        Assert.Equal(0, withoutSwap.Max(line => line.LearnerPowerLevel - line.SparringPowerLevel));

        // No luck: no line, won or lost, flips a coin. And a try that did not win leaves the lesson waiting for a new start.
        Assert.DoesNotContain(search.Lines, line => line.CoinFlipped);
        Assert.All(search.Lines, line => Assert.Equal(!line.Won, line.Stuck));
    }

    [Fact]
    public void ASampleOfTheSearchedLinesEndsTheSameWhenPlayedFromTheStartOfTheMatch()
    {
        // The search restores snapshots; the lesson screen plays from the start. Both must agree.
        var search = Search.Value;
        var replay = VCardPuzzleSearch.For(VCardPuzzleLesson.Lesson, fresh: true);
        var sample = search.Lines.Where((line, index) => index % 97 == 0).Concat(search.Lines.Where(line => line.Won).Take(5)).ToList();
        foreach (var line in sample)
        {
            var (run, moves) = replay.Replay(line.Path);
            Assert.Equal(line.Moves, moves);
            Assert.Equal(line.Won, VCardPuzzleSearch.Won(run));
        }
    }

    [Fact]
    public void TheDocumentedSolutionWinsTheLessonAndEachPlayMovesThePowerLevelAsTheReportSays()
    {
        var run = new VCardLessonRun(VCardPuzzleLesson.Lesson);
        var levels = new List<(int, int)>();
        run.PlayThrough(solve: solving => Solve(solving, levels));

        // Arielle onto the Backstage (Trickywi still fights), Hot Swap (+1 on Arielle, and Electric over Water now), Electrobytes, Arielle's PL9.
        Assert.Equal([(8, 11), (10, 10), (11, 10), (12, 10)], levels);
        Assert.True(run.Session.IsComplete);
        Assert.Equal(MatchOutcome.PlayerAWin, run.Engine.Outcome);
        Assert.Equal(1, run.TurnsEnded);
    }

    public static IEnumerable<object[]> NaiveLines() =>
    [
        ["mascot-and-evolve", 10, 11],
        ["mascot-evolve-ally", 11, 11],
        ["everything-but-hot-swap", 11, 11],
        ["hot-swap-plus-one-on-trickywi", 10, 10],
    ];

    [Theory]
    [MemberData(nameof(NaiveLines))]
    public void AnObviousLineLosesOrTiesAndTheLessonOffersANewStart(string line, int learner, int sparring)
    {
        var run = VCardPuzzleSearch.Begin(VCardPuzzleLesson.Lesson);
        switch (line)
        {
            case "mascot-and-evolve":
                Play(run, VCardPuzzleLesson.Rancid);
                Play(run, VCardPuzzleLesson.TrickywiEvolved);
                break;
            case "mascot-evolve-ally":
                Play(run, VCardPuzzleLesson.Rancid);
                Play(run, VCardPuzzleLesson.TrickywiEvolved);
                Play(run, VCardPuzzleLesson.CriticalCondition);
                break;
            case "everything-but-hot-swap":
                Play(run, VCardPuzzleLesson.Arielle, play => play.Targets.Count == 0);
                Play(run, VCardPuzzleLesson.ArielleEvolved);
                Play(run, VCardPuzzleLesson.Rancid);
                Play(run, VCardPuzzleLesson.TrickywiEvolved);
                Play(run, VCardPuzzleLesson.CriticalCondition);
                break;
            case "hot-swap-plus-one-on-trickywi":
                Play(run, VCardPuzzleLesson.Arielle, play => play.Targets.Count == 0);
                Play(run, VCardPuzzleLesson.HotSwap, answer: "Pirate Trickywi");
                Play(run, VCardPuzzleLesson.Electrobytes);
                break;
        }

        Assert.Equal((learner, sparring), Levels(run));
        EndTurn(run);
        Assert.False(VCardPuzzleSearch.Won(run));
        Assert.True(run.Session.IsStuck(run.Engine.Outcome, run.Engine.Outcome == MatchOutcome.PlayerAWin), line);
    }
}
