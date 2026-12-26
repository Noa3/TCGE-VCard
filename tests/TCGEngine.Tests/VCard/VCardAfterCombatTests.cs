// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Rule 7.4, the After Combat Phase, through <see cref="MatchEngine"/>: what leaves the board, what moves up, what
/// unlocks, the hand limit, and the complete-tie variant of 7.3.1.8b.
/// </summary>
/// <remarks>
/// Measured on the baseline before this was built: nothing happened after combat, so the same two Active VTubers
/// fought every round, hands grew to 32 cards, and with two all-PL8 starter decks a large share of matches never
/// ended (complete ties every round). These tests pin the procedures that change that.
/// </remarks>
public sealed class VCardAfterCombatTests
{
    private const string AllyPlusOne = "vcard:aw-245"; // Ally: +1 PL. Lock: ...
    private const string LockMascot = "vcard:rs-128";  // Mascot with Lock
    private const string FeedTwice = "vcard:rs-140";   // Mascot Snap: Feed a VT twice.

    private static void ToCombat(VCardEffectFixture fixture, bool answer = true)
    {
        // Twelve turns of passing reach the end of the round; combat and the After Combat Phase run on the last pass.
        var target = 1 + 2 * VCardFormat.Standard.TurnsPerRound;
        for (var guard = 0; guard < 400 && fixture.State.TurnNumber < target; guard++)
        {
            if (fixture.State.PendingDecisions.Count > 0)
            {
                if (!answer)
                    return;
                VCardQuestions.AnswerAll(fixture.Engine);
                continue;
            }

            var result = fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.ActivePlayer });
            Assert.True(result.Accepted, result.Error);
        }
    }

    [Fact]
    public void TheWinnersActiveVtAndItsAlliesAreDiscardedAChosenBackstageVtMovesUpAndCardsUnlock()
    {
        var fixture = new VCardEffectFixture([AllyPlusOne, LockMascot], []);
        var active = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        var left = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, 0));
        var right = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, 1));
        var mascot = fixture.Place(fixture.Me, LockMascot, VCardRules.MascotSpot(fixture.Me));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, AllyPlusOne).Accepted);
        var ally = fixture.Zone(ZoneId.OfSlot(ZoneKind.AttachedSupport, fixture.Me, 0)).Single();
        Assert.True(fixture.Engine.Submit(new ActivateAbilityAction { Card = mascot.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me }).Accepted);
        Assert.True(mascot.IsTapped);

        ToCombat(fixture, answer: false);

        // The opponent fielded nothing: I won the point (7.3.0.2), and the procedures stop at 7.4.1.2's question -
        // two Backstage VTubers, so I choose which one moves up.
        Assert.Equal(1, fixture.Rules.ScoreSystem.ScoreOf(fixture.State, fixture.Me));
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(active.Id).Zone.Kind);   // 7.4.1.1
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(ally).Zone.Kind);        // 7.4.1.1: attached Allies too
        var question = fixture.Question();
        Assert.Equal(fixture.Me, question.Player);
        Assert.Contains("7.4.1.2", question.Prompt);
        Assert.Equal(2, question.Options.Count);

        fixture.Answer(VCardEffectFixture.Option(right));
        Assert.Equal(VCardRules.ActiveSpot(fixture.Me), fixture.Card(right.Id).Zone);
        Assert.Equal(VCardRules.BackstageSlot(fixture.Me, 0), fixture.Card(left.Id).Zone);

        // 7.4.1.3: the Locked Mascot is Unlocked; 7.4.1.4: hands are back at seven.
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.False(fixture.Card(mascot.Id).IsTapped);
        Assert.Equal(VCardRules.HandLimit, fixture.Hand(fixture.Me).Count);
        Assert.Equal(VCardRules.HandLimit, fixture.Hand(fixture.Opponent).Count);
    }

    [Fact]
    public void ACompleteTieKeepsTheActiveVtsButDiscardsTheirAlliesAndBuffs()
    {
        var fixture = new VCardEffectFixture([AllyPlusOne, FeedTwice], []);
        var mine = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        var theirs = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, FeedTwice).Accepted); // Food 2 on my Active VTuber: 8 + 2 + Mascot bonus
        Assert.True(fixture.Play(fixture.Me, AllyPlusOne).Accepted);
        var ally = fixture.Zone(ZoneId.OfSlot(ZoneKind.AttachedSupport, fixture.Me, 0)).Single();

        // Make the totals equal so the tie is complete (7.3.1.8a): the opponent's VTuber gets the same total.
        var difference = fixture.Rules.PowerLevelOf(fixture.State, fixture.Me).Total - fixture.Rules.PowerLevelOf(fixture.State, fixture.Opponent).Total;
        theirs.Counters.Add(new Counter(VCardTokens.PowerLevel, difference));

        ToCombat(fixture);

        // 7.3.1.8b: no point, the Active VTubers stay (7.4.1.1 is skipped), their Allies and Buffs are gone.
        Assert.Equal(0, fixture.Rules.ScoreSystem.ScoreOf(fixture.State, fixture.Me));
        Assert.Equal(0, fixture.Rules.ScoreSystem.ScoreOf(fixture.State, fixture.Opponent));
        Assert.Equal(VCardRules.ActiveSpot(fixture.Me), fixture.Card(mine.Id).Zone);
        Assert.Equal(VCardRules.ActiveSpot(fixture.Opponent), fixture.Card(theirs.Id).Zone);
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(ally).Zone.Kind);
        Assert.Equal(0, fixture.Card(mine.Id).CounterTotal(VCardTokens.Food));

        // PL counters are not Buffs: they stay on the VTuber that keeps fighting.
        Assert.Equal(difference, fixture.Card(theirs.Id).CounterTotal(VCardTokens.PowerLevel));
    }

    [Fact]
    public void AWonCombatWithoutBackstageLeavesTheActiveSpotEmptyAndTheNextPl8FillsIt()
    {
        var fixture = new VCardEffectFixture([], []);
        var mine = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        ToCombat(fixture);

        Assert.Equal(1, fixture.Rules.ScoreSystem.ScoreOf(fixture.State, fixture.Me));
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(mine.Id).Zone.Kind);
        Assert.Empty(fixture.Zone(VCardRules.ActiveSpot(fixture.Me)));

        // The discarded card lost what was on it, so the empty-deck rule can shuffle it back clean.
        Assert.Empty(fixture.Card(mine.Id).Counters);
        Assert.False(fixture.Card(mine.Id).IsTapped);

        // The winner starts the next round (7.4.3.1) and a PL8 goes to the empty Active Spot (4.1.1.4a).
        Assert.Equal(fixture.Me, fixture.State.ActivePlayer);
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, VCardEffectFixture.WaterFiller).Accepted);
        Assert.Single(fixture.Zone(VCardRules.ActiveSpot(fixture.Me)));
    }
}
