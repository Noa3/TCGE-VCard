// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223 (choices5), the lead's readings: the cards they settled, Locks on Allies of Backstage VTubers (4.4.2.5), and
/// a look only the opponent takes - each on a real card in a real <see cref="MatchEngine"/>, with the case where nothing may
/// happen.
/// </summary>
public sealed class VCardEffectChoices5LeadTests
{
    private const string Boris = "vcard:dc-092";        // Reveal the top 2 ... Your Opp. may discard any number of them. For each ..., draw the rest.
    private const string Spike = "vcard:dc-044";        // Ash Self 16. Crit(3): If 2 or more succeed, draw the top 2 cards of your discard pile. Otherwise, ...
    private const string Whisper = "vcard:dc-052";      // Discard the top 2 of your Opp's deck. Your Opp. may search their discard pile for 1 card and return it ...
    private const string Limon = "vcard:fp-081";        // If your Opp. has 6 or less cards in their hand, reveal ..., discard 1 ... and return the other to their deck.
    private const string Trickster = "vcard:aw-084";    // Circuit: You may return a VT you control with Lock to your deck.
    private const string ForestOllie = "vcard:aw-116";  // If your Opp. has 6 or more cards in their hand, choose one at random to return to their deck. Draw 1 card.
    private const string Benson = "vcard:aw-200";       // Lock: You may spend any number of Coins. For every 3 Coins ..., +1 PL ... and put 1 Mascot ...
    private const string GxAura = "vcard:dc-061";       // Jolt: If your Opp. has an empty spot on their Backstage, -1 PL to all VT's adjacent to that spot.
    private const string Crelly8 = "vcard:fp-042";      // Bloom: Reveal the top card ... You may add it to your hand or return it to the bottom ... and draw 1 card.
    private const string Crelly9 = "vcard:fp-043";
    private const string Bao = "vcard:fp-194";          // Lock: +1 PL to the VT you control with the most attached Allies. ...
    private const string Yakimono = "vcard:aw-160";     // If the Active World is Fire, discard either 1 card from your Opp's hand or the top of their deck.
    private const string GigaGamblin = "vcard:aw-144";  // Ash Opp. 12. Your Opp. looks at the top two cards of their deck, discards one and puts the other on the bottom ...
    private const string WildRide = "vcard:fp-257";     // Ally: Lock: +1 PL to this VT for each adjacent VT with an attached Ally.
    private const string BardsFavor = "vcard:dc-271";   // Ally: Lock: If this VT has Snap, +1 PL to VT's adjacent to this VT that are Unlocked.
    private const string Goro = "vcard:rs-133";         // Mascot Snap: Discard a card from your hand. Undertow 1.
    private const string Haze = "vcard:rs-158";         // Mascot Snap: Circuit: You and your Opp. Unlock a card.
    private const string QuinnBenet = "vcard:rs-088";   // Electric PL8 printing Positive: and Negative: - for Circuit
    private const string CriticalCondition = "vcard:aw-245"; // Ally: +1 PL. Lock: If you have less Points than your Opp., +1 PL to a Backstage VT.
    private const string Pestonini = "vcard:rs-128";    // a Mascot
    private const string FireWorld = "vcard:aw-219";    // Crimson Festival
    private const string Water = VCardEffectFixture.WaterFiller; // FoxyReine: Snap (no Lock)
    private const string Fire = VCardEffectFixture.FireFiller;   // Layna: Lock

    private static ZoneId Library(PlayerId player) => ZoneId.Of(ZoneKind.Library, player);

    private static ZoneId Pile(PlayerId player) => ZoneId.Of(ZoneKind.Graveyard, player);

    private static ActivateAbilityAction LockOf(CardInstance card) =>
        new() { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = card.Controller };

    /// <summary>Puts an Ally onto a VTuber - fixture setup: the attachment zone of its spot (Active 0, Backstage k at 1 + k).</summary>
    private static CardInstance Attach(VCardEffectFixture fixture, PlayerId player, string ally, CardInstance host)
    {
        var slot = host.Zone.Kind == ZoneKind.ActiveSpot ? 0 : host.Zone.Slot + 1;
        var zone = ZoneId.OfSlot(ZoneKind.AttachedSupport, player, slot);
        if (!fixture.State.TryGetZone(zone, out _))
            fixture.State.RegisterZone(zone);
        var card = fixture.Place(player, ally, zone);
        card.AttachedTo = host.Id;
        return card;
    }

    private static CardInstance OnTop(VCardEffectFixture fixture, PlayerId player, string cardId)
    {
        var library = fixture.State.Zone(Library(player));
        var id = library.Order.Last(candidate => fixture.State.Cards.GetDefinition(candidate).Id == cardId);
        library.Remove(id);
        library.InsertAtTop(id);
        return fixture.Card(id);
    }

    private static void FillPile(VCardEffectFixture fixture, PlayerId player, string filler, int count)
    {
        for (var index = 0; index < count; index++)
            fixture.Place(player, filler, Pile(player));
    }

    private static List<string> Deep(string filler, params string[] cards) => Enumerable.Repeat(filler, 10).Concat(cards).ToList();

    private static DecisionRequest RoundTrip(VCardEffectFixture fixture)
    {
        var question = fixture.Question();
        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
        Assert.Equal(question.Id, fixture.Question().Id);
        return fixture.Question();
    }

    // ------------------------------------------------------------------------------------------ Lock on Backstage Allies

    [Fact]
    public void AnAllyWithLockOnABackstageVtCanBeLockedAndUnlocksAfterCombat()
    {
        var fixture = new VCardEffectFixture([CriticalCondition, Fire], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var back = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        var layna = fixture.Place(fixture.Me, Fire, VCardRules.BackstageSlot(fixture.Me, 1)); // a VTuber with Lock: the control
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var ally = Attach(fixture, fixture.Me, CriticalCondition, back);
        fixture.ToMain(fixture.Me);

        Assert.Contains(fixture.Engine.ViewFor(fixture.Me).LegalActions, offer => offer.Action is ActivateAbilityAction { } lockAction && lockAction.Card == ally.Id);
        Assert.True(fixture.Engine.Submit(LockOf(ally)).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.True(fixture.Card(ally.Id).IsTapped);

        Assert.True(fixture.Engine.Submit(LockOf(layna)).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        fixture.PassUntil(() => !fixture.Card(layna.Id).IsTapped, "the After Combat Phase's Unlock (4.4.2.6)");
        Assert.False(fixture.Card(ally.Id).IsTapped); // 4.4.2.6
    }

    [Fact]
    public void UndertowCanForceAnOpponentsBackstageAllyWithLock()
    {
        foreach (var allied in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Goro], [CriticalCondition, Water, Water]);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Water, VCardRules.ActiveSpot(fixture.Opponent));
            var back = fixture.Place(fixture.Opponent, Water, VCardRules.BackstageSlot(fixture.Opponent, 0));
            var ally = allied ? Attach(fixture, fixture.Opponent, CriticalCondition, back) : null;
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Goro).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            if (ally is not null)
                Assert.True(fixture.Card(ally.Id).IsTapped);
            Assert.False(fixture.Card(back.Id).IsTapped); // a VTuber without Lock cannot be Undertowed
        }
    }

    [Fact]
    public void AnUnlockReachesALockedAllyOnABackstageVt()
    {
        var fixture = new VCardEffectFixture([Haze, QuinnBenet, QuinnBenet, CriticalCondition], []);
        fixture.Place(fixture.Me, QuinnBenet, VCardRules.ActiveSpot(fixture.Me));
        var back = fixture.Place(fixture.Me, QuinnBenet, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var ally = Attach(fixture, fixture.Me, CriticalCondition, back);
        fixture.ToMain(fixture.Me);
        ally.IsTapped = true;

        Assert.True(fixture.Play(fixture.Me, Haze).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.False(fixture.Card(ally.Id).IsTapped);
    }

    [Fact]
    public void WildRideOnABackstageVtCountsOnlyTheNeighboursWithAnAttachedAlly()
    {
        foreach (var allied in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([WildRide, CriticalCondition, CriticalCondition, CriticalCondition], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var left = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
            var host = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1));
            var right = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 2));
            var far = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 3));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var ride = Attach(fixture, fixture.Me, WildRide, host);
            Attach(fixture, fixture.Me, CriticalCondition, far); // not adjacent
            if (allied)
            {
                Attach(fixture, fixture.Me, CriticalCondition, left);
                Attach(fixture, fixture.Me, CriticalCondition, right);
            }

            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Engine.Submit(LockOf(ride)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(allied ? 2 : 0, fixture.PowerLevel(fixture.Card(host.Id)));
        }
    }

    [Fact]
    public void BardsFavorRaisesTheUnlockedNeighboursOfABackstageVtWithSnap()
    {
        foreach (var snap in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([BardsFavor, Fire, Fire, Fire, Fire], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var unlocked = fixture.Place(fixture.Me, Fire, VCardRules.BackstageSlot(fixture.Me, 0));
            var host = fixture.Place(fixture.Me, snap ? Water : Fire, VCardRules.BackstageSlot(fixture.Me, 1));
            var locked = fixture.Place(fixture.Me, Fire, VCardRules.BackstageSlot(fixture.Me, 2));
            var far = fixture.Place(fixture.Me, Fire, VCardRules.BackstageSlot(fixture.Me, 3)); // not adjacent
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var favor = Attach(fixture, fixture.Me, BardsFavor, host);
            locked.IsTapped = true;

            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Engine.Submit(LockOf(favor)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);

            Assert.True(fixture.Card(favor.Id).IsTapped);
            Assert.Equal((snap ? 1 : 0, 0, 0, 0), (fixture.PowerLevel(fixture.Card(unlocked.Id)), fixture.PowerLevel(fixture.Card(host.Id)),
                fixture.PowerLevel(fixture.Card(locked.Id)), fixture.PowerLevel(fixture.Card(far.Id))));
        }
    }

    // ------------------------------------------------------------------------------------------ a look only the opponent takes

    [Fact]
    public void GigaGamblinsLookIsTheOpponentsAloneForEitherSeat()
    {
        foreach (var resolverIsMe in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([GigaGamblin, .. Deep(Water, Pestonini)], [GigaGamblin, .. Deep(Fire, Pestonini)]);
            var resolver = resolverIsMe ? fixture.Me : fixture.Opponent;
            var other = resolverIsMe ? fixture.Opponent : fixture.Me;
            var filler = resolverIsMe ? Fire : Water;
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(resolver);
            FillPile(fixture, other, filler, 12); // Ash Opp. 12
            var mascot = OnTop(fixture, other, Pestonini);
            var vt = OnTop(fixture, other, filler);
            var lines = fixture.State.EventLines.Count;

            Assert.True(fixture.Play(resolver, GigaGamblin).Accepted);
            var question = RoundTrip(fixture);
            Assert.Equal(other, question.Player);
            Assert.Equal(2, question.Options.Count);
            var theirView = fixture.Engine.ViewFor(resolver);
            Assert.Empty(theirView.PendingDecisions);
            Assert.DoesNotContain(theirView.AllKnownCards, card => (card.Id == mascot.Id || card.Id == vt.Id) && card.Types.Count > 0);
            Assert.DoesNotContain(fixture.State.EventLines.Skip(lines), line => line.Contains("Pestonini", StringComparison.Ordinal));
            Assert.Contains(fixture.State.EventLines.Skip(lines), line => line.Contains($"{fixture.State.Player(other).DisplayName} looks at the top 2 card(s) of their deck.", StringComparison.Ordinal));

            fixture.Answer(VCardEffectFixture.Option(mascot));
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(Pile(other), fixture.Card(mascot.Id).Zone);
            Assert.Equal(vt.Id, fixture.State.Zone(Library(other)).Order.Last());
        }
    }

    [Fact]
    public void GigaGamblinDoesNothingBelowItsAsh()
    {
        var fixture = new VCardEffectFixture([GigaGamblin], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var library = fixture.Zone(Library(fixture.Opponent));

        Assert.True(fixture.Play(fixture.Me, GigaGamblin).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(library, fixture.Zone(Library(fixture.Opponent)));
    }

    // ------------------------------------------------------------------------------------------ the lead's readings

    [Fact]
    public void BorisDrawsTheRestWhetherTheOpponentDiscardsOneOrNone()
    {
        foreach (var discard in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Boris, .. Deep(Water, Pestonini)], []);
            var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var mascot = OnTop(fixture, fixture.Me, Pestonini);
            var vt = OnTop(fixture, fixture.Me, Water);

            Assert.True(fixture.Play(fixture.Me, Boris).Accepted);
            var question = RoundTrip(fixture);
            Assert.Equal(fixture.Opponent, question.Player);
            Assert.Equal(0, question.MinSelections);
            fixture.Answer(discard ? [VCardEffectFixture.Option(vt)] : []);
            VCardQuestions.AnswerAll(fixture.Engine);

            Assert.Equal(discard ? 1 : 0, fixture.PowerLevel(fixture.Card(active.Id)));
            Assert.Equal(discard ? Pile(fixture.Me) : ZoneId.Of(ZoneKind.Hand, fixture.Me), fixture.Card(vt.Id).Zone);
            Assert.Equal(ZoneId.Of(ZoneKind.Hand, fixture.Me), fixture.Card(mascot.Id).Zone);
        }
    }

    [Fact]
    public void SpikeDrawsFromTheDiscardPileOnTwoSuccessesAndOtherwiseMills()
    {
        var seen = new HashSet<bool>();
        for (var seed = 1UL; seed <= 24 && seen.Count < 2; seed++)
        {
            var fixture = new VCardEffectFixture([Spike], [], seed: seed);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            FillPile(fixture, fixture.Me, Water, 16); // Ash Self 16
            var top = fixture.State.Zone(Pile(fixture.Me)).Top();
            var (hand, library, lines) = (fixture.Hand(fixture.Me).Count, fixture.Zone(Library(fixture.Me)).Count, fixture.State.EventLines.Count);

            Assert.True(fixture.Play(fixture.Me, Spike).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            var crit = fixture.State.EventLines.Skip(lines).Last(line => line.Contains("Crit(3)", StringComparison.Ordinal));
            var successes = int.Parse(System.Text.RegularExpressions.Regex.Match(crit, @"Crit\(3\): (?<s>\d+) success").Groups["s"].Value);
            var drew = successes >= 2;
            seen.Add(drew);
            Assert.Equal(hand - 1 + (drew ? 2 : 0), fixture.Hand(fixture.Me).Count);
            Assert.Equal(library - (drew ? 0 : 2), fixture.Zone(Library(fixture.Me)).Count);
            if (drew)
                Assert.Equal(ZoneId.Of(ZoneKind.Hand, fixture.Me), fixture.Card(top).Zone);
        }

        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void WhispersOpponentMayShuffleACardFromTheirDiscardPileIntoTheirDeck()
    {
        foreach (var accept in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Whisper], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var library = fixture.Zone(Library(fixture.Opponent)).Count;

            Assert.True(fixture.Play(fixture.Me, Whisper).Accepted); // two milled first: their pile is not empty
            var asked = RoundTrip(fixture);
            Assert.Equal(fixture.Opponent, asked.Player);
            fixture.Answer(accept ? "yes" : "no");
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(library - 2 + (accept ? 1 : 0), fixture.Zone(Library(fixture.Opponent)).Count);
        }
    }

    [Fact]
    public void LimonDiscardsOneRevealedCardAndShufflesTheOtherBackAndNothingAboveSixCards()
    {
        foreach (var few in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Limon], Deep(Fire, Pestonini));
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            while (fixture.Hand(fixture.Opponent).Count > (few ? 6 : 7))
                fixture.Engine.Runtime.MoveCard(fixture.Hand(fixture.Opponent)[0], Library(fixture.Opponent));
            while (!few && fixture.Hand(fixture.Opponent).Count < 7)
                fixture.Engine.Runtime.MoveCard(fixture.Zone(Library(fixture.Opponent))[0], ZoneId.Of(ZoneKind.Hand, fixture.Opponent));
            var mascot = OnTop(fixture, fixture.Opponent, Pestonini);
            var library = fixture.Zone(Library(fixture.Opponent)).Count;

            Assert.True(fixture.Play(fixture.Me, Limon).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine); // the most valuable first: their VTuber is discarded
            Assert.Equal(library - (few ? 1 : 0), fixture.Zone(Library(fixture.Opponent)).Count);
            Assert.Equal(ZoneKind.Library, fixture.Card(mascot.Id).Zone.Kind);
        }
    }

    [Fact]
    public void TricksterMayReturnAVtWithLockToTheDeckAndDiscardsItsAlly()
    {
        foreach (var accept in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Trickster, QuinnBenet, QuinnBenet, Fire, CriticalCondition], []);
            fixture.Place(fixture.Me, QuinnBenet, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, QuinnBenet, VCardRules.BackstageSlot(fixture.Me, 0)); // Circuit
            var layna = fixture.Place(fixture.Me, Fire, VCardRules.BackstageSlot(fixture.Me, 1)); // has Lock
            var ally = Attach(fixture, fixture.Me, CriticalCondition, layna);
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Trickster).Accepted);
            Assert.Equal("no", fixture.Question().Options[0].Id); // the bot keeps its VTuber
            fixture.Answer(accept ? "yes" : "no");
            if (accept)
                fixture.Answer(VCardEffectFixture.Option(layna)); // the Quinn Benets have Lock too
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(accept ? ZoneKind.Library : ZoneKind.Backstage, fixture.Card(layna.Id).Zone.Kind);
            Assert.Equal(accept ? ZoneKind.Graveyard : ZoneKind.AttachedSupport, fixture.Card(ally.Id).Zone.Kind); // 8.2.11.2
        }
    }

    [Fact]
    public void ForestOllieShufflesARandomHandCardOfTheOpponentIntoTheirDeckWithoutNamingIt()
    {
        foreach (var many in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([ForestOllie], Deep(Fire, Pestonini));
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            while (fixture.Hand(fixture.Opponent).Count > (many ? 6 : 5))
                fixture.Engine.Runtime.MoveCard(fixture.Hand(fixture.Opponent)[0], Library(fixture.Opponent));
            while (fixture.Hand(fixture.Opponent).Count < (many ? 6 : 5))
                fixture.Engine.Runtime.MoveCard(fixture.Zone(Library(fixture.Opponent))[0], ZoneId.Of(ZoneKind.Hand, fixture.Opponent));
            var (theirs, mine) = (fixture.Hand(fixture.Opponent).Count, fixture.Hand(fixture.Me).Count);

            Assert.True(fixture.Play(fixture.Me, ForestOllie).Accepted);
            Assert.Empty(fixture.State.PendingDecisions);
            Assert.Equal(theirs - (many ? 1 : 0), fixture.Hand(fixture.Opponent).Count);
            Assert.Equal(mine, fixture.Hand(fixture.Me).Count); // -1 played, +1 drawn
            if (many)
                Assert.Contains(fixture.State.EventLines, line => line.Contains("A random card from", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void BensonPaysOneBonusAndOneMascotPerThreeCoins()
    {
        foreach (var coins in new[] { 3, 2 })
        {
            var fixture = new VCardEffectFixture([Benson, Pestonini], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var back = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var mascot = fixture.Place(fixture.Me, Pestonini, Pile(fixture.Me));
            fixture.ToMain(fixture.Me);
            var benson = fixture.Place(fixture.Me, Benson, VCardRules.MascotSpot(fixture.Me));
            fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Coins, coins);

            Assert.True(fixture.Engine.Submit(LockOf(benson)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine); // the stock answer spends every Coin
            Assert.Equal(coins / 3, fixture.PowerLevel(fixture.Card(back.Id)));
            Assert.Equal(coins >= 3 ? ZoneKind.Library : ZoneKind.Graveyard, fixture.Card(mascot.Id).Zone.Kind);
        }
    }

    [Fact]
    public void GxAuraHitsTheNeighboursOfTheChosenEmptySpotAndNothingWithAFullBackstage()
    {
        foreach (var gap in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([GxAura], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var slots = gap ? new[] { 0, 2 } : new[] { 0, 1, 2, 3 };
            var theirs = slots.Select(slot => fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, slot))).ToList();
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, GxAura).Accepted);
            if (gap)
            {
                var question = RoundTrip(fixture);
                Assert.Equal("spot:backstage:1", question.Options[0].Id); // two VTubers beside it
                Assert.Equal("Opponent's Backstage Spot 2 (empty)", question.Options[0].Label);
                fixture.Answer("spot:backstage:1");
            }

            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.All(theirs, card => Assert.Equal(gap ? -1 : 0, fixture.PowerLevel(fixture.Card(card.Id))));
        }
    }

    [Fact]
    public void CrellysBloomAddsTheRevealedCardOrPutsItAtTheBottomAndDraws()
    {
        foreach (var add in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Crelly9, .. Deep(Water, Crelly8, Pestonini)], []);
            fixture.Place(fixture.Me, Crelly8, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var mascot = OnTop(fixture, fixture.Me, Pestonini);
            OnTop(fixture, fixture.Me, Water); // the evolution's own draw (4.1.1.5b) takes it, then Bloom reveals the Mascot
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Play(fixture.Me, Crelly9).Accepted);
            Assert.Equal(DecisionKind.YesNo, RoundTrip(fixture).Kind); // "You may"
            fixture.Answer("yes");
            var question = RoundTrip(fixture);
            Assert.Equal(DecisionKind.ChooseOne, question.Kind);
            fixture.Answer(add ? "choice:0" : "choice:1");
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(add ? ZoneId.Of(ZoneKind.Hand, fixture.Me) : Library(fixture.Me), fixture.Card(mascot.Id).Zone);
            if (!add)
                Assert.Equal(mascot.Id, fixture.State.Zone(Library(fixture.Me)).Order.Last());
            Assert.Equal(hand - 1 + 1 + 1, fixture.Hand(fixture.Me).Count); // played; the evolution's own draw (4.1.1.5b); added or drawn
        }
    }

    [Fact]
    public void BaoPumpsTheVtWithTheMostAlliesAndAsksOnATie()
    {
        foreach (var tie in new[] { false, true })
        {
            var fixture = new VCardEffectFixture([Bao, CriticalCondition, CriticalCondition, CriticalCondition, CriticalCondition], []);
            var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var back = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
            var bao = fixture.Place(fixture.Me, Bao, VCardRules.BackstageSlot(fixture.Me, 1));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            Attach(fixture, fixture.Me, CriticalCondition, back);
            Attach(fixture, fixture.Me, CriticalCondition, back);
            if (tie)
            {
                Attach(fixture, fixture.Me, CriticalCondition, active);
                Attach(fixture, fixture.Me, CriticalCondition, active);
            }

            fixture.ToMain(fixture.Me);
            var (before, beforeBack) = (fixture.PowerLevel(fixture.Card(active.Id)), fixture.PowerLevel(fixture.Card(back.Id)));
            Assert.True(fixture.Engine.Submit(LockOf(bao)).Accepted);
            if (tie)
            {
                var question = fixture.Question();
                Assert.Equal(2, question.Options.Count);
                fixture.Answer(VCardEffectFixture.Option(active));
            }

            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(before + (tie ? 1 : 0), fixture.PowerLevel(fixture.Card(active.Id)));
            Assert.Equal(beforeBack + (tie ? 0 : 1), fixture.PowerLevel(fixture.Card(back.Id)));
        }
    }

    [Fact]
    public void YakimonoDiscardsARandomHandCardOrTheTopCardOfTheOpponentAndNothingWithoutAFireWorld()
    {
        foreach (var (fire, hand) in new[] { (true, true), (true, false), (false, true) })
        {
            var fixture = new VCardEffectFixture([Yakimono, FireWorld], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            if (fire)
                fixture.Place(fixture.Me, FireWorld, VCardRules.WorldSpot);
            fixture.ToMain(fixture.Me);
            var (theirs, library) = (fixture.Hand(fixture.Opponent).Count, fixture.Zone(Library(fixture.Opponent)).Count);

            Assert.True(fixture.Play(fixture.Me, Yakimono).Accepted);
            if (fire)
            {
                Assert.Equal(DecisionKind.ChooseOne, fixture.Question().Kind);
                fixture.Answer(hand ? "choice:0" : "choice:1");
            }

            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(theirs - (fire && hand ? 1 : 0), fixture.Hand(fixture.Opponent).Count);
            Assert.Equal(library - (fire && !hand ? 1 : 0), fixture.Zone(Library(fixture.Opponent)).Count);
        }
    }
}
