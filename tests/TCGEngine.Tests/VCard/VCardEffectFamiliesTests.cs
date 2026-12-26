// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The rules and reader families of rules version 9, each run through <see cref="MatchEngine"/> with real catalogue
/// cards and submitted actions, each with a case where it must not happen; questions are answered in the test.
/// </summary>
public sealed class VCardEffectFamiliesTests
{
    private const string OrcaPup = "vcard:rs-134";       // Mascot (Water) Snap: Submerge 1 Opp's VT.
    private const string BatsardCat = "vcard:rs-141";    // Mascot (Grass) Snap: Decay 1 Opp's VT by 1.
    private const string Elly = "vcard:aw-145";          // Vt Lock: Reveal the top 3 cards of your deck, you may discard any Supports ...
    private const string DoubleDown = "vcard:rs-188";    // Support Boost: +1 PL to 2 of your VT's.
    private const string PressYourLuck = "vcard:aw-228"; // Support Boost: Crit(2): ...
    private const string Glowstick = "vcard:aw-184";     // Mascot Echo: Coin Pile. You may spend 1 Coin. If you do, +1 PL to a Backstage VT.
    private const string CoinRancid = "vcard:fp-133";    // Mascot Lock: You may spend up to 4 Coins. For every 2 Coins spent this way, Generate(1).
    private const string SquChan = "vcard:dc-229";       // Vt Lock: Invoke(1): -1 PL to this VT. +1 PL to 3 Backstage VT's you control.
    private const string Buffpup = "vcard:aw-129";       // Vt Lock: Fuel: Search your deck for an Ally or Mascot.
    private const string FireShield = "vcard:rs-169";    // Support Ally (text refused)
    private const string Spite = "vcard:aw-029";         // Vt Lock: Low Tide: +1 PL to this VT for each PL8 VT in your discard pile. ...
    private const string Laimu = "vcard:aw-017";         // Vt Passive: Coastline: -1 PL to VT's affected by a status effect.
    private const string Yenko = "vcard:aw-033";         // Vt Passive: +1 PL to this VT for each Water VT with Tide on your Backstage.
    private const string Nyanners = "vcard:rs-019";      // Vt (Water) Lock with "Low Tide:" and "High Tide:"
    private const string Porcelainmaid = "vcard:aw-109"; // Vt Passive: After you evolve a VT to a PL10 VT, Decay 1 of your Opp's VT's by 1.
    private const string Monarch8 = "vcard:rs-001";
    private const string Monarch9 = "vcard:rs-002";
    private const string Monarch10 = "vcard:rs-003";
    private const string Nanoless = "vcard:aw-157";      // Vt Passive: Erupt: Look at the top 3 cards of your deck, you may draw 1 ...
    private const string Milky8 = "vcard:aw-101";        // Vt Passive: Bloom: Feed a VT you control.
    private const string Milky9 = "vcard:aw-102";
    private const string Silvervale = "vcard:aw-161";    // Vt Snap: Your Opp. chooses to either ... or -1 PL to 2 of their VT's.
    private const string FroggyLoch = "vcard:rs-013";    // Vt Snap: Submerge an Opp's VT.
    private const string Nanomono = "vcard:rs-165";      // Mascot Snap: Coin Pile. Look at the top card of your Opp's deck.
    private const string Vexoria = "vcard:aw-169";
    private const string Goro = "vcard:rs-133";          // Mascot Snap: Discard a card from your hand. Undertow 1.
    private const string Hannah = "vcard:aw-013";        // Vt Passive: When you Undertow an Opp's VT, -1 PL to that VT.
    private const string LockMascot = "vcard:rs-128";    // Mascot Lock (Pestonini)

    private static ActivateAbilityAction LockOf(VCardEffectFixture fixture, CardInstance card) =>
        new() { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = card.Controller };

    private static ZoneId Graveyard(PlayerId player) => ZoneId.Of(ZoneKind.Graveyard, player);

    private static ZoneId Library(PlayerId player) => ZoneId.Of(ZoneKind.Library, player);

    private static ZoneId Attached(PlayerId player) => ZoneId.OfSlot(ZoneKind.AttachedSupport, player, 0);

    // ------------------------------------------------------------------ 4.1.2.3 / 4.1.2.4

    [Fact]
    public void ASecondMascotReplacesTheActiveOneAndOnlyOneMascotMayBePlayedPerTurn()
    {
        var fixture = new VCardEffectFixture([OrcaPup, BatsardCat, BatsardCat, BatsardCat], []);
        var old = fixture.Place(fixture.Me, BatsardCat, VCardRules.MascotSpot(fixture.Me));
        fixture.ToMain(fixture.Me);

        // 4.1.2.3: the Active Mascot is discarded and the new one becomes the Active Mascot.
        Assert.True(fixture.Play(fixture.Me, OrcaPup).Accepted);
        var spot = Assert.Single(fixture.Zone(VCardRules.MascotSpot(fixture.Me)));
        Assert.Equal(OrcaPup, fixture.State.Cards.GetDefinition(spot).Id);
        Assert.Equal(ZoneKind.Graveyard, old.Zone.Kind);

        // 4.1.2.4: one Mascot per turn - the second one this turn is refused and not offered.
        var second = fixture.Play(fixture.Me, BatsardCat);
        Assert.False(second.Accepted);
        Assert.Contains("4.1.2.4", second.Error);
        Assert.DoesNotContain(fixture.Rules.GetLegalActions(fixture.State, fixture.Me),
            offer => offer.Action is PlayCardAction play && fixture.State.Cards.GetDefinition(play.Card).Id == BatsardCat);

        // The next turn of the same player it may replace again.
        fixture.Engine.Submit(new PassPriorityAction { Player = fixture.Me });
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, BatsardCat).Accepted);
        Assert.Equal(BatsardCat, fixture.State.Cards.GetDefinition(Assert.Single(fixture.Zone(VCardRules.MascotSpot(fixture.Me)))).Id);
    }

    [Fact]
    public void TheBotReplacesAMascotOnlyWhenTheNewOneIsWorthMore()
    {
        // Worth it: the Active VTuber is Water, the Mascot in play is Grass, a Water Mascot is in hand (+1 PL, 4.1.2.5).
        var better = new VCardEffectFixture([OrcaPup, BatsardCat], []);
        better.Place(better.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(better.Me));
        better.Place(better.Me, BatsardCat, VCardRules.MascotSpot(better.Me));
        better.ToMain(better.Me);
        var chosen = new VCardBot(seed: 1).DecideAction(better.Engine.ViewFor(better.Me));
        var play = Assert.IsType<PlayCardAction>(chosen);
        Assert.Equal(OrcaPup, better.State.Cards.GetDefinition(play.Card).Id);

        // Not worth it: the Mascot in play already matches the Active VTuber; the Grass one would only discard it.
        var worse = new VCardEffectFixture([BatsardCat, OrcaPup], []);
        worse.Place(worse.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(worse.Me));
        worse.Place(worse.Me, OrcaPup, VCardRules.MascotSpot(worse.Me));
        worse.ToMain(worse.Me);
        var legal = worse.Rules.GetLegalActions(worse.State, worse.Me);
        Assert.Contains(legal, offer => offer.Action is PlayCardAction p && worse.State.Cards.GetDefinition(p.Card).Id == BatsardCat);
        var pick = new VCardBot(seed: 1).DecideAction(worse.Engine.ViewFor(worse.Me));
        Assert.False(pick is PlayCardAction p2 && worse.State.Cards.GetDefinition(p2.Card).Id == BatsardCat, "The bot discarded a matching Mascot.");
    }

    // ------------------------------------------------------------------ reveal the top N

    private static VCardEffectFixture EllyFixture(out CardInstance elly)
    {
        // Hand (7), the first draw, then the three cards Elly reveals: a Support, a VTuber, a Support.
        var fixture = new VCardEffectFixture(
        [
            Elly, VCardEffectFixture.WaterFiller, VCardEffectFixture.WaterFiller, VCardEffectFixture.WaterFiller,
            VCardEffectFixture.WaterFiller, VCardEffectFixture.WaterFiller, VCardEffectFixture.WaterFiller,
            VCardEffectFixture.WaterFiller, DoubleDown, Monarch8, PressYourLuck,
        ], []);
        elly = fixture.Place(fixture.Me, Elly, VCardRules.ActiveSpot(fixture.Me));
        fixture.ToMain(fixture.Me);
        return fixture;
    }

    [Fact]
    public void RevealingTheTopCardsPlacesThemWhereTheTextSaysAndCountsTheDiscardedSupports()
    {
        var fixture = EllyFixture(out var elly);
        var top = fixture.Zone(Library(fixture.Me)).Take(3).ToList();
        Assert.True(fixture.Engine.Submit(LockOf(fixture, elly)).Accepted);

        // "you may discard any Supports you revealed this way": only the two Supports are offered, none required.
        var question = fixture.Question();
        Assert.Equal(DecisionKind.ChooseCard, question.Kind);
        Assert.Equal(0, question.MinSelections);
        Assert.Equal([$"card:{top[0].Value}", $"card:{top[2].Value}"], question.Options.Select(option => option.Id));
        fixture.Answer($"card:{top[0].Value}", $"card:{top[2].Value}");

        // "+1 PL to your Active VT for each Support you discarded", and the VTuber went to the bottom.
        Assert.Equal(2, fixture.PowerLevel(elly));
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(top[0]).Zone.Kind);
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(top[2]).Zone.Kind);
        Assert.Equal(top[1], fixture.Zone(Library(fixture.Me)).Last());

        // Discarding none: no PL, and all three go to the bottom.
        var none = EllyFixture(out var other);
        var revealed = none.Zone(Library(none.Me)).Take(3).ToList();
        Assert.True(none.Engine.Submit(LockOf(none, other)).Accepted);
        none.Answer();
        Assert.Equal(0, none.PowerLevel(other));
        Assert.Equal(revealed.Select(id => id.Value).Order(), none.Zone(Library(none.Me)).TakeLast(3).Select(id => id.Value).Order());
    }

    // ------------------------------------------------------------------ Coins

    [Fact]
    public void CoinsComeFromCoinPileAreSpentByChoiceAndAreDiscardedAtTheEndOfTheAfterCombatPhase()
    {
        var fixture = new VCardEffectFixture([Glowstick], []);
        // 1.1.0.5 (rules version 10): a Backstage VTuber moves up into an empty Active Spot, so the Active Spot is filled.
        fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        var backstage = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, Glowstick).Accepted);
        var question = fixture.Question();
        Assert.Equal(DecisionKind.YesNo, question.Kind);
        Assert.Equal(1, fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins]);
        fixture.Answer("yes");
        Assert.Equal(0, fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins]);
        Assert.Equal(1, fixture.PowerLevel(backstage));

        // Declined: the Coin stays, no PL - and Coins are discarded at the end of the After Combat Phase (8.1).
        var declined = new VCardEffectFixture([Glowstick], []);
        declined.Place(declined.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(declined.Me));
        var kept = declined.Place(declined.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(declined.Me, 0));
        declined.ToMain(declined.Me);
        Assert.True(declined.Play(declined.Me, Glowstick).Accepted);
        declined.Answer("no");
        Assert.Equal(1, declined.State.Player(declined.Me).Resources[VCardTokens.Coins]);
        Assert.Equal(0, declined.PowerLevel(kept));
        declined.PassUntil(() => declined.State.TurnNumber == 1 + 2 * VCardFormat.Standard.TurnsPerRound, "the second round");
        Assert.Equal(0, declined.State.Player(declined.Me).Resources[VCardTokens.Coins]);
    }

    // ------------------------------------------------------------------ Mana: Generate and Invoke

    private static VCardEffectFixture SquChanFixture(out CardInstance squChan, out List<CardInstance> backstage)
    {
        var fixture = new VCardEffectFixture([SquChan, CoinRancid], []);
        squChan = fixture.Place(fixture.Me, SquChan, VCardRules.ActiveSpot(fixture.Me));
        backstage = Enumerable.Range(0, 3)
            .Select(slot => fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, slot)))
            .ToList();
        fixture.Place(fixture.Me, CoinRancid, VCardRules.MascotSpot(fixture.Me));
        fixture.ToMain(fixture.Me);
        return fixture;
    }

    [Fact]
    public void GenerateGivesManaThatInvokeSpendsAndAnUnpaidInvokeSkipsItsWholeEffect()
    {
        // No Mana: "Invoke(1):" cannot trigger, and the sentence that continues it (+1 PL to 3 Backstage VT's) neither.
        var unpaid = SquChanFixture(out var poor, out var poorBackstage);
        Assert.True(unpaid.Engine.Submit(LockOf(unpaid, poor)).Accepted);
        Assert.Empty(unpaid.State.PendingDecisions);
        Assert.Equal(0, unpaid.PowerLevel(poor));
        Assert.All(poorBackstage, vt => Assert.Equal(0, unpaid.PowerLevel(vt)));

        // Four Coins spent through the Lock Mascot: "For every 2 Coins spent this way, Generate(1)" - 2 Mana.
        var fixture = SquChanFixture(out var squChan, out var backstage);
        fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Coins, 4);
        var mascot = fixture.Card(Assert.Single(fixture.Zone(VCardRules.MascotSpot(fixture.Me))));
        Assert.True(fixture.Engine.Submit(LockOf(fixture, mascot)).Accepted);
        var amount = fixture.Question();
        Assert.Equal(DecisionKind.ChooseAmount, amount.Kind);
        fixture.Answer("coins:4");
        Assert.Equal(2, fixture.State.Player(fixture.Me).Resources[VCardTokens.Mana]);

        // Invoke(1) asks, spends one Mana, and runs both sentences.
        Assert.True(fixture.Engine.Submit(LockOf(fixture, squChan)).Accepted);
        Assert.Equal(DecisionKind.YesNo, fixture.Question().Kind);
        fixture.Answer("yes");
        Assert.Equal(1, fixture.State.Player(fixture.Me).Resources[VCardTokens.Mana]);
        Assert.Equal(-1, fixture.PowerLevel(squChan));
        Assert.All(backstage, vt => Assert.Equal(1, fixture.PowerLevel(vt)));

        // 8.3.14.3: unspent Mana is lost at the end of the turn it was Generated on.
        fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent, "the opponent's turn");
        Assert.Equal(0, fixture.State.Player(fixture.Me).Resources[VCardTokens.Mana]);
    }

    // ------------------------------------------------------------------ Fuel

    [Fact]
    public void FuelDiscardsAnAttachedAllyToTriggerAndCannotTriggerWithoutOne()
    {
        var without = new VCardEffectFixture([Buffpup], []);
        var bare = without.Place(without.Me, Buffpup, VCardRules.ActiveSpot(without.Me));
        without.ToMain(without.Me);
        var hand = without.Hand(without.Me).Count;
        Assert.True(without.Engine.Submit(LockOf(without, bare)).Accepted);
        Assert.Empty(without.State.PendingDecisions);
        Assert.Equal(hand, without.Hand(without.Me).Count);

        // With an attached Ally: asked, the Ally is discarded, the search draws the one Mascot in the deck.
        var list = Enumerable.Repeat(VCardEffectFixture.WaterFiller, 12).ToList();
        list[0] = Buffpup;
        list[1] = FireShield;
        list[11] = BatsardCat;
        var fixture = new VCardEffectFixture(list, []);
        var buffpup = fixture.Place(fixture.Me, Buffpup, VCardRules.ActiveSpot(fixture.Me));
        var ally = fixture.Place(fixture.Me, FireShield, Attached(fixture.Me));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Engine.Submit(LockOf(fixture, buffpup)).Accepted);
        Assert.Equal(DecisionKind.YesNo, fixture.Question().Kind);
        fixture.Answer("yes");
        Assert.Equal(ZoneKind.Graveyard, ally.Zone.Kind);
        Assert.Contains(fixture.Hand(fixture.Me), id => fixture.State.Cards.GetDefinition(id).Id == BatsardCat);
    }

    // ------------------------------------------------------------------ "for each"

    [Fact]
    public void AForEachCountReadsTheDiscardPileWhenTheEffectResolves()
    {
        var fixture = new VCardEffectFixture([Spite], []);
        var spite = fixture.Place(fixture.Me, Spite, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, Graveyard(fixture.Me));
        fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, Graveyard(fixture.Me));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Engine.Submit(LockOf(fixture, spite)).Accepted);
        Assert.Equal(2, fixture.PowerLevel(spite)); // Low Tide, two PL8 VTuber in the discard pile

        var empty = new VCardEffectFixture([Spite], []);
        var alone = empty.Place(empty.Me, Spite, VCardRules.ActiveSpot(empty.Me));
        empty.ToMain(empty.Me);
        Assert.True(empty.Engine.Submit(LockOf(empty, alone)).Accepted);
        Assert.Equal(0, empty.PowerLevel(alone));
        Assert.Empty(empty.State.PendingDecisions);
    }

    // ------------------------------------------------------------------ Passive statics (4.4.1.5)

    [Fact]
    public void AConditionalOngoingPassiveCountsWhileItsKeywordHoldsAndNotOtherwise()
    {
        // Coastline: Laimu on the Backstage gives -1 PL to every VTuber with a status effect - the opponent's Decayed one.
        var fixture = new VCardEffectFixture([Laimu], []);
        fixture.Place(fixture.Me, Laimu, VCardRules.BackstageSlot(fixture.Me, 0));
        var theirs = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        theirs.Counters.Add(new Counter(VCardTokens.Decay, 1));
        Assert.Equal(-1, fixture.Rules.PowerLevelOf(fixture.State, fixture.Opponent).ValueOf("Passives"));

        // Laimu in the Active Spot: Coastline does not hold.
        var active = new VCardEffectFixture([Laimu], []);
        active.Place(active.Me, Laimu, VCardRules.ActiveSpot(active.Me));
        var decayed = active.Place(active.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(active.Opponent));
        decayed.Counters.Add(new Counter(VCardTokens.Decay, 1));
        Assert.Equal(0, active.Rules.PowerLevelOf(active.State, active.Opponent).ValueOf("Passives"));
    }

    [Fact]
    public void AKeywordCountMeansCardsThatHaveTheKeywordNotCardsThatMentionIt()
    {
        // Yenko: "+1 PL to this VT for each Water VT with Tide on your Backstage." Yenko names Tide but has none.
        var fixture = new VCardEffectFixture([Yenko, Nyanners], []);
        var yenko = fixture.Place(fixture.Me, Yenko, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        Assert.Equal(8, fixture.Rules.GetCardStatsForView(fixture.State, yenko)?.Power);

        // Nyanners prints "Low Tide:" - it counts.
        fixture.Place(fixture.Me, Nyanners, VCardRules.BackstageSlot(fixture.Me, 1));
        Assert.Equal(9, fixture.Rules.GetCardStatsForView(fixture.State, yenko)?.Power);
    }

    // ------------------------------------------------------------------ evolution triggers, Bloom, Erupt

    [Fact]
    public void AnEvolutionPassiveTriggersForTheLevelItNamesOnly()
    {
        var fixture = new VCardEffectFixture([Monarch10, Porcelainmaid, Monarch9], []);
        fixture.Place(fixture.Me, Porcelainmaid, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Me, Monarch9, VCardRules.ActiveSpot(fixture.Me));
        var theirs = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, Monarch10).Accepted);
        Assert.Equal(1, theirs.CounterTotal(VCardTokens.Decay));

        var nine = new VCardEffectFixture([Monarch9, Porcelainmaid, Monarch8], []);
        nine.Place(nine.Me, Porcelainmaid, VCardRules.BackstageSlot(nine.Me, 0));
        nine.Place(nine.Me, Monarch8, VCardRules.ActiveSpot(nine.Me));
        var untouched = nine.Place(nine.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(nine.Opponent));
        nine.ToMain(nine.Me);
        Assert.True(nine.Play(nine.Me, Monarch9).Accepted);
        Assert.Equal(0, untouched.CounterTotal(VCardTokens.Decay));
    }

    [Fact]
    public void BloomTriggersWhenTheVtWithBloomEvolvesAndFeedsAnotherVt()
    {
        var fixture = new VCardEffectFixture([Milky9, Milky8], []);
        fixture.Place(fixture.Me, Milky8, VCardRules.ActiveSpot(fixture.Me));
        var other = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, Milky9).Accepted);
        Assert.Equal(1, other.CounterTotal(VCardTokens.Food));

        // Alone, Milky cannot Feed itself (8.1 Feed): nothing gets Food.
        var alone = new VCardEffectFixture([Milky9, Milky8], []);
        var milky = alone.Place(alone.Me, Milky8, VCardRules.ActiveSpot(alone.Me));
        alone.ToMain(alone.Me);
        Assert.True(alone.Play(alone.Me, Milky9).Accepted);
        Assert.DoesNotContain(alone.State.Cards.All(), card => card.CounterTotal(VCardTokens.Food) > 0);
    }

    [Fact]
    public void EruptTriggersWhenTheCardIsDrawnAndNotWhenItIsPlayed()
    {
        // Nanoless is the first draw; the three cards under it are what it looks at.
        var list = Enumerable.Repeat(VCardEffectFixture.WaterFiller, 7).ToList();
        list.AddRange([Nanoless, DoubleDown, Monarch8, PressYourLuck]);
        var fixture = new VCardEffectFixture(list, []);
        var under = fixture.Zone(Library(fixture.Me)).Skip(1).Take(3).ToList();

        for (var guard = 0; guard < 10 && fixture.State.PendingDecisions.Count == 0; guard++)
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.ActivePlayer }).Accepted);

        var question = fixture.Question();
        Assert.Contains("Nanoless", question.Prompt);
        Assert.Equal(under.Select(id => $"card:{id.Value}"), question.Options.Select(option => option.Id));
        fixture.Answer($"card:{under[1].Value}");
        Assert.Contains(under[1], fixture.Hand(fixture.Me));
        Assert.Equal([under[0], under[2]], fixture.Zone(Library(fixture.Me)).TakeLast(2));

        // Played from hand, Erupt does not trigger again (8.1 Erupt).
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, Nanoless).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
    }

    // ------------------------------------------------------------------ the opponent chooses

    [Fact]
    public void TheOpponentChoosesBetweenTwoEffectsAndThePickedOneRuns()
    {
        VCardEffectFixture Board(out CardInstance active, out CardInstance backstage)
        {
            var fixture = new VCardEffectFixture([Silvervale], []);
            active = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
            backstage = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(fixture.Opponent, 0));
            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Play(fixture.Me, Silvervale).Accepted);
            var question = fixture.Question();
            Assert.Equal(fixture.Opponent, question.Player);
            Assert.Equal(DecisionKind.ChooseOne, question.Kind);
            return fixture;
        }

        // "-1 PL to 2 of their VT's": the opponent's two VTubers.
        var lower = Board(out var active, out var backstage);
        lower.Answer("choice:1");
        Assert.Equal(-1, lower.PowerLevel(active));
        Assert.Equal(-1, lower.PowerLevel(backstage));

        // "discard the top card of their deck and 1 card from their hand": the opponent picks the hand card - and the
        // bot answers its own question through DecideAction (the lesson screen and a test host only call that).
        var discard = Board(out var untouched, out _);
        var graveyard = discard.Zone(Graveyard(discard.Opponent)).Count;
        discard.Answer("choice:0");
        Assert.Equal(DecisionKind.ChooseCard, discard.Question().Kind);
        var answer = new VCardBot(seed: 2).DecideAction(discard.Engine.ViewFor(discard.Opponent));
        Assert.IsType<ApplyDecisionAction>(answer);
        Assert.True(discard.Engine.Submit(answer!).Accepted);
        Assert.Equal(graveyard + 2, discard.Zone(Graveyard(discard.Opponent)).Count);
        Assert.Equal(0, discard.PowerLevel(untouched));
        Assert.Empty(discard.State.PendingDecisions);
    }

    // ------------------------------------------------------------------ Submerge, look, Undertow

    [Fact]
    public void SubmergeDiscardsTheAlliesOfTheVtAndKeepsNewOnesOff()
    {
        var fixture = new VCardEffectFixture([FroggyLoch], [FireShield, FireShield]);
        fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        var ally = fixture.Place(fixture.Opponent, FireShield, Attached(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, FroggyLoch).Accepted);
        Assert.Equal(ZoneKind.Graveyard, ally.Zone.Kind);

        fixture.Engine.Submit(new PassPriorityAction { Player = fixture.Me });
        fixture.ToMain(fixture.Opponent);
        var refused = fixture.Play(fixture.Opponent, FireShield);
        Assert.False(refused.Accepted);
        Assert.Contains("Submerge", refused.Error);
    }

    [Fact]
    public void LookingAtTheOpponentsTopCardShowsItToTheLookerOnly()
    {
        var theirs = Enumerable.Repeat(VCardEffectFixture.FireFiller, 7).Append(Vexoria).ToList();
        var fixture = new VCardEffectFixture([Nanomono], theirs);
        fixture.ToMain(fixture.Me);
        var library = fixture.Zone(Library(fixture.Opponent));
        Assert.True(fixture.Play(fixture.Me, Nanomono).Accepted);

        var question = fixture.Question();
        Assert.Equal(fixture.Me, question.Player);
        Assert.Contains("Vexoria the Sun Eater", question.Prompt);
        Assert.Empty(fixture.Engine.ViewFor(fixture.Opponent).PendingDecisions);
        fixture.Answer("ok");
        Assert.Equal(1, fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins]);
        Assert.Equal(library, fixture.Zone(Library(fixture.Opponent)));
    }

    [Fact]
    public void AnUndertowPassiveTriggersForAnUndertowedVtOnly()
    {
        VCardEffectFixture Board(out CardInstance vt, out CardInstance mascot)
        {
            var fixture = new VCardEffectFixture([Goro, Hannah], [LockMascot]);
            fixture.Place(fixture.Me, Hannah, VCardRules.BackstageSlot(fixture.Me, 0));
            vt = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
            mascot = fixture.Place(fixture.Opponent, LockMascot, VCardRules.MascotSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Play(fixture.Me, Goro).Accepted);
            fixture.Answer(fixture.Question().Options[0].Id); // "Discard a card from your hand."
            Assert.Equal(DecisionKind.ChooseTarget, fixture.Question().Kind); // Undertow 1: the VTuber or the Mascot
            return fixture;
        }

        var onVt = Board(out var vt, out _);
        onVt.Answer(VCardEffectFixture.Option(vt));
        Assert.True(vt.IsTapped);
        Assert.Equal(-1, onVt.PowerLevel(vt)); // Captain Hannah: "-1 PL to that VT"

        var onMascot = Board(out var spared, out var mascot);
        onMascot.Answer(VCardEffectFixture.Option(mascot));
        Assert.True(mascot.IsTapped);
        Assert.False(spared.IsTapped);
        Assert.Equal(0, onMascot.PowerLevel(spared));
    }
}
