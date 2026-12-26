// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Rules version 10, the turn: Timing (4.6 - the Queue, Priority, Snap and Reinforcement speed, When before After),
/// discarding three to draw two (6.2.2.2a), the evolution draws (4.1.1.5b, 4.1.1.6b) and their place among the "When"
/// effects (4.6.6.2), one World per turn (4.1.4.2) and an empty Active Spot refilled outside of combat (1.1.0.5).
/// </summary>
/// <remarks>
/// On the effect fixture (<see cref="VCardEffectFixture"/>): stacked libraries, rules version 9's open start (seat 0
/// first, empty board), so each test builds exactly the board it needs.
/// </remarks>
public sealed class VCardTimingTests
{
    private const string DoubleDown = "vcard:rs-188";      // Boost: +1 PL to 2 of your VT's
    private const string MidnightSnack = "vcard:fp-247";   // Reinforcement: When your Opp. plays a Boost, search your deck for an Ally
    private const string ButchersBlade = "vcard:rs-186";   // Reinforcement: After your Opp. Locks a VT or Ally, -2 PL to that VT
    private const string FireShield = "vcard:rs-169";      // Ally (an Ally to search for)
    private const string Pestonini = "vcard:rs-128";       // Water Mascot
    private const string CyYu = "vcard:aw-005";            // Vt Lock: If this VT has at least 13 PL, you may Undertow 1. Crit: Undertow 1.
    private const string Vexoria = "vcard:aw-169";         // Vt Lock: -1 PL to all VT's
    private const string Monarch = "vcard:rs-001";         // PL8
    private const string MonarchNine = "vcard:rs-002";     // PL9, evolves from Monarch
    private const string MonarchTen = "vcard:rs-003";      // PL10, evolves from MonarchNine
    private const string AggressiveMutation = "vcard:fp-245"; // Ally: Passive: When this VT evolves, you may discard the top card of your Opp's deck
    private const string ShimmeringDepths = "vcard:aw-213"; // World
    private const string Vei = "vcard:aw-165";             // Vt Lock: Ash Self 14. Return a PL9 or PL10 VT your Opp. controls to their deck.

    private const string SupportsPlayedKey = "vcard:supports-played";

    private static ZoneId Attached(PlayerId player) => ZoneId.OfSlot(ZoneKind.AttachedSupport, player, 0);

    private static ActionResult Lock(VCardEffectFixture fixture, CardInstance card, PlayerId player) =>
        fixture.Engine.Submit(new ActivateAbilityAction { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = player });

    private static (VCardEffectFixture Fixture, CardInstance Active, CardInstance Back) BoostAgainstMidnightSnack()
    {
        var fixture = new VCardEffectFixture([DoubleDown, Pestonini],
            [MidnightSnack, VCardEffectFixture.FireFiller, VCardEffectFixture.FireFiller, VCardEffectFixture.FireFiller,
             VCardEffectFixture.FireFiller, VCardEffectFixture.FireFiller, VCardEffectFixture.FireFiller, FireShield]);
        var active = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        var back = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        return (fixture, active, back);
    }

    // ------------------------------------------------------------------ 4.6 the Queue and priority

    [Fact]
    public void APlayTheOpponentCanAnswerWaitsOnTheQueueWhileTheOpponentHoldsPriority()
    {
        var (fixture, active, back) = BoostAgainstMidnightSnack();
        var (me, them) = (fixture.Me, fixture.Opponent);

        // 4.6.4.1-2: the Boost is played - on the board - and its effect waits on the Queue; the opponent gains priority.
        Assert.True(fixture.Play(me, DoubleDown).Accepted);
        Assert.Equal(them, fixture.State.PriorityPlayer);
        Assert.Equal(0, fixture.PowerLevel(active));
        Assert.True(fixture.Rules.HasPriority(fixture.State, them));

        // Only the seat with priority is offered anything: a pass, or the Reinforcement that answers (4.6.4.3).
        Assert.Empty(fixture.Rules.GetLegalActions(fixture.State, me));
        Assert.False(fixture.Engine.Submit(new PassPriorityAction { Player = me }).Accepted);
        var offers = fixture.Rules.GetLegalActions(fixture.State, them);
        Assert.Contains(offers, offer => offer.Action is PassPriorityAction && offer.Label == "Pass");
        var snack = fixture.InHand(them, MidnightSnack);
        Assert.Contains(offers, offer => offer.Action is PlayCardAction play && play.Card == snack && offer.Label == "Play Midnight Snack");

        // A "When" Reinforcement goes on top and resolves first (4.6.6.2): the search asks before the Boost resolves.
        Assert.True(fixture.Play(them, MidnightSnack).Accepted);
        if (fixture.State.PendingDecisions.Count > 0)
        {
            Assert.Equal(them, fixture.Question().Player);
            Assert.Equal(0, fixture.PowerLevel(active));
            VCardQuestions.AnswerAll(fixture.Engine);
        }

        Assert.Contains(fixture.Hand(them), id => fixture.State.Cards.GetDefinition(id).Id == FireShield);
        Assert.Equal(1, fixture.PowerLevel(active));
        Assert.Equal(1, fixture.PowerLevel(back));

        // Resolved: the Reinforcement is discarded (4.1.3.6), the opponent's Supports are not limited (4.1.3.3), and the
        // active player has priority again (4.6.5.3).
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(snack).Zone.Kind);
        Assert.Equal(0, fixture.State.Player(them).Resources[SupportsPlayedKey]);
        Assert.Equal(me, fixture.State.PriorityPlayer);
        Assert.Contains(fixture.Rules.GetLegalActions(fixture.State, me), offer => offer.Action is PassPriorityAction);
        Assert.Contains(fixture.Engine.ViewFor(me).Log, line => line == "Them plays Midnight Snack in response.");
    }

    [Fact]
    public void APlayNobodyCanAnswerResolvesAtOnceWithoutAPriorityStop()
    {
        var (fixture, _, _) = BoostAgainstMidnightSnack();

        // Midnight Snack answers a Boost, not a Mascot: no window, no click - the play resolves as before the Queue existed.
        Assert.True(fixture.Play(fixture.Me, Pestonini).Accepted);
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
        Assert.NotEmpty(fixture.Rules.GetLegalActions(fixture.State, fixture.Me));
        Assert.Empty(fixture.Rules.GetLegalActions(fixture.State, fixture.Opponent));
    }

    [Fact]
    public void APassWithoutAResponseResolvesTheQueueAndTheReinforcementStaysInHand()
    {
        var (fixture, active, _) = BoostAgainstMidnightSnack();
        Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted);

        Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.Opponent }).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(1, fixture.PowerLevel(active));
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
        Assert.Contains(fixture.Hand(fixture.Opponent), id => fixture.State.Cards.GetDefinition(id).Id == MidnightSnack);
    }

    [Fact]
    public void ButchersBladeIsReadAndItsHolderGetsPriorityForALock()
    {
        // Butcher's Blade: "After your Opp. Locks a VT or Ally, -2 PL to that VT." Lead decision (round r1223): after an Ally is
        // Locked, "that VT" is the VTuber it is attached to, so the head names a VTuber either way and the card is read. Holding
        // it, the opponent gets priority for the Lock (4.6.4.2); the effect itself is pinned in VCardEffectTriggers5Tests.
        var reading = new VCardRules(VCardEffectFixture.Catalogue).ReadingOf(ButchersBlade);
        Assert.True(reading.Supported);

        var fixture = new VCardEffectFixture([CyYu], [ButchersBlade, Vexoria]);
        var cyyu = fixture.Place(fixture.Me, CyYu, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Vexoria, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(Lock(fixture, cyyu, fixture.Me).Accepted);
        Assert.True(cyyu.IsTapped);
        Assert.Equal(fixture.Opponent, fixture.State.PriorityPlayer);
        Assert.Contains(fixture.Rules.GetLegalActions(fixture.State, fixture.Opponent), offer => offer.Label == "Play Butcher's Blade");
    }

    [Fact]
    public void AnOpenQueueSurvivesASnapshotAndTheRestoredMatchResolvesIt()
    {
        var (fixture, active, _) = BoostAgainstMidnightSnack();
        Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted);

        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);

        Assert.Equal(fixture.Opponent, fixture.State.PriorityPlayer);
        Assert.Contains(fixture.Rules.GetLegalActions(fixture.State, fixture.Opponent), offer => offer.Action is PlayCardAction);
        Assert.True(fixture.Play(fixture.Opponent, MidnightSnack).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(1, fixture.PowerLevel(fixture.Card(active.Id))); // the restored match has its own card instances
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
    }

    [Fact]
    public void TheBotAnswersAPriorityWindowWithAnOfferedAction()
    {
        var (fixture, active, _) = BoostAgainstMidnightSnack();
        Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted);

        var view = fixture.Engine.ViewFor(fixture.Opponent);
        var chosen = new VCardBot(seed: 1).DecideAction(view);
        Assert.NotNull(chosen);
        Assert.Contains(view.LegalActions, offer => ReferenceEquals(offer.Action, chosen));
        Assert.True(fixture.Engine.Submit(chosen!).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        if (fixture.State.PriorityPlayer == fixture.Opponent)
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.Opponent }).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(1, fixture.PowerLevel(active));
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
    }

    // ------------------------------------------------------------------ 6.2.2.2a discard three, draw two

    [Fact]
    public void DiscardingThreeToDrawTwoIsATurnActionThatEndsTheMainPhase()
    {
        var fixture = new VCardEffectFixture([], []);
        fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        fixture.ToMain(fixture.Me);
        var hand = fixture.Hand(fixture.Me);
        var graveyard = ZoneId.Of(ZoneKind.Graveyard, fixture.Me);
        var library = fixture.Zone(ZoneId.Of(ZoneKind.Library, fixture.Me)).Count;

        var offer = Assert.Single(fixture.Rules.GetLegalActions(fixture.State, fixture.Me), offer => offer.Action is TakeSpecialAction);
        Assert.Equal("Discard three cards and draw two", offer.Label);
        Assert.True(fixture.Engine.Submit(offer.Action).Accepted);

        // More than three in hand: the player chooses which three (the turn action begins the Queue; nobody answers it).
        var question = fixture.Question();
        Assert.Equal((3, 3), (question.MinSelections, question.MaxSelections));
        var picks = hand.Take(3).ToList();
        fixture.Answer(picks.Select(id => $"card:{id.Value}").ToArray());

        Assert.All(picks, id => Assert.Equal(graveyard, fixture.Card(id).Zone));
        Assert.Equal(hand.Count - 3 + 2, fixture.Hand(fixture.Me).Count);
        Assert.Equal(library - 2, fixture.Zone(ZoneId.Of(ZoneKind.Library, fixture.Me)).Count);

        // "it automatically begins a Player's Turn End Phase"; passing hands the turn over.
        Assert.Equal(VCardRules.PhaseTurnEnd, fixture.State.Phase);
        Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.Me }).Accepted);
        Assert.Equal(fixture.Opponent, fixture.State.ActivePlayer);
    }

    [Fact]
    public void DiscardingThreeIsRefusedAfterAnotherTurnActionAndOutsideTheMainPhase()
    {
        var fixture = new VCardEffectFixture([Pestonini], []);
        fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        var action = new TakeSpecialAction { PermissionId = VCardRules.DiscardThreeDrawTwoId, Player = fixture.Me };

        // Start of Turn: not a Main Phase action.
        Assert.Contains("6.2.2.2a", fixture.Rules.Validate(fixture.State, action).Error);

        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Rules.Validate(fixture.State, action).Accepted);
        Assert.True(fixture.Play(fixture.Me, Pestonini).Accepted);

        // "only ... if no other Turn Action has been taken this turn".
        Assert.DoesNotContain(fixture.Rules.GetLegalActions(fixture.State, fixture.Me), offer => offer.Action is TakeSpecialAction);
        Assert.Contains("6.2.2.2a", fixture.Rules.Validate(fixture.State, action).Error);
    }

    // ------------------------------------------------------------------ 4.1.1.5b / 4.1.1.6b / 4.6.6.2 evolutions

    [Fact]
    public void EvolvingIntoAPowerLevel10VtuberDrawsTwoCards()
    {
        var fixture = new VCardEffectFixture([MonarchTen, MonarchNine], []);
        fixture.Place(fixture.Me, MonarchNine, VCardRules.ActiveSpot(fixture.Me));
        fixture.ToMain(fixture.Me);
        var before = fixture.Hand(fixture.Me).Count;

        Assert.True(fixture.Play(fixture.Me, MonarchTen).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(before - 1 + 2, fixture.Hand(fixture.Me).Count);
    }

    [Fact]
    public void AWhenEvolveEffectResolvesBeforeTheEvolutionsDraw()
    {
        // 4.6.6.2's own example: the "When" effect resolves first, then the evolution finishes with its draw.
        var fixture = new VCardEffectFixture([MonarchNine, Monarch, AggressiveMutation], []);
        fixture.Place(fixture.Me, Monarch, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Me, AggressiveMutation, Attached(fixture.Me));
        fixture.ToMain(fixture.Me);
        var before = fixture.Hand(fixture.Me).Count;

        Assert.True(fixture.Play(fixture.Me, MonarchNine).Accepted);
        var question = fixture.Question();
        Assert.Equal(DecisionKind.YesNo, question.Kind);
        Assert.Equal(before - 1, fixture.Hand(fixture.Me).Count);

        fixture.Answer("yes");
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(before - 1 + 1, fixture.Hand(fixture.Me).Count);
    }

    // ------------------------------------------------------------------ 4.1.4.2 one World per turn

    [Fact]
    public void OnlyOneWorldMayBePlayedPerTurn()
    {
        var fixture = new VCardEffectFixture([ShimmeringDepths, ShimmeringDepths], []);
        fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, ShimmeringDepths).Accepted);
        var second = fixture.Play(fixture.Me, ShimmeringDepths);
        Assert.False(second.Accepted);
        Assert.Contains("4.1.4.2", second.Error);
        Assert.DoesNotContain(fixture.Rules.GetLegalActions(fixture.State, fixture.Me),
            offer => offer.Action is PlayCardAction play && fixture.State.Cards.GetDefinition(play.Card).Id == ShimmeringDepths);
    }

    // ------------------------------------------------------------------ 1.1.0.5 an empty Active Spot outside of combat

    [Fact]
    public void AnActiveSpotEmptiedOutsideOfCombatIsRefilledFromTheBackstageAtOnce()
    {
        var fixture = new VCardEffectFixture([Vei], [MonarchNine]);
        var vei = fixture.Place(fixture.Me, Vei, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, MonarchNine, VCardRules.ActiveSpot(fixture.Opponent));
        var waiting = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(fixture.Opponent, 0));
        foreach (var id in fixture.Zone(ZoneId.Of(ZoneKind.Library, fixture.Me)).Take(14).ToList())
            fixture.Engine.Runtime.MoveCard(id, ZoneId.Of(ZoneKind.Graveyard, fixture.Me)); // Ash Self 14
        fixture.ToMain(fixture.Me);

        // Vei returns the opponent's PL9 Active VTuber to their deck; their Backstage VTuber moves up at once (1.1.0.5),
        // in the Main Phase, not after combat.
        Assert.True(Lock(fixture, vei, fixture.Me).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(VCardRules.ActiveSpot(fixture.Opponent), waiting.Zone);
        Assert.Empty(fixture.Zone(VCardRules.BackstageSlot(fixture.Opponent, 0)));
        Assert.Equal(VCardRules.PhaseMain, fixture.State.Phase);
        Assert.Equal(fixture.Me, fixture.State.ActivePlayer);
    }
}
