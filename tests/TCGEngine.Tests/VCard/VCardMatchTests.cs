// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// A real match: setup through the engine, cards played, turns passed.
/// </summary>
/// <remarks>
/// <para>
/// <b>This is the first test that proves VCard is a game and not a data layer.</b> Everything before
/// it tested the catalogue, the format and the pool in isolation. Here a <see cref="MatchEngine"/>
/// deals from the shipped decks, the rules module puts a VTuber into the Active Spot, and four passes
/// walk the phases of rule 6.2.0.1 into the opponent's turn.
/// </para>
/// <para>
/// <b>Seeded, and the seed is a constant.</b> A shuffle that differs per run turns a failure into a
/// story about randomness; a fixed seed makes the same board every time, so a red test can be read.
/// </para>
/// </remarks>
public sealed class VCardMatchTests
{
    private const ulong Seed = 20_260_207UL;

    private static List<string> Expand(IReadOnlyList<(string Id, int Count)> list)
    {
        var cards = new List<string>();
        foreach (var (id, count) in list)
        {
            for (var copy = 0; copy < count; copy++)
                cards.Add(id);
        }
        return cards;
    }

    private static (MatchEngine Engine, VCardRules Rules) CreateMatch()
    {
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            [VCardStarterDecks.WaterId] = Expand(VCardStarterDecks.Water()),
            [VCardStarterDecks.FireId] = Expand(VCardStarterDecks.Fire()),
        };

        var config = new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = "Noa", DeckListId = VCardStarterDecks.WaterId },
                new PlayerConfig { DisplayName = "Guest", DeckListId = VCardStarterDecks.FireId },
            ],
            // A fixture of later rules: rules version 9's start (no Board Setup, seat 0 first), VCardRules.OpenStartKey.
            Options = new Dictionary<string, string>(StringComparer.Ordinal) { [VCardRules.OpenStartKey] = "true" },
            RulesVersion = VCardRules.Version,
        };

        var rules = new VCardRules(VCardCatalog.Load(), decks);
        return (new MatchEngine(config, rules, decks, seed: Seed), rules);
    }

    private static List<CardInstanceId> Hand(MatchState state, PlayerId player) =>
        state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Order.ToList();

    private static List<CardInstanceId> ActiveSpotCards(MatchState state, PlayerId player) =>
        state.Zone(VCardRules.ActiveSpot(player)).Order.ToList();

    /// <summary>The first card in this seat's hand whose catalogue kind matches.</summary>
    private static CardInstanceId FirstOfKind(MatchState state, PlayerId player, VCardCardKind kind, VCardCatalog catalogue) =>
        Hand(state, player)
            .First(id => catalogue.Require(state.Cards.GetDefinition(id).Id).Kind == kind);

    [Fact]
    public void SetupDealsSevenCardsToEachSeatAndLeavesTheRestInTheLibrary()
    {
        var (engine, _) = CreateMatch();
        var state = engine.State;

        foreach (var player in state.Players)
        {
            Assert.Equal(VCardFormat.Standard.StartingHandSize, Hand(state, player.Id).Count);
            Assert.Equal(
                VCardFormat.Standard.DeckSize - VCardFormat.Standard.StartingHandSize,
                state.Zone(ZoneId.Of(ZoneKind.Library, player.Id)).Count);
        }

        Assert.Equal(VCardRules.PhaseStartOfTurn, state.Phase);
    }

    /// <summary>Walks from the start of a turn into its Main Phase: Start of Turn, Draw, Main.</summary>
    private static void AdvanceToMain(MatchEngine engine)
    {
        for (var pass = 0; pass < 2; pass++)
        {
            var mover = engine.State.ActivePlayer;
            var result = VCardQuestions.Submit(engine, new PassPriorityAction { Player = mover });
            Assert.True(result.Accepted, result.Error);
        }

        Assert.Equal(VCardRules.PhaseMain, engine.State.Phase);
    }

    /// <summary>Hands priority to the seat that is to move, one phase step.</summary>
    private static void Pass(MatchEngine engine)
    {
        var mover = engine.State.ActivePlayer;
        var result = VCardQuestions.Submit(engine, new PassPriorityAction { Player = mover });
        Assert.True(result.Accepted, result.Error);
    }

    /// <summary>
    /// Passes until <paramref name="condition"/> holds, and fails with a readable message if it never does.
    /// </summary>
    /// <remarks>
    /// Passing is how a seat draws cards, so "wait until the right card arrives" is a move a player can
    /// actually make. It also survives the turn order changing after a won combat, which a fixed
    /// eight-pass round trip would not.
    /// </remarks>
    private static void PassUntil(MatchEngine engine, Func<bool> condition, string what, int maxPasses = 400)
    {
        for (var pass = 0; pass < maxPasses && !condition() && engine.Outcome is null; pass++)
            Pass(engine);

        Assert.True(condition(), $"Never reached: {what}.");
    }

    [Fact]
    public void VtubersFillTheActiveSpotAndThenTheBackstageSpotsLeftToRight()
    {
        var (engine, _) = CreateMatch();
        var catalogue = VCardCatalog.Load();
        var state = engine.State;
        var active = state.ActivePlayer;

        // A turn begins in its Start of Turn Phase (6.2.0.1), and cards may only be played in the
        // Main Phase - so the board is reached by playing the turn, not by starting in the middle of it.
        AdvanceToMain(engine);
        var handBefore = Hand(state, active).Count;

        var first = FirstOfKind(state, active, VCardCardKind.Vt, catalogue);
        var result = VCardQuestions.Submit(engine, new PlayCardAction { Card = first, Player = active });

        Assert.True(result.Accepted, result.Error);
        Assert.Single(ActiveSpotCards(state, active));
        Assert.Equal(handBefore - 1, Hand(state, active).Count);

        // Rule 3.1.2.1 allows one Active Spot, and 3.1.3.1 four Backstage Spots. A second VTuber is not
        // refused any more - it goes to the leftmost free Backstage spot (7.4.2.2), which is what this
        // test proved wrong in its previous form.
        var second = FirstOfKind(state, active, VCardCardKind.Vt, catalogue);
        var placed = VCardQuestions.Submit(engine, new PlayCardAction { Card = second, Player = active });

        Assert.True(placed.Accepted, placed.Error);
        Assert.Single(ActiveSpotCards(state, active));
        Assert.Single(state.Zone(VCardRules.BackstageSlot(active, 0)).Order);
        Assert.Empty(state.Zone(VCardRules.BackstageSlot(active, 1)).Order);
    }

    [Fact]
    public void ASixthVtuberIsRefusedBecauseTheActiveAndFourBackstageSpotsAreTaken()
    {
        var (engine, _) = CreateMatch();
        var catalogue = VCardCatalog.Load();
        var state = engine.State;
        var active = state.ActivePlayer;

        // Fill one Active spot and four Backstage spots, drawing as needed. The opponent is given a body
        // as well, so the round stays a complete tie (7.3.1.8a) and the match does not end before the
        // board is full - the same trap that broke the pairing fixture.
        var guard = 0;
        while (Placed(engine, active) < 1 + VCardRules.BackstageSlots && guard++ < 40)
        {
            PassUntil(engine, () => engine.State.ActivePlayer == active
                                    && engine.State.Phase == VCardRules.PhaseMain,
                "the first seat's Main Phase");

            var vt = Hand(state, active)
                .FirstOrDefault(card => catalogue.Require(state.Cards.GetDefinition(card).Id).Kind == VCardCardKind.Vt);

            if (!vt.IsValid)
            {
                Pass(engine);
                Pass(engine);
                continue;
            }

            var played = VCardQuestions.Submit(engine, new PlayCardAction { Card = vt, Player = active });
            Assert.True(played.Accepted, played.Error);

            // Hand the turn over so the next turn can be reached the ordinary way.
            if (state.Phase == VCardRules.PhaseMain)
            {
                Pass(engine);
                Pass(engine);
            }
        }

        Assert.Equal(1 + VCardRules.BackstageSlots, Placed(engine, active));

        // Wait for another VTuber to be drawn, then ask for a sixth spot: rule 3.1.3.1 plus 3.1.2.1.
        PassUntil(engine, () => engine.State.ActivePlayer == active
                                && engine.State.Phase == VCardRules.PhaseMain
                                && Hand(state, active).Any(card =>
                                    catalogue.Require(state.Cards.GetDefinition(card).Id).Kind == VCardCardKind.Vt),
            "a sixth VTuber in hand");

        var sixth = Hand(state, active)
            .First(card => catalogue.Require(state.Cards.GetDefinition(card).Id).Kind == VCardCardKind.Vt);

        var refused = VCardQuestions.Submit(engine, new PlayCardAction { Card = sixth, Player = active });

        Assert.False(refused.Accepted);
        Assert.Contains("3.1.3.1", refused.Error);
        Assert.Equal(1 + VCardRules.BackstageSlots, Placed(engine, active));
    }

    /// <summary>How many VTubers this seat has on its board: the Active spot plus every Backstage spot.</summary>
    private static int Placed(MatchEngine engine, PlayerId player)
    {
        var count = engine.State.Zone(VCardRules.ActiveSpot(player)).Count;

        for (var slot = 0; slot < VCardRules.BackstageSlots; slot++)
            count += engine.State.Zone(VCardRules.BackstageSlot(player, slot)).Count;

        return count;
    }

    [Fact]
    public void PassingWalksAllFourPhasesAndTheNextPlayerDrawsExactlyOneCard()
    {
        var (engine, _) = CreateMatch();
        var state = engine.State;

        var first = state.ActivePlayer;
        var opponent = state.Players.Select(p => p.Id).First(id => id != first);

        // Rule 6.2.0.1: the turn begins with its Start of Turn Phase.
        Assert.Equal(VCardRules.PhaseStartOfTurn, state.Phase);

        // Start of Turn -> Draw
        Assert.True(VCardQuestions.Submit(engine, new PassPriorityAction { Player = first }).Accepted);
        Assert.Equal(VCardRules.PhaseDraw, state.Phase);

        // Draw -> Main, and rule 6.2.1.2 gives exactly one card.
        var before = Hand(state, first).Count;
        Assert.True(VCardQuestions.Submit(engine, new PassPriorityAction { Player = first }).Accepted);
        Assert.Equal(VCardRules.PhaseMain, state.Phase);
        Assert.Equal(before + 1, Hand(state, first).Count);

        // Main -> Turn End
        Assert.True(VCardQuestions.Submit(engine, new PassPriorityAction { Player = first }).Accepted);
        Assert.Equal(VCardRules.PhaseTurnEnd, state.Phase);

        // Turn End -> the opponent's Start of Turn, and the turn number counts up.
        Assert.True(VCardQuestions.Submit(engine, new PassPriorityAction { Player = first }).Accepted);
        Assert.Equal(opponent, state.ActivePlayer);
        Assert.Equal(VCardRules.PhaseStartOfTurn, state.Phase);
        Assert.Equal(2, state.TurnNumber);
    }

    [Fact]
    public void AThirdSupportInOneMainPhaseIsRefusedByRuleSixTwoTwoTwoB()
    {
        var (engine, _) = CreateMatch();
        var catalogue = VCardCatalog.Load();
        var state = engine.State;
        var active = state.ActivePlayer;

        // Cards may only be played in the Main Phase (6.2.0.1), so the turn is played up to it first.
        AdvanceToMain(engine);

        // A VTuber must be in play for a Support to have a target.
        var vt = FirstOfKind(state, active, VCardCardKind.Vt, catalogue);
        Assert.True(VCardQuestions.Submit(engine, new PlayCardAction { Card = vt, Player = active }).Accepted);

        // A Main Phase Support: a Boost or an Ally. A Reinforcement is played in response to the opponent (4.6.3.1,
        // rules version 10) and never counts here.
        var types = VCardEffectTypes.Load();
        bool MainPhaseSupport(CardInstanceId id) => catalogue.Require(state.Cards.GetDefinition(id).Id) is { Kind: VCardCardKind.Support } card
                                                    && types.SubtypeOf(card) != VCardSupportSubtype.Reinforcement;
        int SupportsInHand() => Hand(state, active).Count(MainPhaseSupport);

        // The opening hand is not guaranteed to hold three Supports, and assuming it does is what made
        // this test fail with "Sequence contains no matching element". A full round trip is EIGHT
        // passes, not four: four carry the turn to the opponent, four bring it back - and the card is
        // drawn on the pass out of this seat's own Draw Phase. Counting four left the loop alternating
        // seats and never growing the hand at all, which is the second way this test failed.
        // Waiting can pass a combat, which since rules version 8 discards the Active VTuber (7.4.1.1); the loop
        // also waits for a VTuber to put back, so the Supports still have a VTuber to attach to.
        bool ActiveOrVtInHand() => state.Zone(VCardRules.ActiveSpot(active)).Count > 0
                                   || Hand(state, active).Any(id => catalogue.Require(state.Cards.GetDefinition(id).Id).Kind == VCardCardKind.Vt
                                                                    && catalogue.Require(state.Cards.GetDefinition(id).Id).PowerLevel == 8);
        var guard = 0;
        while ((SupportsInHand() < VCardRules.SupportsPerTurn + 1 || !ActiveOrVtInHand()) && guard++ < 30)
        {
            for (var phase = 0; phase < 8; phase++)
            {
                var mover = state.ActivePlayer;
                var moved = VCardQuestions.Submit(engine, new PassPriorityAction { Player = mover });
                Assert.True(moved.Accepted, moved.Error);
            }
        }

        Assert.Equal(active, state.ActivePlayer);
        Assert.True(
            SupportsInHand() >= VCardRules.SupportsPerTurn + 1,
            $"The hand never reached three Supports: hand={Hand(state, active).Count}, "
            + $"supports={SupportsInHand()}, library={state.Zone(ZoneId.Of(ZoneKind.Library, active)).Count}, "
            + $"turn={state.TurnNumber}, phase={state.Phase}, active={state.ActivePlayer}.");

        if (state.Zone(VCardRules.ActiveSpot(active)).Count == 0)
        {
            var again = Hand(state, active).First(id => catalogue.Require(state.Cards.GetDefinition(id).Id) is
                { Kind: VCardCardKind.Vt, PowerLevel: 8 });
            Assert.True(VCardQuestions.Submit(engine, new PlayCardAction { Card = again, Player = active }).Accepted);
        }

        for (var played = 0; played < VCardRules.SupportsPerTurn; played++)
        {
            var support = Hand(state, active).First(MainPhaseSupport);
            var result = VCardQuestions.Submit(engine, new PlayCardAction { Card = support, Player = active });
            Assert.True(result.Accepted, result.Error);
        }

        var third = Hand(state, active).First(MainPhaseSupport);
        var refused = VCardQuestions.Submit(engine, new PlayCardAction { Card = third, Player = active });

        Assert.False(refused.Accepted);
        Assert.Contains("6.2.2.2b", refused.Error);
    }

    [Fact]
    public void TheSameSeedProducesTheSameOpeningHands()
    {
        var (first, _) = CreateMatch();
        var (second, _) = CreateMatch();

        // A deterministic shuffle is what makes a red match test readable; this pins it.
        var a = Hand(first.State, first.State.ActivePlayer).Select(id => first.State.Cards.GetDefinition(id).Id);
        var b = Hand(second.State, second.State.ActivePlayer).Select(id => second.State.Cards.GetDefinition(id).Id);

        Assert.Equal(a, b);
    }
}
