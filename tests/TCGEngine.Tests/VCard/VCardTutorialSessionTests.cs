// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The tutorial's state machine and its words: what advances a step, what does not, and whether a player
/// can actually read it.
/// </summary>
/// <remarks>
/// <para>
/// <b>The test that matters is the one with the wrong anchor.</b> Two steps expect <c>PlayCardAction:Vt</c>
/// - one onto the Backstage, one (the evolution) into the Active Spot. A matcher comparing only the action would
/// jump to the later step on the first play, so the runner also demands the step's anchor be occupied. Both halves
/// are measured here: the right anchor advances, the wrong one does not.
/// </para>
/// <para>
/// <b>Anchors are resolved, not hard-coded.</b> The earlier version pinned <c>Score.P0</c> while nothing
/// bound the learner to seat 0, so a learner seated second would have been pointed at their opponent and no
/// test would have noticed. <see cref="VCardTutorial.Resolve"/> is now the only place the seat enters, and
/// it is tested with the learner in both seats.
/// </para>
/// </remarks>
public sealed class VCardTutorialSessionTests
{
    private static readonly PlayerId Seat0 = new(0);
    private static readonly PlayerId Seat1 = new(1);

    private static VCardTutorialSession Session(PlayerId learner = default, PlayerId opponent = default) =>
        new(learner == default ? Seat0 : learner, opponent == default ? Seat1 : opponent);

    /// <summary>The card kind an <c>Type:CardKind</c> expectation names.</summary>
    private static VCardCardKind KindFrom(string expects) =>
        Enum.Parse<VCardCardKind>(expects.Split(':')[1]);

    // ------------------------------------------------------------------ anchors

    [Fact]
    public void AnAnchorResolvesAgainstTheSeatItBelongsTo()
    {
        Assert.Equal("Score.P0", VCardTutorial.Resolve("Score.Me", Seat0, Seat1));
        Assert.Equal("Score.P1", VCardTutorial.Resolve("Score.Me", Seat1, Seat0));
        Assert.Equal("Score.P1", VCardTutorial.Resolve("Score.Opponent", Seat0, Seat1));

        // The nested form, which a naive Replace would turn into "Backstage.P0.0" only by luck.
        Assert.Equal("Backstage.P1.0", VCardTutorial.Resolve("Backstage.Me.0", Seat1, Seat0));

        // A shared anchor names no seat and must survive untouched (3.3.0.1).
        Assert.Equal("WorldSpot", VCardTutorial.Resolve("WorldSpot", Seat1, Seat0));
    }

    [Fact]
    public void ASeatOneLearnerIsPointedAtTheirOwnBoardAndNotTheirOpponents()
    {
        // The defect this covers: hard-coded P0 meant a learner in seat 1 was shown the opponent's score.
        var session = Session(learner: Seat1, opponent: Seat0);

        session.Advance(); // "goal" -> "rival"
        Assert.Equal("goal", VCardTutorial.Steps[0].Id);

        Assert.Contains("Score.P1", VCardTutorial.Steps[0].Anchors
            .Select(anchor => VCardTutorial.Resolve(anchor, session.Learner, session.Opponent)));
        Assert.DoesNotContain("Score.P0", VCardTutorial.Steps[0].Anchors
            .Select(anchor => VCardTutorial.Resolve(anchor, session.Learner, session.Opponent)));
    }

    // ------------------------------------------------------------------ progress

    [Fact]
    public void TheSessionStartsAtTheFirstStepAndEndsAfterTheLast()
    {
        var session = Session();

        Assert.Equal(0, session.Index);
        Assert.Equal("goal", session.Current!.Id);
        Assert.False(session.IsComplete);
        Assert.Equal(VCardTutorial.Steps.Count, session.Remaining);

        for (var step = 0; step < VCardTutorial.Steps.Count; step++)
        {
            var current = session.Current!;

            // Each Act step expects its own card kind: passing "Vt" everywhere made the Mascot step
            // uncompletable, which is exactly what the first run of this test reported.
            var done = current.Kind == VCardTutorialKind.Act && current.ExpectsAction == "PassPriorityAction:Main"
                ? session.Observe(new PassPriorityAction { Player = Seat0 }, VCardCardKind.Vt, null, _ => true)
                : current.Kind == VCardTutorialKind.Act
                ? session.Observe(
                    new PlayCardAction { Card = new CardInstanceId(1), Player = Seat0 },
                    KindFrom(current.ExpectsAction!),
                    current.MinimumPowerLevel ?? 8,
                    _ => true)
                : session.Advance();

            Assert.True(done, $"Step {step} ({current.Id}) could not be completed.");
        }

        Assert.True(session.IsComplete);
        Assert.Null(session.Current);
        Assert.Equal(0, session.Remaining);
    }

    [Fact]
    public void AnActStepIgnoresAnActionThatDoesNotMatch()
    {
        var session = Session();

        session.Restore(VCardTutorial.Steps.ToList().FindIndex(step => step.Id == "play-mascot"));
        Assert.Equal("play-mascot", session.Current!.Id);

        // A VTuber is not what this step asks for.
        var advanced = session.Observe(
            new PlayCardAction { Card = new CardInstanceId(1), Player = Seat0 },
            VCardCardKind.Vt,
            _ => true);

        Assert.False(advanced);
        Assert.Equal("play-mascot", session.Current!.Id);
    }

    [Fact]
    public void AnActStepNeedsTheEffectAndNotOnlyTheAction()
    {
        var session = Session();

        session.Restore(VCardTutorial.Steps.ToList().FindIndex(step => step.Id == "play-mascot"));
        Assert.Equal("play-mascot", session.Current!.Id);

        var play = new PlayCardAction { Card = new CardInstanceId(1), Player = Seat0 };

        // The right action, but the board says the Mascot Spot is still empty: the play was refused or
        // went elsewhere, so the step must not count.
        Assert.False(session.Observe(play, VCardCardKind.Mascot, anchor => false));
        Assert.Equal("play-mascot", session.Current!.Id);

        Assert.True(session.Observe(play, VCardCardKind.Mascot, anchor => anchor == "MascotSpot.P0"));
        Assert.Equal("evolve", session.Current!.Id);
    }

    [Fact]
    public void TwoStepsExpectingTheSameActionAreToldApartByTheirAnchor()
    {
        // This is the defect the condition exists for: a play into the Active Spot and one onto the Backstage are both
        // PlayCardAction:Vt, so only the occupied anchor says which one just happened.
        var active = VCardTutorial.Steps.Single(step => step.Id == "evolve") with { CardId = null };
        var backstage = VCardLessons.Effects.Steps.Single(step => step.Id == "backstage") with { CardId = null };
        Assert.Equal(active.ExpectsAction, backstage.ExpectsAction);
        var play = new PlayCardAction { Card = new CardInstanceId(1), Player = Seat0 };
        bool Done(VCardTutorialStep step, string occupied) =>
            new VCardTutorialSession(Seat0, Seat1, [step]).Observe(play, VCardCardKind.Vt, 9, anchor => anchor == occupied);

        Assert.False(Done(active, "Backstage.P0.0"));
        Assert.False(Done(backstage, "ActiveSpot.P0"));
        Assert.True(Done(active, "ActiveSpot.P0"));
        Assert.True(Done(backstage, "Backstage.P0.0"));
    }

    [Fact]
    public void AReadStepCannotBeAdvancedByAPlayedCard()
    {
        var session = Session(); // "goal", a Read step
        Assert.Equal(VCardTutorialKind.Read, session.Current!.Kind);

        var advanced = session.Observe(
            new PlayCardAction { Card = new CardInstanceId(1), Player = Seat0 },
            VCardCardKind.Vt,
            _ => true);

        Assert.False(advanced);
        Assert.Equal(0, session.Index);
    }

    // ------------------------------------------------------------------ pace

    [Fact]
    public void AnEventStepEndsOnlyOnWhatItWaitsForAndAPageHoldsTheSparringPartner()
    {
        var steps = new[] { "goal", "rival", "curtain", "entrance", "combat" }.Select(id => VCardTutorial.Steps.Single(step => step.Id == id)).ToArray();
        var session = new VCardTutorialSession(Seat0, Seat1, steps);
        Assert.True(session.HoldsSparring);
        Assert.False(session.ObserveCombat(learnerScored: true)); // a page is turned by its reader only
        session.Advance();

        Assert.Equal("rival", session.Current!.Id);
        Assert.False(session.HoldsSparring);
        Assert.False(session.ObserveCombat(learnerScored: true));
        Assert.Equal("rival", session.Current!.Id);

        session.Restore(4);
        Assert.True(session.ObserveCombat(learnerScored: false));
        Assert.True(session.IsComplete);
    }

    [Fact]
    public void AStepMayNotPromiseWhatItsKindNeverShows()
    {
        var goal = VCardTutorial.Steps[0];
        Assert.Contains("Next button", VCardTutorial.Validate([VCardTutorial.Steps[1] with { NextId = "vcard.tutorial.x" }]));
        Assert.Contains("hints", VCardTutorial.Validate([goal with { HintIds = ["vcard.tutorial.x"] }]));
        Assert.Contains("hints", VCardTutorial.Validate([goal with { Kind = VCardTutorialKind.Solve }]));
        Assert.Contains("waits for", VCardTutorial.Validate([goal with { Until = VCardTutorialUntil.LearnerTurn }]));
    }

    // ------------------------------------------------------------------ comfort

    [Fact]
    public void SkipEndsTheTutorialAndBackStepsOneWithoutGoingBelowTheStart()
    {
        var session = Session();

        Assert.False(session.Back());
        Assert.Equal(0, session.Index);

        session.Advance();
        session.Advance();
        Assert.Equal(2, session.Index);

        Assert.True(session.Back());
        Assert.Equal(1, session.Index);

        session.Skip();
        Assert.True(session.IsComplete);
        Assert.Equal(VCardTutorial.Steps.Count, session.Index);

        // Back from the end returns to the last real step, so a skipped tutorial can be resumed.
        Assert.True(session.Back());
        Assert.False(session.IsComplete);
    }

    [Fact]
    public void AResumedSessionContinuesWhereItStopped()
    {
        var session = Session();
        session.Restore(5);

        Assert.Equal("play-mascot", session.Current!.Id);

        // Out of range is refused rather than clamped: a saved index from another script version is a
        // bug, and silently landing on a different step would teach the wrong thing.
        Assert.Throws<ArgumentOutOfRangeException>(() => session.Restore(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.Restore(VCardTutorial.Steps.Count + 1));

        session.Restore(VCardTutorial.Steps.Count);
        Assert.True(session.IsComplete);
    }

    [Fact]
    public void AMatchThatEndsUnderTheTutorialIsReportedAsStuck()
    {
        var session = Session();

        // The sparring side can win; then no further step can ever complete.
        Assert.False(session.IsStuck(null));
        Assert.True(session.IsStuck(MatchOutcome.PlayerBWin));
        Assert.True(session.IsStuck(MatchOutcome.PlayerBWin, learnerWon: false));

        session.Skip();
        Assert.False(session.IsStuck(MatchOutcome.PlayerBWin));
    }

    [Fact]
    public void AWonMatchIsNotStuckWhileOnlyTheClosingPagesRemain()
    {
        // In the short format the winning combat ends the match; the lesson still has its point and closing
        // pages to show. Those are Read steps, so a won match leaves them readable - but a won match with an
        // Act step still open (the learner skipped ahead in play) has nothing true left to teach.
        var session = Session();
        var point = VCardTutorial.Steps.ToList().FindIndex(step => step.Id == "point");
        session.Restore(point);
        Assert.False(session.IsStuck(MatchOutcome.PlayerAWin, learnerWon: true));
        Assert.True(session.IsStuck(MatchOutcome.PlayerBWin, learnerWon: false));

        session.Restore(VCardTutorial.Steps.ToList().FindIndex(step => step.Id == "world"));
        Assert.True(session.IsStuck(MatchOutcome.PlayerAWin, learnerWon: true));
    }

    [Fact]
    public void TheEvolutionStepNeedsAHigherLevelThanThePlacedVTuber()
    {
        // A PL8 VTuber played and an evolution both end with a card in the Active Spot; the level tells them apart.
        var session = Session();
        session.Restore(VCardTutorial.Steps.ToList().FindIndex(step => step.Id == "evolve"));
        var play = new PlayCardAction { Card = new CardInstanceId(1), Player = Seat0 };

        Assert.False(session.Observe(play, VCardCardKind.Vt, 8, anchor => anchor == "ActiveSpot.P0"));
        Assert.False(session.Observe(play, VCardCardKind.Vt, anchor => anchor == "ActiveSpot.P0"));
        Assert.Equal("evolve", session.Current!.Id);

        Assert.True(session.Observe(play, VCardCardKind.Vt, 9, anchor => anchor == "ActiveSpot.P0"));
        Assert.Equal("world", session.Current!.Id);
    }

    // ------------------------------------------------------------------ the words

    [Fact]
    public void EveryIdTheScriptNamesResolvesInEveryShippedLanguage()
    {
        var ids = VCardLessons.All.SelectMany(lesson => lesson.TextIds()).ToList();
        Assert.Equal(VCardLessons.All.Sum(lesson => lesson.Steps.Sum(step => 2 + (step.NextId is null ? 0 : 1) + (step.HintIds?.Count ?? 0) + 2 * step.Asks.Count)), ids.Count);
        Assert.Equal(["en", "de", "es", "ja", "zh_CN"], VCardTutorialText.Locales);

        foreach (var locale in VCardTutorialText.Locales)
        {
            var catalogue = VCardTutorialText.Catalogue(locale);

            foreach (var id in ids)
            {
                var text = VCardTutorialText.Text(id, locale);

                // An id that resolves nowhere is a step a player cannot read, which is the difference
                // between "the tutorial is accepted" and "the tutorial is usable".
                Assert.False(string.IsNullOrWhiteSpace(text), $"{locale}: '{id}' has no text.");
            }

            // And the other direction: text nobody shows is dead weight a translator keeps paying for.
            Assert.Empty(catalogue.Keys.Except(ids));
        }
    }

    [Fact]
    public void NoBodyCarriesAParagraphNumberInItsSentencesAndEveryStepShowsItAsAFootnote()
    {
        // The paragraph is the step's footnote ("Rule 7.3.0.2", printed by the client), never part of a sentence.
        var number = new System.Text.RegularExpressions.Regex(@"\b\d+\.\d+\.\d+");
        foreach (var locale in VCardTutorialText.Locales)
        foreach (var step in VCardLessons.All.SelectMany(lesson => lesson.Steps))
        {
            Assert.DoesNotMatch(number, VCardTutorialText.Text(step.BodyId, locale)!);
            Assert.DoesNotMatch(number, VCardTutorialText.Text(step.TitleId, locale)!);
            Assert.Matches(@"^\d+(\.\d+)+[a-z]?$", step.Rule);
        }
    }

    [Fact]
    public void EveryBodyIsShortAndFriendly()
    {
        // At most three sentences and about 45 words (a few more where a card name is long); the CJK languages by characters.
        foreach (var locale in VCardTutorialText.Locales)
        foreach (var id in VCardLessons.All.SelectMany(lesson => lesson.Steps).SelectMany(step => step.Asks.Select(ask => ask.BodyId).Prepend(step.BodyId)))
        {
            var body = VCardTutorialText.Text(id, locale)!;
            var sentences = System.Text.RegularExpressions.Regex.Split(body.Trim(), @"(?<=[.!?。！？])\s*")
                .Count(part => part.Trim().Length > 0);
            Assert.True(sentences <= 3, $"{locale} {id}: {sentences} sentences");
            if (locale is "ja" or "zh_CN")
                Assert.True(body.Length <= 150, $"{locale} {id}: {body.Length} characters");
            else
                Assert.True(body.Split(' ').Length <= 60, $"{locale} {id}: {body.Split(' ').Length} words");
        }
    }

    [Fact]
    public void AnUnknownIdOrLanguageResolvesToNullInsteadOfAnEmptyString()
    {
        Assert.Null(VCardTutorialText.Text("vcard.tutorial.no-such-step.title"));
        Assert.Null(VCardTutorialText.Text("vcard.tutorial.goal.title", "fr"));
        Assert.Throws<KeyNotFoundException>(() => VCardTutorialText.Catalogue("fr"));
    }
}
