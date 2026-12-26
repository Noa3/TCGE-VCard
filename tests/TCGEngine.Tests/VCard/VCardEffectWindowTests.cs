// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round 4 (cards3): the Reinforcements that answer an effect being triggered (4.6.3.1 "in response to a Turn Action or
/// Effect being triggered") - a window opened while the effect resolves, at the point its event happens. Each on a real
/// card, played by the player who is not active, and each with a case where the event does not happen, so no window
/// opens and nothing is asked.
/// </summary>
/// <remarks>On <see cref="VCardEffectFixture"/>: stacked libraries, rules version 9's open start, seat 0 (Me) active first.</remarks>
public sealed class VCardEffectWindowTests
{
    private const string RestrainingOrder = "vcard:aw-244";    // When your Opp. attempts to move or swap the position of a VT they control, stop them from moving.
    private const string LetsPlay = "vcard:aw-247";            // When your Opp. applies a status effect, you may move it to a different spot or VT you control.
    private const string SwaggersHelmet = "vcard:aw-250";      // After your Opp. Crits, they must attempt that Crit again.
    private const string ShiftD = "vcard:dc-252";              // After your Opp. triggers a Snap or an Echo, copy its effect and trigger it immediately. ...
    private const string TwoFaced = "vcard:dc-253";            // After your Opp. swaps the position of VT's they control, discard your Opp's Mascot.
    private const string LookingRespectfully = "vcard:dc-258"; // After your Opp. reveals 1 or more cards from their deck, discard 1 of the revealed cards.
    private const string SecretRecipe = "vcard:dc-261";        // After your Opp. Buffs a VT they control, +1 PL to a Backstage VT for each Buff your Opp. applied this turn.

    private const string JuniperActias = "vcard:rs-082"; // Electric PL8 Lock: Positive: Search your deck for an Ally. Negative: Swap the position of 2 of your VT's.
    private const string BatsardCat = "vcard:rs-141";    // Grass Mascot Snap: Decay 1 Opp's VT by 1.
    private const string Coqui = "vcard:rs-028";         // Grass PL8 Lock: Decay 1 Opp's VT by 1.
    private const string Ollie = "vcard:rs-166";         // Platinum Mascot Snap: Bolster a Backstage VT you control.
    private const string Nanomono = "vcard:rs-165";      // Platinum Mascot Snap: Coin Pile. Look at the top card of your Opp's deck.
    private const string SakuraDragon = "vcard:dc-221";  // Divine PL8 Snap: Reveal the top 3 cards of your deck. Draw any Allies revealed, shuffle the rest back ...
    private const string SplashDamage = "vcard:aw-249";  // Boost: Crit: On success, -2 PL to a Backstage VT your Opp. controls. On fail, -1 PL to a VT you control.
    private const string DoubleDown = "vcard:rs-188";    // Boost: +1 PL to 2 of your VT's.
    private const string Vexoria = "vcard:aw-169";       // Fire PL8 Lock (no Snap)
    private const string Pestonini = "vcard:rs-128";     // Water Mascot (Lock)
    private const string MidnightSnack = "vcard:fp-247"; // When your Opp. plays a Boost, search your deck for an Ally.
    private const string FireShield = "vcard:rs-169";    // Ally

    private static ZoneId Graveyard(PlayerId player) => ZoneId.Of(ZoneKind.Graveyard, player);

    private static bool InHand(VCardEffectFixture fixture, PlayerId player, string cardId) =>
        fixture.Hand(player).Any(id => fixture.State.Cards.GetDefinition(id).Id == cardId);

    private static int CountIn(VCardEffectFixture fixture, ZoneId zone, string cardId) =>
        fixture.Zone(zone).Count(id => fixture.State.Cards.GetDefinition(id).Id == cardId);

    private static bool Logged(VCardEffectFixture fixture, string text) =>
        fixture.State.EventLines.Any(line => line.Contains(text, StringComparison.Ordinal));

    /// <summary>The opponent plays the offered Reinforcement; every player who still holds priority passes, so it resolves.</summary>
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

    private static ActionResult Lock(VCardEffectFixture fixture, CardInstance card) =>
        fixture.Engine.Submit(new ActivateAbilityAction { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me });

    /// <summary>Me: a Water body Active and Juniper Actias on Backstage 1 (Negative: its Lock swaps) or the other way round.</summary>
    private static (VCardEffectFixture Fixture, CardInstance Juniper, CardInstance Other) JuniperBoard(IReadOnlyList<string> theirs,
        bool juniperActive, bool withMascot = false)
    {
        var fixture = new VCardEffectFixture([JuniperActias, FireShield, Pestonini], theirs);
        var juniper = fixture.Place(fixture.Me, JuniperActias, juniperActive ? VCardRules.ActiveSpot(fixture.Me) : VCardRules.BackstageSlot(fixture.Me, 0));
        var other = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller,
            juniperActive ? VCardRules.BackstageSlot(fixture.Me, 0) : VCardRules.ActiveSpot(fixture.Me));
        if (withMascot)
            fixture.Place(fixture.Me, Pestonini, VCardRules.MascotSpot(fixture.Me));
        fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        return (fixture, juniper, other);
    }

    // ------------------------------------------------------------------ moving and swapping

    [Fact]
    public void RestrainingOrderStopsTheSwapItAnswersAndASearchOpensNoWindow()
    {
        // Positive (Active): "Search your deck for an Ally" - nothing moves, no window, Restraining Order stays in hand.
        var (calm, activeJuniper, _) = JuniperBoard([RestrainingOrder], juniperActive: true);
        Assert.True(Lock(calm, activeJuniper).Accepted);
        VCardQuestions.AnswerAll(calm.Engine);
        Assert.Equal(calm.Me, calm.State.PriorityPlayer);
        Assert.True(InHand(calm, calm.Opponent, RestrainingOrder));

        // Negative (Backstage): "Swap the position of 2 of your VT's" - the window opens before the swap (When), and
        // "stop them from moving" leaves both VTubers where they were.
        var (fixture, juniper, other) = JuniperBoard([RestrainingOrder], juniperActive: false);
        Assert.True(Lock(fixture, juniper).Accepted);
        Respond(fixture, RestrainingOrder);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(VCardRules.BackstageSlot(fixture.Me, 0), fixture.Card(juniper.Id).Zone);
        Assert.Equal(VCardRules.ActiveSpot(fixture.Me), fixture.Card(other.Id).Zone);
        Assert.True(Logged(fixture, "Restraining Order stops the move."));
        Assert.Equal(1, CountIn(fixture, Graveyard(fixture.Opponent), RestrainingOrder));
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
    }

    [Fact]
    public void TwoFacedAnswersTheSwapAndAStoppedSwapOpensNoWindow()
    {
        // The swap happens; after it (After) Two Faced discards the swapping player's Mascot.
        var (fixture, juniper, other) = JuniperBoard([TwoFaced], juniperActive: false, withMascot: true);
        Assert.True(Lock(fixture, juniper).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine); // the swap's choice, if asked
        Respond(fixture, TwoFaced);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(VCardRules.ActiveSpot(fixture.Me), fixture.Card(juniper.Id).Zone);
        Assert.Equal(VCardRules.BackstageSlot(fixture.Me, 0), fixture.Card(other.Id).Zone);
        Assert.Empty(fixture.Zone(VCardRules.MascotSpot(fixture.Me)));
        Assert.Equal(1, CountIn(fixture, Graveyard(fixture.Me), Pestonini));

        // Restraining Order stops the swap first: nothing swapped, so Two Faced is never offered.
        var (stopped, juniper2, _) = JuniperBoard([RestrainingOrder, TwoFaced], juniperActive: false, withMascot: true);
        Assert.True(Lock(stopped, juniper2).Accepted);
        Respond(stopped, RestrainingOrder);
        VCardQuestions.AnswerAll(stopped.Engine);
        Assert.Equal(VCardRules.BackstageSlot(stopped.Me, 0), stopped.Card(juniper2.Id).Zone);
        Assert.True(InHand(stopped, stopped.Opponent, TwoFaced));
        Assert.Single(stopped.Zone(VCardRules.MascotSpot(stopped.Me)));
        Assert.Equal(stopped.Me, stopped.State.PriorityPlayer);
    }

    // ------------------------------------------------------------------ statuses and Buffs

    [Fact]
    public void LetsPlayMovesTheDecayToAnotherVtAndABuffOpensNoWindow()
    {
        var fixture = new VCardEffectFixture([BatsardCat], [LetsPlay]);
        fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        var theirActive = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        var theirBack = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);

        // Batsard Cat's Snap: "Decay 1 Opp's VT by 1" on their Active VTuber; the window opens once the Decay is there.
        Assert.True(fixture.Play(fixture.Me, BatsardCat).Accepted);
        Assert.Equal(fixture.Me, fixture.Question().Player);
        fixture.Answer(VCardEffectFixture.Option(theirActive));
        Assert.Equal(1, fixture.Card(theirActive.Id).CounterTotal(VCardTokens.Decay));
        Respond(fixture, LetsPlay);

        // "you may move it to a different spot or VT you control": yes - the only other VTuber takes it.
        Assert.Equal(fixture.Opponent, fixture.Question().Player);
        fixture.Answer("yes");
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(0, fixture.Card(theirActive.Id).CounterTotal(VCardTokens.Decay));
        Assert.Equal(1, fixture.Card(theirBack.Id).CounterTotal(VCardTokens.Decay));
        Assert.Equal(1, CountIn(fixture, Graveyard(fixture.Opponent), LetsPlay));

        // A Buff is not a status effect: Ollie's "Bolster a Backstage VT you control" opens no window.
        var buff = new VCardEffectFixture([Ollie], [LetsPlay]);
        buff.Place(buff.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(buff.Me));
        var myBack = buff.Place(buff.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(buff.Me, 0));
        buff.Place(buff.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(buff.Opponent));
        buff.ToMain(buff.Me);
        Assert.True(buff.Play(buff.Me, Ollie).Accepted);
        VCardQuestions.AnswerAll(buff.Engine);
        Assert.Equal(1, buff.Card(myBack.Id).CounterTotal(VCardTokens.Bolster));
        Assert.Equal(buff.Me, buff.State.PriorityPlayer);
        Assert.True(InHand(buff, buff.Opponent, LetsPlay));
    }

    [Fact]
    public void SecretRecipeCountsTheTurnsBuffsAndAStatusOpensNoWindow()
    {
        var fixture = new VCardEffectFixture([Coqui, Ollie], [SecretRecipe]);
        fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        var myBack = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, 0));
        var coqui = fixture.Place(fixture.Me, Coqui, VCardRules.BackstageSlot(fixture.Me, 1));
        fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        var theirBack = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);

        // Coqui's Lock: "Decay 1 Opp's VT by 1" - a status, not a Buff: no window.
        Assert.True(Lock(fixture, coqui).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
        Assert.True(InHand(fixture, fixture.Opponent, SecretRecipe));

        // Ollie's Snap Bolsters Me's Backstage VTuber: the window opens after the Buff; "+1 PL to a Backstage VT for each Buff
        // your Opp. applied this turn" - one Buff this turn, on a Backstage VTuber of the responder's choice.
        var before = fixture.PowerLevel(theirBack);
        Assert.True(fixture.Play(fixture.Me, Ollie).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(1, fixture.Card(myBack.Id).CounterTotal(VCardTokens.Bolster) + fixture.Card(coqui.Id).CounterTotal(VCardTokens.Bolster));
        Respond(fixture, SecretRecipe);
        var question = fixture.Question();
        Assert.Equal(fixture.Opponent, question.Player);
        fixture.Answer(VCardEffectFixture.Option(theirBack));
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(before + 1, fixture.PowerLevel(fixture.Card(theirBack.Id)));
        Assert.Equal(1, CountIn(fixture, Graveyard(fixture.Opponent), SecretRecipe));
    }

    // ------------------------------------------------------------------ reveals

    [Fact]
    public void LookingRespectfullyDiscardsARevealedCardAndAPrivateLookOpensNoWindow()
    {
        var mine = new List<string> { Nanomono, SakuraDragon };
        mine.AddRange(Enumerable.Repeat(VCardEffectFixture.WaterFiller, 5));
        mine.AddRange(Enumerable.Repeat(FireShield, 4));
        var fixture = new VCardEffectFixture(mine, [LookingRespectfully]);
        fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        // Nanomono looks at the top card of the opponent's deck: a private look at their deck, not a reveal of Me's - no window.
        Assert.True(fixture.Play(fixture.Me, Nanomono).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
        Assert.True(InHand(fixture, fixture.Opponent, LookingRespectfully));

        // Sakura Dragon Silvervale reveals the top 3 (three Allies); the window opens while they wait: one is discarded, and
        // "Draw any Allies revealed" draws the other two.
        var alliesInHand = CountIn(fixture, ZoneId.Of(ZoneKind.Hand, fixture.Me), FireShield);
        Assert.True(fixture.Play(fixture.Me, SakuraDragon).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Respond(fixture, LookingRespectfully);
        var question = fixture.Question();
        Assert.Equal(fixture.Opponent, question.Player);
        Assert.Equal(3, question.Options.Count(option => option.Id.StartsWith("card:", StringComparison.Ordinal)));
        fixture.Answer(question.Options[0].Id);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(1, CountIn(fixture, Graveyard(fixture.Me), FireShield));
        Assert.Equal(alliesInHand + 2, CountIn(fixture, ZoneId.Of(ZoneKind.Hand, fixture.Me), FireShield));
        Assert.Equal(1, CountIn(fixture, Graveyard(fixture.Opponent), LookingRespectfully));
    }

    // ------------------------------------------------------------------ Crits

    [Fact]
    public void SwaggersHelmetFlipsTheCritAgainAndABoostWithoutACritOpensNoWindow()
    {
        var fixture = new VCardEffectFixture([DoubleDown, SplashDamage], [SwaggersHelmet]);
        var myActive = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        var theirBack = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);

        // Double Down has no Crit: no window.
        Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
        Assert.True(InHand(fixture, fixture.Opponent, SwaggersHelmet));

        // Splash Damage: "Crit: On success, -2 PL to a Backstage VT your Opp. controls. On fail, -1 PL to a VT you control."
        // The coin is flipped, the window opens before it is read, and the Helmet makes Me flip again: the second flip counts.
        var (mine, theirs) = (fixture.PowerLevel(myActive), fixture.PowerLevel(theirBack));
        const string Flip = "|Message=Crit: "; // the log line of a flip read (EventLines are whole event records)
        var crits = fixture.State.EventLines.Count(line => line.Contains(Flip, StringComparison.Ordinal));
        Assert.True(fixture.Play(fixture.Me, SplashDamage).Accepted);
        Assert.Equal(crits + 1, fixture.State.EventLines.Count(line => line.Contains(Flip, StringComparison.Ordinal)));
        Assert.Equal(fixture.Opponent, fixture.State.PriorityPlayer); // the window, before the coin is read
        Respond(fixture, SwaggersHelmet);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.True(Logged(fixture, "Me attempts the Crit again."));
        var flips = fixture.State.EventLines.Where(line => line.Contains(Flip, StringComparison.Ordinal)).ToList();
        Assert.Equal(crits + 2, flips.Count);
        if (flips[^1].EndsWith("Crit: success.", StringComparison.Ordinal))
        {
            Assert.Equal(theirs - 2, fixture.PowerLevel(fixture.Card(theirBack.Id)));
            Assert.Equal(mine, fixture.PowerLevel(fixture.Card(myActive.Id)));
        }
        else
        {
            Assert.Equal(theirs, fixture.PowerLevel(fixture.Card(theirBack.Id)));
            Assert.Equal(mine - 1, fixture.PowerLevel(fixture.Card(myActive.Id)));
        }

        Assert.Equal(1, CountIn(fixture, Graveyard(fixture.Opponent), SwaggersHelmet));
    }

    // ------------------------------------------------------------------ Immediate (4.6.1)

    [Fact]
    public void ShiftDCopiesTheSnapFirstThenBarsReinforcementsAndAVtWithoutASnapOpensNoWindow()
    {
        var fixture = new VCardEffectFixture([Vexoria, BatsardCat, DoubleDown], [ShiftD, MidnightSnack]);
        var myActive = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        var theirActive = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);

        // Vexoria is a Lock VTuber: playing it triggers no Snap - no window.
        Assert.True(fixture.Play(fixture.Me, Vexoria).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
        Assert.True(InHand(fixture, fixture.Opponent, ShiftD));

        // Batsard Cat's Snap triggers: the window opens before it resolves; Shift D's copy resolves first (Immediate), for
        // Them - "Decay 1 Opp's VT by 1" on one of Me's VTubers - and only then the original, for Me.
        Assert.True(fixture.Play(fixture.Me, BatsardCat).Accepted);
        Respond(fixture, ShiftD);
        Assert.True(Logged(fixture, "Them copies the effect of Batsard Cat."));
        var copy = fixture.Question();
        Assert.Equal(fixture.Opponent, copy.Player);
        fixture.Answer(VCardEffectFixture.Option(myActive));
        Assert.Equal(1, fixture.Card(myActive.Id).CounterTotal(VCardTokens.Decay));
        var original = fixture.Question();
        Assert.Equal(fixture.Me, original.Player);
        fixture.Answer(VCardEffectFixture.Option(theirActive));
        Assert.Equal(1, fixture.Card(theirActive.Id).CounterTotal(VCardTokens.Decay));

        // "You cannot play another Reinforcement this turn": Midnight Snack would answer a Boost - no window now.
        Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
        Assert.True(InHand(fixture, fixture.Opponent, MidnightSnack));
    }
}
