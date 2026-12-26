// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round 4 (cards3): the Reinforcements that answer a Turn Action (4.6.3, 4.6.4), Cancel (8.3.4) and Immediate copies
/// (4.6.1), each on a real card, played in response by the player who is not active - and each with a case where its
/// condition is not met, so no window opens and nothing is asked.
/// </summary>
/// <remarks>On <see cref="VCardEffectFixture"/>: stacked libraries, rules version 9's open start, seat 0 (Me) active first.</remarks>
public sealed class VCardReinforcementTests
{
    private const string DoubleDown = "vcard:rs-188";       // Boost: +1 PL to 2 of your VT's.
    private const string Pestonini = "vcard:rs-128";        // Water Mascot (Lock)
    private const string Bro = "vcard:aw-192";              // Platinum Mascot (Passive)
    private const string CriticalCondition = "vcard:aw-245"; // Ally: +1 PL. Lock: ...
    private const string FireShield = "vcard:rs-169";       // Ally (an Ally to search for)
    private const string Vexoria = "vcard:aw-169";          // Fire PL8 Lock: -1 PL to all VT's.
    private const string Monarch = "vcard:rs-001";          // Water PL8 Snap
    private const string MidnightSnack = "vcard:fp-247";    // Reinforcement: When your Opp. plays a Boost, search your deck for an Ally.
    private const string Toany = "vcard:dc-024";            // Mascot Passive: After you play a World, Feed a VT you control.
    private const string CrystalCove = "vcard:aw-214";      // World (refused text: a blank World, still a card with a Passive)

    private const string SnackCat = "vcard:rs-183";         // When your Opp. plays a Mascot, search your deck for a Mascot, reveal it, and add it to your hand.
    private const string FrougeAmbush = "vcard:dc-267";     // When your Opp. plays a second Ally in the same turn, discard 1 Ally attached to your Opp's Active VT.
    private const string GreenGang = "vcard:dc-269";        // When your Opp. attempts to Lock a VT they control, they Crit: On fail, that VT does not Lock ...
    private const string EnergyFeedback = "vcard:fp-253";   // After your Opp. plays a card with a Passive, Generate(1) at the start of your next turn or return an Ally ...
    private const string Reaper = "vcard:rs-190";           // When your Opp. plays a Support, cancel its effect then discard it.
    private const string Doppelganger = "vcard:rs-187";     // When your Opp. plays a Support, play this as a copy of it immediately.
    private const string PoolPartyDroid = "vcard:aw-028";   // Mascot Passive: When your Opp. plays a Support, you may discard 1 Support ... to cancel theirs.
    private const string CashWithdraw = "vcard:fp-252";     // Ally Passive: When your Opp. plays a Reinforcement, you may discard this Ally to cancel ...

    private static ZoneId Attached(PlayerId player) => ZoneId.OfSlot(ZoneKind.AttachedSupport, player, 0);

    private static ZoneId Graveyard(PlayerId player) => ZoneId.Of(ZoneKind.Graveyard, player);

    private static bool InHand(VCardEffectFixture fixture, PlayerId player, string cardId) =>
        fixture.Hand(player).Any(id => fixture.State.Cards.GetDefinition(id).Id == cardId);

    /// <summary>Me: a Water body Active and one on Backstage 1; Them: a Fire body Active and one on Backstage 1; Me's Main Phase.</summary>
    private static (VCardEffectFixture Fixture, CardInstance MyActive, CardInstance MyBack, CardInstance TheirActive, CardInstance TheirBack) Boards(
        IReadOnlyList<string> mine, IReadOnlyList<string> theirs, ulong seed = 11)
    {
        var fixture = new VCardEffectFixture(mine, theirs, seed: seed);
        var myActive = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        var myBack = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, 0));
        var theirActive = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        var theirBack = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);
        return (fixture, myActive, myBack, theirActive, theirBack);
    }

    /// <summary>
    /// The opponent plays the Reinforcement offered to them; then every player who still holds priority in the open Queue
    /// passes (4.6.4.5-6), so the Queue resolves.
    /// </summary>
    private static void Respond(VCardEffectFixture fixture, string reinforcement)
    {
        Assert.Equal(fixture.Opponent, fixture.State.PriorityPlayer);
        var offer = fixture.Rules.GetLegalActions(fixture.State, fixture.Opponent)
            .First(offer => offer.Action is PlayCardAction play && fixture.State.Cards.GetDefinition(play.Card).Id == reinforcement);
        Assert.True(fixture.Engine.Submit(offer.Action).Accepted);
        for (var guard = 0; guard < 8 && fixture.State.PendingDecisions.Count == 0
                            && fixture.Rules.GetLegalActions(fixture.State, fixture.State.PriorityPlayer) is { Count: > 0 } offers
                            && offers.All(candidate => candidate.Action is PassPriorityAction or PlayCardAction)
                            && offers.Any(candidate => candidate.Label == "Pass"); guard++)
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
    }

    // ------------------------------------------------------------------ Turn-Action Reinforcements

    [Fact]
    public void SnackCatAnswersAMascotWithASearchAndABoostOpensNoWindow()
    {
        var (fixture, _, _, _, _) = Boards([Pestonini, DoubleDown], [SnackCat, VCardEffectFixture.FireFiller, VCardEffectFixture.FireFiller,
            VCardEffectFixture.FireFiller, VCardEffectFixture.FireFiller, VCardEffectFixture.FireFiller, VCardEffectFixture.FireFiller, Bro]);

        // A Boost: Snack Cat answers a Mascot only - no window, no click (4.6.4.6).
        Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted);
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
        Assert.True(InHand(fixture, fixture.Opponent, SnackCat));

        // A Mascot: the window opens; Snack Cat "search your deck for a Mascot, reveal it, and add it to your hand".
        Assert.True(fixture.Play(fixture.Me, Pestonini).Accepted);
        Respond(fixture, SnackCat);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.True(InHand(fixture, fixture.Opponent, Bro));
        Assert.Contains(fixture.Engine.ViewFor(fixture.Me).Log, line => line.Contains("reveals Bro from their deck", StringComparison.Ordinal));
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(fixture.Zone(Graveyard(fixture.Opponent)).Single()).Zone.Kind);
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
    }

    [Fact]
    public void FrougeAmbushAnswersOnlyTheSecondAllyAndDiscardsOneFromTheActiveVt()
    {
        var (fixture, myActive, _, _, _) = Boards([CriticalCondition, CriticalCondition], [FrougeAmbush]);

        // The first Ally of the turn: Frouge Ambush waits for "a second Ally in the same turn".
        Assert.True(fixture.Play(fixture.Me, CriticalCondition).Accepted);
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
        Assert.Single(fixture.Zone(Attached(fixture.Me)));

        // The second: the window opens; "discard 1 Ally attached to your Opp's Active VT" - the responder picks which.
        Assert.True(fixture.Play(fixture.Me, CriticalCondition).Accepted);
        Respond(fixture, FrougeAmbush);
        var question = fixture.Question();
        Assert.Equal(fixture.Opponent, question.Player);
        Assert.Equal(2, question.Options.Count);
        fixture.Answer(question.Options[1].Id);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Single(fixture.Zone(Attached(fixture.Me)));
        Assert.Equal(1, fixture.Rules.PowerLevelOf(fixture.State, fixture.Me).ValueOf("Allies"));
        Assert.Equal(myActive.Id, fixture.Card(fixture.Zone(Attached(fixture.Me)).Single()).AttachedTo);
    }

    [Fact]
    public void GreenGangStopsALockOnAFailedCritAndAMascotLockOpensNoWindow()
    {
        var outcomes = new HashSet<bool>();
        for (ulong seed = 1; seed <= 24 && outcomes.Count < 2; seed++)
        {
            var fixture = new VCardEffectFixture([Vexoria, Pestonini], [GreenGang], seed: seed);
            var vexoria = fixture.Place(fixture.Me, Vexoria, VCardRules.ActiveSpot(fixture.Me));
            var mascot = fixture.Place(fixture.Me, Pestonini, VCardRules.MascotSpot(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);

            // Green Gang answers "attempts to Lock a VT they control": the Mascot's Lock opens no window.
            Assert.True(fixture.Engine.Submit(new ActivateAbilityAction { Card = mascot.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me }).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);

            // The VTuber's Lock: Green Gang goes on top (When); "they Crit" - the Locking player flips.
            var (mine, others) = (fixture.PowerLevel(vexoria), fixture.PowerLevel(theirs));
            var lockAction = new ActivateAbilityAction { Card = vexoria.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me };
            Assert.True(fixture.Engine.Submit(lockAction).Accepted);
            Respond(fixture, GreenGang);
            VCardQuestions.AnswerAll(fixture.Engine);
            var failed = fixture.State.EventLines.Any(line => line.Contains("Vexoria the Sun Eater does not Lock.", StringComparison.Ordinal));
            outcomes.Add(failed);

            if (failed)
            {
                // "On fail, that VT does not Lock and cannot be Locked this turn": Unlocked, no "-1 PL to all VT's", barred.
                Assert.False(vexoria.IsTapped);
                Assert.Equal((mine, others), (fixture.PowerLevel(vexoria), fixture.PowerLevel(theirs)));
                Assert.DoesNotContain(fixture.Rules.GetLegalActions(fixture.State, fixture.Me),
                    offer => offer.Action is ActivateAbilityAction locking && locking.Card == vexoria.Id);
                Assert.False(fixture.Engine.Submit(lockAction).Accepted);
            }
            else
            {
                Assert.True(vexoria.IsTapped);
                Assert.Equal((mine - 1, others - 1), (fixture.PowerLevel(vexoria), fixture.PowerLevel(theirs)));
            }

            Assert.Equal(ZoneKind.Graveyard, fixture.Card(fixture.Zone(Graveyard(fixture.Opponent)).Single()).Zone.Kind);
        }

        Assert.Equal(2, outcomes.Count); // both faces of the coin were seen within the seeds
    }

    [Fact]
    public void AnAfterReinforcementResolvesAfterTheActionItAnswers()
    {
        // Energy Feedback: "After your Opp. plays a card with a Passive, Generate(1) at the start of your next turn or return
        // an Ally you control to your hand." A World has a Passive (4.1.4.4). The World's play resolves first - Toany's "After
        // you play a World, Feed a VT you control" asks Me - and only then Energy Feedback asks Them (4.6.6.3).
        var (fixture, myActive, _, _, _) = Boards([CrystalCove, Toany], [EnergyFeedback]);
        var toany = fixture.Place(fixture.Me, Toany, VCardRules.MascotSpot(fixture.Me));
        Assert.Equal(VCardRules.MascotSpot(fixture.Me), toany.Zone);

        Assert.True(fixture.Play(fixture.Me, CrystalCove).Accepted);
        Respond(fixture, EnergyFeedback);
        var feed = fixture.Question();
        Assert.Equal((fixture.Me, DecisionKind.ChooseTarget), (feed.Player, feed.Kind));
        fixture.Answer(VCardEffectFixture.Option(myActive));
        var choice = fixture.Question();
        Assert.Equal((fixture.Opponent, DecisionKind.ChooseOne), (choice.Player, choice.Kind));
        Assert.Contains("Generate(1) at the start of your next turn", choice.Options[0].Label);
        fixture.Answer(choice.Options[0].Id);
        Assert.Equal(1, myActive.CounterTotal(VCardTokens.Food));
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);

        // The Mana arrives with Them's next turn, not before (8.1 Generate).
        Assert.Equal(0, fixture.State.Player(fixture.Opponent).Resources[VCardTokens.Mana]);
        fixture.ToMain(fixture.Opponent);
        Assert.Equal(1, fixture.State.Player(fixture.Opponent).Resources[VCardTokens.Mana]);
    }

    [Fact]
    public void EnergyFeedbackDoesNotAnswerASnapCard()
    {
        var (fixture, _, _, _, _) = Boards([Monarch], [EnergyFeedback]);
        Assert.True(fixture.Play(fixture.Me, Monarch).Accepted); // a Snap VTuber: no Passive
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
        Assert.Empty(fixture.Rules.GetLegalActions(fixture.State, fixture.Opponent));
        Assert.True(InHand(fixture, fixture.Opponent, EnergyFeedback));
    }

    // ------------------------------------------------------------------ Cancel (8.3.4)

    [Fact]
    public void ReaperCancelsABoostThatStillCountsAsPlayedAndDoesNotAnswerAMascot()
    {
        var (fixture, myActive, myBack, _, _) = Boards([DoubleDown, Pestonini], [Reaper]);

        // A Mascot is not a Support: no window.
        Assert.True(fixture.Play(fixture.Me, Pestonini).Accepted);
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);

        // The Boost: Reaper goes on top (When) and "cancel its effect then discard it" (8.3.4.1).
        var boost = fixture.Card(fixture.InHand(fixture.Me, DoubleDown));
        Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted);
        Respond(fixture, Reaper);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal((0, 0), (fixture.PowerLevel(myActive), fixture.PowerLevel(myBack)));
        Assert.Equal(Graveyard(fixture.Me), boost.Zone);
        Assert.Contains(fixture.Engine.ViewFor(fixture.Me).Log, line => line == "Double Down is cancelled.");

        // 8.3.4.2: still a played card - it counts towards the two Supports of the turn (6.2.2.2b).
        Assert.Equal(1, fixture.State.Player(fixture.Me).Resources["vcard:supports-played"]);
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
    }

    [Fact]
    public void PoolPartyDroidCancelsASupportWithOneOfTheSameSubtypeAndCannotWithoutOne()
    {
        foreach (var holdsBoost in new[] { true, false })
        {
            var (fixture, myActive, _, _, _) = Boards([DoubleDown], [holdsBoost ? DoubleDown : FireShield, PoolPartyDroid]);
            fixture.Place(fixture.Opponent, PoolPartyDroid, VCardRules.MascotSpot(fixture.Opponent));

            // "When your Opp. plays a Support, you may discard 1 Support from your hand of the same subtype to cancel theirs."
            Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted);
            if (holdsBoost)
            {
                var question = fixture.Question();
                Assert.Equal((fixture.Opponent, DecisionKind.YesNo), (question.Player, question.Kind));
                fixture.Answer("yes");
                VCardQuestions.AnswerAll(fixture.Engine);
                Assert.Equal(0, fixture.PowerLevel(myActive));
                Assert.False(InHand(fixture, fixture.Opponent, DoubleDown));
            }
            else
            {
                // An Ally is not a Boost: nothing to pay with, nothing asked; the Boost resolves.
                Assert.Empty(fixture.State.PendingDecisions);
                Assert.Equal(1, fixture.PowerLevel(myActive));
                Assert.True(InHand(fixture, fixture.Opponent, FireShield));
            }
        }
    }

    [Fact]
    public void CashWithdrawCancelsTheReinforcementThatAnswersYouAndCostsItsVtOnePl()
    {
        foreach (var cancel in new[] { true, false })
        {
            var (fixture, myActive, myBack, _, _) = Boards([DoubleDown, CashWithdraw],
                [MidnightSnack, VCardEffectFixture.FireFiller, VCardEffectFixture.FireFiller, VCardEffectFixture.FireFiller,
                 VCardEffectFixture.FireFiller, VCardEffectFixture.FireFiller, VCardEffectFixture.FireFiller, FireShield]);
            var withdraw = fixture.Place(fixture.Me, CashWithdraw, Attached(fixture.Me));

            Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted);
            Respond(fixture, MidnightSnack);

            // Midnight Snack resolves first (When): Cash Withdraw's "When your Opp. plays a Reinforcement, you may discard
            // this Ally to cancel the Reinforcement. If you do, -1 PL to this VT."
            var question = fixture.Question();
            Assert.Equal((fixture.Me, DecisionKind.YesNo), (question.Player, question.Kind));
            fixture.Answer(cancel ? "yes" : "no");
            VCardQuestions.AnswerAll(fixture.Engine);

            Assert.Equal(cancel, !InHand(fixture, fixture.Opponent, FireShield));
            Assert.Equal(cancel ? ZoneKind.Graveyard : ZoneKind.AttachedSupport, withdraw.Zone.Kind);
            Assert.Equal((cancel ? 0 : 1, 1), (fixture.PowerLevel(myActive), fixture.PowerLevel(myBack))); // -1 then the Boost's +1
        }
    }

    // ------------------------------------------------------------------ Immediate (4.6.1)

    [Fact]
    public void DoppelgangerCopiesABoostForItsPlayerAndAnAllyStaysAsTheCopy()
    {
        var (fixture, myActive, myBack, theirActive, theirBack) = Boards([DoubleDown, CriticalCondition, Pestonini], [Doppelganger, Doppelganger]);

        // A Mascot is not a Support: no window.
        Assert.True(fixture.Play(fixture.Me, Pestonini).Accepted);
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);

        // A Boost: "play this as a copy of it immediately" - +1 PL to 2 of Them's VTubers first, then Me's own Boost.
        Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted);
        Respond(fixture, Doppelganger);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal((1, 1, 1, 1), (fixture.PowerLevel(theirActive), fixture.PowerLevel(theirBack), fixture.PowerLevel(myActive), fixture.PowerLevel(myBack)));
        Assert.Single(fixture.Zone(Graveyard(fixture.Opponent))); // a Boost copy is discarded like the Boost

        // An Ally: the copy is attached to Them's Active VTuber as that Ally and gives its +1 PL; it stays.
        Assert.True(fixture.Play(fixture.Me, CriticalCondition).Accepted);
        Respond(fixture, Doppelganger);
        VCardQuestions.AnswerAll(fixture.Engine);
        var copy = fixture.Card(Assert.Single(fixture.Zone(Attached(fixture.Opponent))));
        Assert.Equal(Doppelganger, fixture.State.Cards.GetDefinition(copy.Id).Id);
        Assert.Equal(theirActive.Id, copy.AttachedTo);
        Assert.Equal(1, fixture.Rules.PowerLevelOf(fixture.State, fixture.Opponent).ValueOf("Allies"));
        Assert.Equal(1, fixture.Rules.PowerLevelOf(fixture.State, fixture.Me).ValueOf("Allies"));
    }
}
