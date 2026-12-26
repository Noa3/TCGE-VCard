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
/// <para>
/// <b>Why "playable to the last step" is the test that matters.</b> A tutorial whose step four cannot
/// happen under the rules this build actually implements does not fail loudly: it waits for an event
/// that never arrives and hangs, and nobody notices until a player does. Every other assertion here is
/// cheap bookkeeping; this one is the reason the file exists.
/// </para>
/// <para>
/// <b>Why the lesson has its own, stacked decks.</b> The shipped starter decks are both mono-element PL8 and
/// tie forever under 7.3.1.8a, and a shuffled deck may simply not hold the card a step asks for. The lesson
/// deals <see cref="VCardTutorial.LearnerDeck"/> in list order, so the opening hand is the lesson; the sparring
/// deck has no Mascot and no evolution, so a learner who did the steps wins the round's combat.
/// </para>
/// <para>
/// <b>Quick format, because 2.1.0.1 makes the target the format's decision.</b> One won combat ends the
/// match, so the tutorial does not ask a beginner to sit through three rounds of the same thing.
/// </para>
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

    /// <summary>The concrete board lookup the lesson screen gives the session: is a resolved anchor occupied?</summary>
    private static bool Occupied(MatchState state, string anchor) => anchor switch
    {
        _ when anchor.StartsWith("ActiveSpot.P", StringComparison.Ordinal) =>
            state.Zone(VCardRules.ActiveSpot(new PlayerId(int.Parse(anchor["ActiveSpot.P".Length..])))).Count > 0,
        _ when anchor.StartsWith("MascotSpot.P", StringComparison.Ordinal) =>
            state.Zone(VCardRules.MascotSpot(new PlayerId(int.Parse(anchor["MascotSpot.P".Length..])))).Count > 0,
        _ when anchor.StartsWith("Backstage.P", StringComparison.Ordinal) =>
            state.Zone(VCardRules.BackstageSlot(new PlayerId(int.Parse(anchor.Split('.')[1][1..])), int.Parse(anchor.Split('.')[2]))).Count > 0,
        "WorldSpot" => state.Zone(VCardRules.WorldSpot).Count > 0,
        _ => false,
    };

    // ------------------------------------------------------------------ the script as data

    [Fact]
    public void TheScriptIsCoherent()
    {
        Assert.Null(VCardTutorial.Validate());
        Assert.Equal(14, VCardTutorial.Steps.Count);

        // Ids are unique and the order is the order a beginner needs, so the first step is the goal and
        // the last is the closing one.
        Assert.Equal(VCardTutorial.Steps.Count, VCardTutorial.Steps.Select(step => step.Id).Distinct().Count());
        Assert.Equal("goal", VCardTutorial.Steps[0].Id);
        Assert.Equal("done", VCardTutorial.Steps[^1].Id);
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
        var used = VCardTutorial.Steps.SelectMany(step => step.Anchors).ToHashSet(StringComparer.Ordinal);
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

        // Stacked: the first seven entries are the opening hand (6.1.1.4a) - one PL8 Monarch, the PL9 that evolves from
        // it, a Water Mascot that is not Monarch's own (exactly +1, 4.1.2.5, and no pairing the step does not mention)
        // and a World. Rules version 10: the learner goes first (agreed, 6.1.1.2), and the Board Setup put the one PL8
        // VTuber face down in the Active Spot without a question (6.1.1.5a); the Reveal Phase of the learner's first
        // turn turned it face up (6.1.1.6b). The second Monarch is the first draw, for the Backstage step.
        var engine = CreateLesson();
        var learner = engine.State.Players[0].Id;
        var monarch = Catalogue.Require("vcard:rs-001");
        Assert.Single(VCardTutorial.LearnerDeck.Take(7), id => Catalogue.Require(id) is { Kind: VCardCardKind.Vt, PowerLevel: 8 });
        Assert.Equal(monarch.Id, VCardTutorial.LearnerDeck[0]);
        Assert.Equal(monarch.Id, VCardTutorial.LearnerDeck[7]);

        // The sparring partner's Board Setup asks the sparring partner (the lesson screen lets its bot answer, while
        // it holds priority); the learner is asked nothing.
        var sparring = new VCardBot(seed: 11);
        for (var guard = 0; guard < 10 && engine.State.PendingDecisions.Count > 0; guard++)
        {
            var asked = engine.State.PendingDecisions[0];
            Assert.NotEqual(learner, asked.Player);
            Assert.Equal(asked.Player, engine.State.PriorityPlayer);
            Assert.True(engine.Submit(sparring.DecideAction(engine.ViewFor(asked.Player))!).Accepted);
        }

        Assert.Empty(engine.State.PendingDecisions);
        Assert.Equal(VCardRules.PhaseReveal, engine.State.Phase);
        var active = engine.State.Cards.Get(engine.State.Zone(VCardRules.ActiveSpot(learner)).Order.Single());
        Assert.Equal(monarch.Id, active.DefinitionId);
        Assert.False(active.IsFaceDown);

        var hand = Hand(engine.State, learner).Select(id => Card(engine.State, id)).ToList();
        Assert.Equal(VCardTutorial.LearnerDeck.Skip(1).Take(6).Order(), hand.Select(card => card.Id).Order());
        Assert.Contains(hand, card => card.EvolvesFrom == monarch.Id);
        var mascot = Assert.Single(hand, card => card.Kind == VCardCardKind.Mascot);
        Assert.Equal(monarch.Element, mascot.Element);
        Assert.NotEqual(monarch.PersonalityId, mascot.PersonalityId);
        Assert.Contains(hand, card => card.Kind == VCardCardKind.World);

        // Every Act step names a card of the kind and level it waits for, and that card is in the opening hand or
        // the first draw (the second Monarch).
        foreach (var step in VCardTutorial.Steps.Where(step => step.Kind == VCardTutorialKind.Act && step.ExpectsAction!.StartsWith("PlayCardAction", StringComparison.Ordinal)))
        {
            var named = Catalogue.Require(step.CardId ?? throw new Xunit.Sdk.XunitException($"{step.Id} names no card."));
            Assert.Equal(step.ExpectsAction!.Split(':')[1], named.Kind.ToString());
            Assert.True(step.MinimumPowerLevel is null ? named.PowerLevel is null or 8 : named.PowerLevel >= step.MinimumPowerLevel, step.Id);
            Assert.Contains(named.Id, VCardTutorial.LearnerDeck.Take(8));
        }

        // The sparring side has nothing that could lift it above a plain PL8.
        Assert.DoesNotContain(VCardTutorial.SparringDeck.Select(Catalogue.Require),
            card => card.Kind == VCardCardKind.Mascot || card.PowerLevel is > 8);
        Assert.Equal(learner, engine.State.ActivePlayer);
    }

    // ------------------------------------------------------------------ the proof

    [Fact]
    public void TheLessonPlaysThroughToItsLastStepAndAwardsThePointItExplains()
    {
        var engine = CreateLesson();
        var state = engine.State;
        var learner = state.Players[0].Id;
        var opponent = state.Players[1].Id;
        var session = new VCardTutorialSession(learner, opponent);
        var sparring = new VCardBot(seed: 11);

        void Submit(GameAction action)
        {
            var result = engine.Submit(action);
            Assert.True(result.Accepted, result.Error);
        }

        // The lesson screen continues the learner's phases that offer nothing but "continue" by itself, and lets
        // the sparring bot play its turns; this is the same loop without the screen.
        void RunUntilLearnersMain()
        {
            for (var guard = 0; guard < 400 && engine.Outcome is null; guard++)
            {
                if (state.ActivePlayer == learner && state.Phase == VCardRules.PhaseMain && state.PendingDecisions.Count == 0)
                    return;

                // A question of the sparring side's own effects (Nanoless's Erupt) is answered the way the lesson screen
                // does it: the screen asks the sparring bot's DecideAction while the sparring side has priority, and the
                // answer is the bot's move. The lesson must not ask the learner anything, and nothing may wait for the
                // sparring side while the learner holds priority - the screen would stand still.
                if (state.PendingDecisions.Count > 0)
                {
                    var request = state.PendingDecisions[0];
                    Assert.True(request.Player == opponent, $"The lesson asked the learner: {request.Kind} '{request.Prompt}'");
                    Assert.True(state.PriorityPlayer == opponent, $"The sparring side was asked while the learner held priority: '{request.Prompt}'");
                    var answer = sparring.DecideAction(engine.ViewFor(opponent));
                    Assert.IsType<ApplyDecisionAction>(answer);
                    Submit(answer!);
                    continue;
                }

                var seat = state.PriorityPlayer;
                var view = engine.ViewFor(seat);
                var chosen = seat == opponent ? sparring.DecideAction(view) : null;
                Submit(chosen ?? view.LegalActions.First(offer => offer.Action is PassPriorityAction).Action);
            }
        }

        RunUntilLearnersMain();
        Assert.Equal(1, state.TurnNumber);

        // The first turn: every step up to the end of the turn, in order, each with the card the step names.
        while (session.Current is { } step && step.Id != "combat")
        {
            if (step.Kind != VCardTutorialKind.Act)
            {
                Assert.True(session.Advance(), step.Id);
                continue;
            }

            // The end of the turn is the step's own pass; the engine's first combat follows it.
            if (step.ExpectsAction == "PassPriorityAction:Main")
            {
                var pass = engine.ViewFor(learner).LegalActions.First(offer => offer.Action is PassPriorityAction && offer.Action.Player == learner).Action;
                Submit(pass);
                Assert.True(session.Observe(pass, VCardCardKind.Vt, null, anchor => Occupied(state, anchor)), step.Id);
                continue;
            }

            // What the lesson screen offers while the step is shown: the card the step's text names.
            var offers = engine.ViewFor(learner).LegalActions
                .Where(offer => offer.Action is PlayCardAction play && Card(state, play.Card).Id == step.CardId)
                .ToList();
            Assert.True(offers.Count > 0, $"Step '{step.Id}' was shown, but the learner is offered no {step.CardId} to play.");

            var played = (PlayCardAction)offers[0].Action;
            var printed = Card(state, played.Card);
            Submit(played);
            Assert.True(session.Observe(played, printed.Kind, printed.PowerLevel, anchor => Occupied(state, anchor)),
                $"Step '{step.Id}' did not complete after playing {printed.Name}.");
        }

        // The power the steps explained: PL9 Monarch, +1 for the Water Mascot (4.1.2.5), nothing else.
        var rules = (VCardRules)engine.Rules;
        Assert.Equal(10, rules.PowerLevelOf(state, learner).Total);
        Assert.Equal(1, rules.PowerLevelOf(state, learner).ValueOf("MascotElementBonus"));
        Assert.Equal(0, rules.PowerLevelOf(state, learner).ValueOf("MascotPairing"));
        Assert.Equal(1, state.TurnNumber);

        // "combat": the learner ends turns until the round's combat (7.1.0.1); the bot plays its turns.
        Assert.Equal("combat", session.Current!.Id);
        for (var turns = 0; turns < 20 && engine.Outcome is null; turns++)
        {
            Submit(engine.ViewFor(learner).LegalActions.First(offer => offer.Action is PassPriorityAction).Action);
            RunUntilLearnersMain();
        }

        Assert.Equal(MatchOutcome.PlayerAWin, engine.Outcome);
        Assert.Equal(1, rules.ScoreSystem.ScoreOf(state, learner));
        Assert.Equal(0, rules.ScoreSystem.ScoreOf(state, opponent));
        // Six turns each, then combat: turn 12 was the last one played (7.1.0.1).
        Assert.Equal(12, state.TurnNumber - 1);

        // The combat happened, the point fell: the remaining pages are readable and the lesson is not stuck.
        Assert.False(session.IsStuck(engine.Outcome, learnerWon: true));
        Assert.True(session.Advance()); // combat
        Assert.Equal("point", session.Current!.Id);
        Assert.True(session.Advance());
        Assert.True(session.Advance());
        Assert.True(session.IsComplete);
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
