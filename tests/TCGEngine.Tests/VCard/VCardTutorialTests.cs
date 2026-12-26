// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The tutorial's content: coherent as data, and - the point of the file - playable to its last step the way
/// the lesson plays it: the learner follows each step on the stacked lesson deck, the sparring side is the real
/// <see cref="VCardBot"/>.
/// </summary>
/// <remarks>
/// <b>Why "playable to the last step" is the test that matters.</b> A tutorial whose step four cannot happen under the
/// rules this build actually implements does not fail loudly: it waits for an event that never arrives and hangs, and
/// nobody notices until a player does. The playing itself is <see cref="VCardLessonRun"/>, the lesson screen's loop
/// without the screen.
/// </remarks>
public sealed class VCardTutorialTests
{
    private static VCardCatalog Catalogue { get; } = VCardCatalog.Load();

    private static MatchEngine CreateLesson()
    {
        var config = VCardTutorial.CreateMatchConfig("Learner", "Sparring");
        var rules = new VCardRules(Catalogue, VCardTutorial.Decks);
        return new MatchEngine(config, rules, VCardTutorial.Decks, seed: VCardTutorial.Seed);
    }

    private static List<CardInstanceId> Hand(MatchState state, PlayerId player) =>
        state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Order.ToList();

    private static VCardCard Card(MatchState state, CardInstanceId id) =>
        Catalogue.Require(state.Cards.GetDefinition(id).Id);

    // ------------------------------------------------------------------ the script as data

    [Fact]
    public void TheScriptIsCoherent()
    {
        Assert.Null(VCardTutorial.Validate());
        Assert.Equal(11, VCardTutorial.Steps.Count);

        // Ids are unique and the order is the order a beginner needs, so the first step is the goal and
        // the last is the closing one.
        Assert.Equal(VCardTutorial.Steps.Count, VCardTutorial.Steps.Select(step => step.Id).Distinct().Count());
        Assert.Equal("goal", VCardTutorial.Steps[0].Id);
        Assert.Equal("point", VCardTutorial.Steps[^1].Id);
    }

    [Fact]
    public void EveryAnchorTheScriptNamesIsOneTheBoardMustOffer()
    {
        foreach (var step in VCardTutorial.Steps)
        {
            foreach (var anchor in step.Anchors)
                Assert.Contains(anchor, VCardTutorial.RequiredAnchors);
        }

        // And the other direction: an anchor nobody points at is dead weight in the contract, which is a
        // board feature built for nothing.
        var used = VCardLessons.All.SelectMany(lesson => lesson.Steps).SelectMany(step => step.Anchors).ToHashSet(StringComparer.Ordinal);
        Assert.Empty(VCardTutorial.RequiredAnchors.Except(used));
    }

    [RulebookFact]
    public void EveryCitedParagraphExistsInTheArchivedRulebook()
    {
        var rules = FindRulebook();
        Assert.True(rules is not null, "The archived rulebook was not found next to the repository root.");

        var text = File.ReadAllText(rules!);

        foreach (var step in VCardTutorial.Steps)
        {
            // A citation that is not in the book is a sentence the tutorial would teach and the rulebook
            // would not support. Checked as "paragraph:" so 4.1.2.5 cannot be satisfied by 4.1.2.50.
            Assert.Contains($"{step.Rule}:", text);
        }
    }

    [Fact]
    public void OnlyActStepsWaitForAnActionAndEveryOneSaysWhich()
    {
        foreach (var step in VCardTutorial.Steps)
        {
            if (step.Kind == VCardTutorialKind.Act)
                Assert.False(string.IsNullOrWhiteSpace(step.ExpectsAction), $"{step.Id} waits for nothing.");
            else
                Assert.Null(step.ExpectsAction);
        }
    }

    // ------------------------------------------------------------------ the lesson's decks

    [Fact]
    public void TheLessonDecksAreLegalAndTheOpeningHandIsTheLesson()
    {
        Assert.Null(VCardDeckValidator.Validate(VCardTutorial.Format, VCardTutorial.LearnerDeck.Select(Catalogue.Require).ToList()));
        Assert.Null(VCardDeckValidator.Validate(VCardTutorial.Format, VCardTutorial.SparringDeck.Select(Catalogue.Require).ToList()));

        // One PL8 VTuber each, so the Board Setup places it without a question (6.1.1.5a). The sparring partner goes first:
        // their VTuber is face up, the learner's still lies face down until the learner's own first turn (6.1.1.6).
        var engine = CreateLesson();
        var state = engine.State;
        PlayerId learner = state.Players[0].Id, sparring = state.Players[1].Id;
        Assert.Empty(state.PendingDecisions);
        Assert.Equal(sparring, state.ActivePlayer);
        CardInstance Active(PlayerId seat) => state.Cards.Get(state.Zone(VCardRules.ActiveSpot(seat)).Order.Single());
        Assert.Equal(("vcard:aw-125", false), (Active(sparring).DefinitionId, Active(sparring).IsFaceDown));
        Assert.Equal(("vcard:rs-001", true), (Active(learner).DefinitionId, Active(learner).IsFaceDown));

        // Every card a step names is in the opening hand, of the kind and level the step waits for.
        var hand = Hand(state, learner).Select(id => Card(state, id)).ToList();
        foreach (var step in VCardTutorial.Steps.Where(step => step.CardId is not null))
        {
            var named = Assert.Single(hand, card => card.Id == step.CardId);
            Assert.Equal(step.ExpectsAction!.Split(':')[1], named.Kind.ToString());
            Assert.True(step.MinimumPowerLevel is null || named.PowerLevel >= step.MinimumPowerLevel, step.Id);
        }

        // The Mascot is of Monarch's element but not her own: exactly the +1 the step explains (4.1.2.5).
        var (monarch, mascot) = (Catalogue.Require("vcard:rs-001"), Assert.Single(hand, card => card.Kind == VCardCardKind.Mascot));
        Assert.Equal(monarch.Element, mascot.Element);
        Assert.NotEqual(monarch.PersonalityId, mascot.PersonalityId);
    }

    // ------------------------------------------------------------------ the proof

    [Fact]
    public void EveryCardTheLearnerPlaysChangesWhoWouldWinAndTheCombatFollowsTheOneTurn()
    {
        var run = new VCardLessonRun(VCardLessons.First);
        PlayerId me = run.Learner, them = run.Opponent;
        var score = new Dictionary<string, (int Me, int Them)>();
        run.PlayThrough(
            before: step =>
            {
                // The sparring partner evolves while its step is shown, not before, and Monarch waits for the learner's click.
                if (step.Id is "goal" or "rival") Assert.Equal(8, run.PowerLevel(them).Total);
                if (step.Id == "curtain") Assert.True(run.State.Cards.Get(run.State.Zone(VCardRules.ActiveSpot(me)).Order.Single()).IsFaceDown);
            },
            after: step => score[step.Id] = run.Engine.Outcome is null ? (run.PowerLevel(me).Total, run.PowerLevel(them).Total) : default);

        Assert.Equal(9, score["rival"].Them);
        Assert.Equal((8, 9), score["read-power-level"]);
        Assert.Equal((9, 9), score["play-mascot"]);
        Assert.Equal((10, 9), score["evolve"]);
        Assert.Equal((10, 9), score["world"]);

        // One turn each, and the learner ended a turn once: nobody waits for a combat.
        Assert.Equal(1, run.TurnsEnded);
        Assert.Equal(2, run.State.TurnNumber - 1);
        Assert.Equal(MatchOutcome.PlayerAWin, run.Engine.Outcome);
        Assert.Equal(0, run.Questions);
    }

    [Fact]
    public void OnlyAStackedLessonMayBeginInALaterTurnOfTheRound()
    {
        int Taken(Dictionary<string, string> options)
        {
            var config = VCardTutorial.CreateMatchConfig("Learner", "Sparring") with { Options = options };
            var engine = new MatchEngine(config, new VCardRules(Catalogue, VCardTutorial.Decks), VCardTutorial.Decks, seed: 1);
            return engine.State.Players.Select(player => player.Resources["vcard:turns-taken"]).Distinct().Single();
        }

        var lesson = new Dictionary<string, string> { ["format"] = "vcard-quick", [VCardRules.StackedLibraryKey] = "true", [VCardRules.OpeningTurnKey] = "6" };
        Assert.Equal(5, Taken(lesson));
        // Without the lesson's stacked libraries, and with a turn the round does not have, the round begins at its beginning.
        Assert.Equal(0, Taken(new(lesson) { [VCardRules.StackedLibraryKey] = "false" }));
        Assert.Equal(0, Taken(new(lesson) { [VCardRules.OpeningTurnKey] = "7" }));
        Assert.Equal(0, Taken(new(lesson) { [VCardRules.OpeningTurnKey] = "x" }));
    }

    /// <summary>The archived rulebook, found by walking up from the test binaries to the repo root.</summary>
    private static string? FindRulebook()
    {
        const string relative = "docs/research/vcard/rules/VCard-Game-Rules-2026-01-15.txt";

        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, relative);
            if (File.Exists(candidate))
                return candidate;

            directory = directory.Parent;
        }

        return null;
    }
}
