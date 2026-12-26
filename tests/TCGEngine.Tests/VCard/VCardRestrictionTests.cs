// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round 4 (cards3): the board rules the brief asked to build now - the Shields (4.3.1.2), Corrupt (8.1) and Havoc's
/// turn-long restrictions (8.1) - each on a real card, each with a case where it does not apply.
/// </summary>
/// <remarks>On <see cref="VCardEffectFixture"/>: stacked libraries, rules version 9's open start, seat 0 (Me) active first.</remarks>
public sealed class VCardRestrictionTests
{
    private const string FireShield = "vcard:rs-169";   // Ally: Must be attached to a Fire VT. Your Opp's Active VT does not get elemental advantage from this VT.
    private const string EvilBuffpup = "vcard:dc-129";  // Chaos PL8 Lock: If your Mascot is Paired with your Active VT, +1 PL to this VT. This VT Corrupts your Mascot.
    private const string Giwi = "vcard:dc-133";         // Chaos PL8 Snap: If a Backstage VT you control Corrupted your Mascot this turn, you may Fracture any VT spot.
    private const string Pestonini = "vcard:rs-128";    // Water Mascot (not Paired with a Chaos VTuber of another set)
    private const string ClumsyMimi = "vcard:dc-116";   // Mascot Echo: +1 PL to all Backstage VT's with no attached Allies. Havoc: Your Opp. cannot trigger Snaps this turn.
    private const string BatsardCat = "vcard:rs-141";   // Mascot Snap: Decay 1 Opp's VT by 1.
    private const string Fluffer = "vcard:dc-120";      // Mascot Snap: -1 PL to your Active VT. Havoc: Your Opp. cannot draw more than 2 cards this turn.
    private const string Nihmune = "vcard:dc-141";      // Chaos PL8 Snap: Havoc: Your Opp. cannot attach Allies to their Active VT this turn. ...
    private const string CriticalCondition = "vcard:aw-245"; // Ally: +1 PL. Lock: ...
    private const string DarkBradley = "vcard:fp-173";  // Mascot Snap: Your Opp. discards 2 cards from their hand. Havoc: Your Opp. draws 1 extra card when evolving VT's this turn.
    private const string Trickywi8 = "vcard:rs-064";    // Fire PL8
    private const string Trickywi9 = "vcard:rs-065";    // its PL9
    private const string Goro = "vcard:dc-148";         // Mascot Snap: If you applied a status effect this turn, Havoc: Your Opp's Passives do not trigger their effects this turn.
    private const string Coqui = "vcard:rs-028";        // Grass PL8 Lock: Decay 1 Opp's VT by 1.
    private const string Toany = "vcard:dc-024";        // Mascot Passive: After you play a World, Feed a VT you control.
    private const string CrystalCove = "vcard:aw-214";  // World (its own text refused: a World to play)

    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;

    private static bool Logged(VCardEffectFixture fixture, string text) =>
        fixture.State.EventLines.Any(line => line.Contains(text, StringComparison.Ordinal));

    private static ActionResult Lock(VCardEffectFixture fixture, CardInstance card) =>
        fixture.Engine.Submit(new ActivateAbilityAction { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = card.Controller });

    /// <summary>The Fracture tokens on every VTuber spot of both players (8.1 Fracture, spot resources).</summary>
    private static int Fractures(VCardEffectFixture fixture) =>
        fixture.State.Players.Sum(player => new[] { VCardRules.ActiveSpot(player.Id) }
            .Concat(Enumerable.Range(0, 4).Select(slot => VCardRules.BackstageSlot(player.Id, slot)))
            .Sum(spot => player.Resources[VCardTokens.SpotKey(VCardTokens.Fracture, spot)]));

    private static int MascotPairing(VCardEffectFixture fixture, PlayerId player) =>
        fixture.Rules.PowerLevelOf(fixture.State, player).ValueOf("MascotPairing");

    // ------------------------------------------------------------------ Shields

    [Fact]
    public void FireShieldAttachesOnlyToAFireVtAndTakesTheOpponentsElementalAdvantageAway()
    {
        var fixture = new VCardEffectFixture([FireShield, Fire], [Water]);
        var fire = fixture.Place(fixture.Me, Fire, VCardRules.ActiveSpot(fixture.Me));
        var water = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Water, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        // Water has Elemental Advantage over Fire (4.3.1.1, VD15): the opponent's Active VTuber (seat 1) gains +1.
        Assert.Equal(1, fixture.Rules.PowerLevelOf(fixture.State, fixture.Opponent).ValueOf("ElementalAdvantage"));

        // "Must be attached to a Fire VT": no offer names the Water VTuber, and a play naming it is refused.
        var shield = fixture.InHand(fixture.Me, FireShield);
        var offers = fixture.Rules.GetLegalActions(fixture.State, fixture.Me).Select(offer => offer.Action).OfType<PlayCardAction>()
            .Where(play => play.Card == shield).ToList();
        Assert.Empty(Assert.Single(offers).Targets); // the plain play: the Active (Fire) VTuber
        var onWater = fixture.Rules.Validate(fixture.State, new PlayCardAction { Card = shield, Player = fixture.Me, Targets = [water.Id] });
        Assert.False(onWater.Accepted);
        Assert.Equal("Fire Shield must be attached to a Fire VTuber.", onWater.Error);

        // On the Fire VTuber: "Your Opp's Active VT does not get elemental advantage from this VT".
        Assert.True(fixture.Play(fixture.Me, FireShield).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(fire.Id, fixture.Card(shield).AttachedTo);
        Assert.Equal(0, fixture.Rules.PowerLevelOf(fixture.State, fixture.Opponent).ValueOf("ElementalAdvantage"));
    }

    // ------------------------------------------------------------------ Corrupt

    [Fact]
    public void EvilBuffpupCorruptsTheMascotWhichThenPairsWithItAndWithoutAMascotNothingIsCorrupted()
    {
        // No Mascot: "This VT Corrupts your Mascot" has nothing to Corrupt.
        var bare = new VCardEffectFixture([EvilBuffpup], []);
        var lonely = bare.Place(bare.Me, EvilBuffpup, VCardRules.ActiveSpot(bare.Me));
        bare.Place(bare.Opponent, Fire, VCardRules.ActiveSpot(bare.Opponent));
        bare.ToMain(bare.Me);
        Assert.True(Lock(bare, lonely).Accepted);
        VCardQuestions.AnswerAll(bare.Engine);
        Assert.Equal(0, bare.Card(lonely.Id).CounterTotal(VCardTokens.Corrupt));

        // Pestonini is not Paired with Evil Buffpup (4.1.2.6b, another set); the Lock Corrupts it: the Mascot is Paired with
        // the Corrupted VTuber (8.1 Corrupt) and that VTuber gains +1 (4.1.2.6c).
        var fixture = new VCardEffectFixture([EvilBuffpup, Pestonini], []);
        var buffpup = fixture.Place(fixture.Me, EvilBuffpup, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Me, Pestonini, VCardRules.MascotSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.Equal(0, MascotPairing(fixture, fixture.Me));
        Assert.True(Lock(fixture, buffpup).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(1, fixture.Card(buffpup.Id).CounterTotal(VCardTokens.Corrupt));
        Assert.Equal(1, MascotPairing(fixture, fixture.Me));
        Assert.True(Logged(fixture, "Evil Buffpup Corrupts Me's Mascot."));
    }

    [Fact]
    public void GiwiFracturesOnlyAfterABackstageVtCorruptedTheMascot()
    {
        foreach (var fromBackstage in new[] { false, true })
        {
            var fixture = new VCardEffectFixture([EvilBuffpup, Pestonini, Giwi], []);
            var buffpup = fixture.Place(fixture.Me, EvilBuffpup,
                fromBackstage ? VCardRules.BackstageSlot(fixture.Me, 0) : VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, Water, fromBackstage ? VCardRules.ActiveSpot(fixture.Me) : VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Me, Pestonini, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Assert.True(Lock(fixture, buffpup).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(1, fixture.Card(buffpup.Id).CounterTotal(VCardTokens.Corrupt));

            // Giwi's Snap: "If a Backstage VT you control Corrupted your Mascot this turn, you may Fracture any VT spot."
            Assert.True(fixture.Play(fixture.Me, Giwi).Accepted);
            if (!fromBackstage)
            {
                Assert.Empty(fixture.State.PendingDecisions); // corrupted from the Active Spot: the condition does not hold
                continue;
            }

            fixture.Answer("yes");
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(1, Fractures(fixture));
        }
    }

    // ------------------------------------------------------------------ Havoc turn-long restrictions

    [Fact]
    public void ClumsyMimiStopsTheOpponentsSnapsOnTheirNextTurnAndWithoutItTheSnapTriggers()
    {
        foreach (var havoc in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(havoc ? [ClumsyMimi] : [], [BatsardCat]);
            var mine = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (havoc)
            {
                Assert.True(fixture.Play(fixture.Me, ClumsyMimi).Accepted);
                VCardQuestions.AnswerAll(fixture.Engine);
            }

            // The opponent's next turn: the Havoc fires at its very beginning; Batsard Cat's Snap would Decay Me's VTuber.
            fixture.ToMain(fixture.Opponent);
            Assert.Equal(havoc, Logged(fixture, "Clumsy Mimi: \"Your Opp. cannot trigger Snaps this turn\"."));
            Assert.True(fixture.Play(fixture.Opponent, BatsardCat).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(havoc, Logged(fixture, "Batsard Cat's Snap does not trigger."));
            Assert.Equal(havoc ? 0 : 1, fixture.Card(mine.Id).CounterTotal(VCardTokens.Decay));
        }
    }

    [Fact]
    public void FlufferCapsTheOpponentsDrawsOnTheirNextTurnAndWithoutItDiscardThreeDrawsTwo()
    {
        foreach (var havoc in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(havoc ? [Fluffer] : [], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (havoc)
            {
                Assert.True(fixture.Play(fixture.Me, Fluffer).Accepted);
                VCardQuestions.AnswerAll(fixture.Engine);
            }

            // The opponent's turn: the Draw Phase drew one; "cannot draw more than 2 cards this turn" leaves one more.
            fixture.ToMain(fixture.Opponent);
            var hand = fixture.Hand(fixture.Opponent).Count;
            Assert.True(fixture.Engine.Submit(new TakeSpecialAction { PermissionId = VCardRules.DiscardThreeDrawTwoId, Player = fixture.Opponent }).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(hand - 3 + (havoc ? 1 : 2), fixture.Hand(fixture.Opponent).Count);
            Assert.Equal(havoc, Logged(fixture, "Them cannot draw more cards this turn."));
        }
    }

    [Fact]
    public void NihmuneKeepsAlliesOffTheOpponentsActiveVtButNotOffTheirBackstage()
    {
        var fixture = new VCardEffectFixture([Nihmune], [CriticalCondition]);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var theirBack = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, Nihmune).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine); // no Mana: the Invoke(1) Havoc is not paid

        fixture.ToMain(fixture.Opponent);
        var ally = fixture.InHand(fixture.Opponent, CriticalCondition);
        var onActive = fixture.Rules.Validate(fixture.State, new PlayCardAction { Card = ally, Player = fixture.Opponent });
        Assert.False(onActive.Accepted);
        Assert.Equal("An effect stops this player from attaching Allies to their Active VTuber this turn.", onActive.Error);
        var offers = fixture.Rules.GetLegalActions(fixture.State, fixture.Opponent).Select(offer => offer.Action).OfType<PlayCardAction>()
            .Where(play => play.Card == ally).ToList();
        Assert.Equal(new[] { theirBack.Id }, Assert.Single(offers).Targets);

        // The Backstage VTuber still takes it (the unpaid Invoke(1) did not forbid every VTuber).
        Assert.True(fixture.Engine.Submit(offers[0]).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(theirBack.Id, fixture.Card(ally).AttachedTo);
    }

    [Fact]
    public void DarkBradleyMakesTheOpponentsEvolutionDrawOneMoreAndWithoutItOne()
    {
        foreach (var havoc in new[] { true, false })
        {
            var theirs = new List<string> { Trickywi8 };
            theirs.AddRange(Enumerable.Repeat(Fire, 6));
            theirs.Add(Trickywi9); // drawn in their Draw Phase
            var fixture = new VCardEffectFixture(havoc ? [DarkBradley] : [], theirs);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Trickywi8, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (havoc)
            {
                Assert.True(fixture.Play(fixture.Me, DarkBradley).Accepted);
                VCardQuestions.AnswerAll(fixture.Engine); // "Your Opp. discards 2 cards from their hand"
            }

            fixture.ToMain(fixture.Opponent);
            var hand = fixture.Hand(fixture.Opponent).Count;
            Assert.True(fixture.Play(fixture.Opponent, Trickywi9).Accepted); // PL8 to PL9: one card (4.1.1.5b), one more with the Havoc
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(hand - 1 + (havoc ? 2 : 1), fixture.Hand(fixture.Opponent).Count);
        }
    }

    [Fact]
    public void GoroSilencesTheOpponentsPassivesOnlyWhenAStatusWasAppliedBeforeIt()
    {
        foreach (var status in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Coqui, Goro], [Toany, CrystalCove]);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var coqui = fixture.Place(fixture.Me, Coqui, VCardRules.BackstageSlot(fixture.Me, 0));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.Place(fixture.Opponent, Toany, VCardRules.MascotSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (status)
            {
                Assert.True(Lock(fixture, coqui).Accepted); // "Decay 1 Opp's VT by 1": a status effect applied this turn
                VCardQuestions.AnswerAll(fixture.Engine);
            }

            // "If you applied a status effect this turn, Havoc: ..." - the condition is read now, on Me's turn.
            Assert.True(fixture.Play(fixture.Me, Goro).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);

            // The opponent's turn: playing a World would make Toany "Feed a VT you control".
            fixture.ToMain(fixture.Opponent);
            Assert.True(fixture.Play(fixture.Opponent, CrystalCove).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(status ? 0 : 1, fixture.Card(theirs.Id).CounterTotal(VCardTokens.Food));
        }
    }
}
