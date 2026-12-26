// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223, round 4 (choices5): the cards of the lead's List V2 this clone admits, each on its real card in a real
/// <see cref="MatchEngine"/>, with the case where nothing may happen, and a snapshot taken while each new question is open.
/// </summary>
public sealed class VCardEffectChoices5Round4Tests
{
    private const string Onifan = "vcard:aw-040";       // Mascot Lock: Low Tide: Trigger a VT's High Tide effect. High Tide: Trigger a VT's Low Tide effect.
    private const string K9kuro = "vcard:fp-010";       // Water PL8 Lock: High Tide: For each Backstage PL10 VT you control, +1 PL to this VT.
    private const string Alluux = "vcard:fp-002";       // Water PL8 Lock: Low Tide: +1 PL to Backstage VT's you control that are Unlocked. High Tide: -1 PL to your Opp's Submerged VT's.
    private const string AmaLee = "vcard:aw-177";       // Platinum PL8 Lock: If this VT is adjacent to a VT with Chain, trigger that VT's Chain.
    private const string Kson = "vcard:fp-142";         // Platinum PL8 Snap: Chain: +1 PL to your Active VT. ...
    private const string Noomba = "vcard:fp-105";       // Mascot Snap: Trigger up to 2 Surge effects you control as if your Opp. has 1 Point.
    private const string Heavenly = "vcard:aw-053";     // Electric PL8 Snap: Surge: -X PL to a VT or draw X cards.
    private const string QuinnBenet = "vcard:rs-088";   // Electric PL8 Lock: Positive: Draw 1 card, then if you have less than 5 cards in your hand, draw 1 more card. ...
    private const string Harpoon = "vcard:rs-179";      // Support: -3 PL to Shylily's VT.
    private const string Shylily = "vcard:rs-022";      // Water PL8
    private const string Spoof = "vcard:fp-089";        // Mascot Snap: Invoke(1): Discard 1 card from the top of your Opp's deck and 1 card from your Opp's hand. ...
    private const string Chacha = "vcard:fp-198";       // Divine PL8 Lock: If you control more PL10 VT's than your Opp., Generate(1). If your Active VT has Elemental Advantage, Generate(1).
    private const string Shylily10 = "vcard:rs-024";    // Water PL10
    private const string SinfulSearch = "vcard:dc-257"; // Support: Search your deck for a VT of the same element as your Active VT. Your Opp. Crits: ...
    private const string Froog = "vcard:fp-161";        // Mascot Echo: You and your Opp. discard the top card of your decks. Search your discard pile for a card of the same type ...
    private const string Geckos = "vcard:dc-084";       // Mascot Snap: Circuit: Discard the top card of your Opp's deck. You may discard 1 card from your hand of the same card type ...
    private const string Shoto = "vcard:dc-161";        // VT Snap: Search your deck for a Support. Crit: On fail, your Opp. may search their deck for a Support of the same subtype.
    private const string CyanideChan = "vcard:rs-181";  // an Ally
    private const string CriticalCondition = "vcard:aw-245"; // an Ally
    private const string Dreamscape = "vcard:dc-260";   // Support: If you evolved your Active VT this turn, search your deck for a World. If that World is the same element ...
    private const string Monarch8 = "vcard:rs-001";     // Water PL8
    private const string Monarch9 = "vcard:rs-002";     // Water PL9
    private const string WaterWorld = "vcard:aw-214";   // Crystal Cove
    private const string ElectricWorld = "vcard:aw-215"; // Cosmic Lighthouse
    private const string FroggyLoch = "vcard:dc-045";   // VT Lock: Ash Self 12. Discard the Active World. If the discarded World was played by your Opp., +1 PL ... and draw 1 card.
    private const string Pestonini = "vcard:rs-128";    // a Mascot
    private const string Sansin = "vcard:aw-113";       // VT Snap: You and your Opp. Crit(2): For each success, that player draws 1 card.
    private const string FroggyLoch8 = "vcard:aw-089";  // Grass PL8: Bloom: Crit: You may return your Mascot to your hand.
    private const string FroggyLoch9 = "vcard:aw-090";  // Grass PL9, evolves from it
    private const string Batsard = "vcard:fp-117";      // Mascot Lock: Circuit: If you control a VT that is not Electric, Generate(1) and swap ... Surge: ...
    private const string Toma = "vcard:aw-125";         // VT Snap: Move all Decay tokens on one of your Opp's VT's to one on their Backstage.
    private const string BanditAce = "vcard:aw-148";    // Mascot Echo: You may remove a Burn from a spot. If you do, -1 PL to the VT on that spot.
    private const string EvilPup = "vcard:dc-132";      // Mascot Snap: You may discard up to 3 cards from the top of your deck. For every PL9 VT ...
    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;

    private static ZoneId Library(PlayerId player) => ZoneId.Of(ZoneKind.Library, player);

    private static ZoneId Pile(PlayerId player) => ZoneId.Of(ZoneKind.Graveyard, player);

    private static ActivateAbilityAction LockOf(CardInstance card) =>
        new() { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = card.Controller };

    private static List<string> Deep(string filler, params string[] cards) => Enumerable.Repeat(filler, 10).Concat(cards).ToList();

    private static CardInstance OnTop(VCardEffectFixture fixture, PlayerId player, string cardId)
    {
        var library = fixture.State.Zone(Library(player));
        var id = library.Order.Last(candidate => fixture.State.Cards.GetDefinition(candidate).Id == cardId);
        library.Remove(id);
        library.InsertAtTop(id);
        return fixture.Card(id);
    }

    private static DecisionRequest RoundTrip(VCardEffectFixture fixture)
    {
        var question = fixture.Question();
        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
        var restored = fixture.Question();
        Assert.Equal(question.Id, restored.Id);
        Assert.Equal(question.Player, restored.Player);
        Assert.Equal(question.Options.Select(option => option.Id), restored.Options.Select(option => option.Id));
        return restored;
    }

    private static string IdOf(VCardEffectFixture fixture, DecisionOption option) =>
        fixture.State.Cards.GetDefinition(new CardInstanceId(long.Parse(option.Id["card:".Length..]))).Id;

    private static int Count(VCardEffectFixture fixture, string cardId) =>
        fixture.Hand(fixture.Me).Count(id => fixture.State.Cards.GetDefinition(id).Id == cardId);

    private static int Mana(VCardEffectFixture fixture, PlayerId player) => fixture.State.Player(player).Resources[VCardTokens.Mana];

    // ------------------------------------------------------------------------------------------ trigger an effect

    [Fact]
    public void OnifansLowTideRunsAnotherVtsHighTideOnlyAndAskedWhichVt()
    {
        var fixture = new VCardEffectFixture([Alluux, Onifan, K9kuro], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var alluux = fixture.Place(fixture.Me, Alluux, VCardRules.BackstageSlot(fixture.Me, 0));
        var k9kuro = fixture.Place(fixture.Me, K9kuro, VCardRules.BackstageSlot(fixture.Me, 2));
        var onifan = fixture.Place(fixture.Me, Onifan, VCardRules.MascotSpot(fixture.Me));
        var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        theirs.Counters.Add(new Counter(VCardTokens.Submerge, 1));
        fixture.ToMain(fixture.Me); // the first turn of the round: Low Tide (8.1)

        Assert.True(fixture.Engine.Submit(LockOf(onifan)).Accepted);
        var question = RoundTrip(fixture);
        Assert.Equal(fixture.Me, question.Player);
        Assert.Equal(new[] { alluux, k9kuro }.Select(VCardEffectFixture.Option).Order(), question.Options.Select(option => option.Id).Order()); // VTs printing High Tide
        fixture.Answer(VCardEffectFixture.Option(alluux));
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(-1, fixture.PowerLevel(fixture.Card(theirs.Id))); // Alluux's High Tide, though it is Low Tide
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(alluux.Id)));  // not its Low Tide
    }

    [Fact]
    public void OnifanWithoutAVtPrintingTheOtherTideDoesNothing()
    {
        var fixture = new VCardEffectFixture([Onifan], []);
        var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var onifan = fixture.Place(fixture.Me, Onifan, VCardRules.MascotSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Engine.Submit(LockOf(onifan)).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(active.Id)));
    }

    [Fact]
    public void AmaLeeTriggersTheChainOfAnAdjacentVtAndNothingWhenNoneIsAdjacent()
    {
        foreach (var adjacent in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([AmaLee, Kson], []);
            var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var amaLee = fixture.Place(fixture.Me, AmaLee, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Me, Kson, VCardRules.BackstageSlot(fixture.Me, adjacent ? 1 : 2));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Engine.Submit(LockOf(amaLee)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(adjacent ? 1 : 0, fixture.PowerLevel(fixture.Card(active.Id))); // kson's Chain: +1 PL to your Active VT
        }
    }

    [Fact]
    public void NoombaTriggersTheChosenSurgeEffectsAsIfTheOpponentHadOnePoint()
    {
        foreach (var take in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Noomba, Heavenly], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var heavenly = fixture.Place(fixture.Me, Heavenly, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Noomba).Accepted);
            var hand = fixture.Hand(fixture.Me).Count;
            var question = RoundTrip(fixture);
            Assert.Equal(fixture.Me, question.Player);
            Assert.Equal(0, question.MinSelections); // "up to 2"
            Assert.Contains(question.Options, option => option.Id == VCardEffectFixture.Option(heavenly));
            fixture.Answer(take ? [VCardEffectFixture.Option(heavenly)] : []);
            if (!take)
            {
                Assert.Empty(fixture.State.PendingDecisions);
                Assert.Equal(hand, fixture.Hand(fixture.Me).Count);
                continue;
            }

            var choice = fixture.Question(); // Heavenly's own "-X PL to a VT or draw X cards"
            Assert.Equal(2, choice.Options.Count);
            fixture.Answer(choice.Options[^1].Id);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(hand + 1, fixture.Hand(fixture.Me).Count); // X = 1, though the opponent has no Point
        }
    }

    // ------------------------------------------------------------------------------------------ plain readings

    [Fact]
    public void QuinnBenetDrawsASecondCardOnlyWhileTheHandHoldsFewerThanFive()
    {
        foreach (var small in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([QuinnBenet], []);
            var quinn = fixture.Place(fixture.Me, QuinnBenet, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            foreach (var id in fixture.Hand(fixture.Me))
                fixture.Engine.Runtime.MoveCard(id, Pile(fixture.Me));
            for (var i = 0; i < (small ? 2 : 4); i++)
                fixture.Engine.Runtime.MoveCard(fixture.State.Zone(Library(fixture.Me)).Top(), ZoneId.Of(ZoneKind.Hand, fixture.Me));

            Assert.True(fixture.Engine.Submit(LockOf(quinn)).Accepted); // Positive: it stands on the Active Spot
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(small ? 4 : 5, fixture.Hand(fixture.Me).Count); // 2 + 1 = 3 < 5: one more; 4 + 1 = 5: none
        }
    }

    [Fact]
    public void HarpoonHitsAVtNamedShylilyAndNothingElse()
    {
        foreach (var present in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Harpoon], [Shylily]);
            var mine = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, present ? Shylily : Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Harpoon).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(present ? -3 : 0, fixture.PowerLevel(fixture.Card(theirs.Id)));
            Assert.Equal(0, fixture.PowerLevel(fixture.Card(mine.Id)));
        }
    }

    [Fact]
    public void SpoofDiscardsTheTopOfTheOpponentsDeckAndARandomCardOfTheirHand()
    {
        var fixture = new VCardEffectFixture([Spoof], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Mana, 1); // Invoke(1): 1 Mana
        var (library, hand, pile) = (fixture.Zone(Library(fixture.Opponent)).Count, fixture.Hand(fixture.Opponent).Count,
            fixture.Zone(Pile(fixture.Opponent)).Count);

        Assert.True(fixture.Play(fixture.Me, Spoof).Accepted);
        Assert.Equal(fixture.Me, fixture.Question().Player); // spend the Mana?
        fixture.Answer("yes");
        Assert.Empty(fixture.State.PendingDecisions); // the opponent picks nothing: the hand card is random
        Assert.Equal(library - 1, fixture.Zone(Library(fixture.Opponent)).Count);
        Assert.Equal(hand - 1, fixture.Hand(fixture.Opponent).Count);
        Assert.Equal(pile + 2, fixture.Zone(Pile(fixture.Opponent)).Count);
    }

    [Fact]
    public void ChachaGeneratesForMorePl10VtsAndForTheRulesElementalAdvantage()
    {
        foreach (var both in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Chacha, Shylily10, Fire], []);
            fixture.Place(fixture.Me, both ? Water : Fire, VCardRules.ActiveSpot(fixture.Me)); // Water over Fire (4.3.1.2)
            var chacha = fixture.Place(fixture.Me, Chacha, VCardRules.BackstageSlot(fixture.Me, 0));
            if (both)
                fixture.Place(fixture.Me, Shylily10, VCardRules.BackstageSlot(fixture.Me, 1));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var mana = Mana(fixture, fixture.Me);

            Assert.True(fixture.Engine.Submit(LockOf(chacha)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(mana + (both ? 2 : 0), Mana(fixture, fixture.Me));
        }
    }

    // ------------------------------------------------------------------------------------------ searches tied to another card

    [Fact]
    public void SinfulSearchOffersOnlyVtsOfTheActiveVtsElement()
    {
        var fixture = new VCardEffectFixture([SinfulSearch, .. Deep(Fire, Water)], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        var (water, fire) = (Count(fixture, Water), Count(fixture, Fire));

        Assert.True(fixture.Play(fixture.Me, SinfulSearch).Accepted); // one Water card kind in the deck: taken without a question
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(water + 1, Count(fixture, Water));
        Assert.Equal(fire, Count(fixture, Fire));
    }

    [Fact]
    public void FroogSearchesTheDiscardPileForTheKindItsOwnerDiscarded()
    {
        var fixture = new VCardEffectFixture([Froog, .. Deep(Water, Pestonini)], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var oldVt = fixture.Place(fixture.Me, Water, Pile(fixture.Me));
        fixture.ToMain(fixture.Me);
        var mascot = OnTop(fixture, fixture.Me, Pestonini);

        Assert.True(fixture.Play(fixture.Me, Froog).Accepted); // the only Mascot in the pile: taken without a question
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(ZoneId.Of(ZoneKind.Hand, fixture.Me), fixture.Card(mascot.Id).Zone);
        Assert.Equal(Pile(fixture.Me), fixture.Card(oldVt.Id).Zone);
    }

    [Fact]
    public void GeckosDiscardsAHandCardOfTheMilledKindForTwoPlAndAsksNothingWithoutOne()
    {
        foreach (var match in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Geckos, QuinnBenet, QuinnBenet], match ? [] : Deep(Fire, Pestonini));
            var active = fixture.Place(fixture.Me, QuinnBenet, VCardRules.ActiveSpot(fixture.Me));     // prints Positive:
            fixture.Place(fixture.Me, QuinnBenet, VCardRules.BackstageSlot(fixture.Me, 0));             // prints Negative: - Circuit holds
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (!match)
                OnTop(fixture, fixture.Opponent, Pestonini); // a Mascot: no Mascot in my hand
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Play(fixture.Me, Geckos).Accepted);
            if (!match)
            {
                Assert.Empty(fixture.State.PendingDecisions);
                Assert.Equal(0, fixture.PowerLevel(fixture.Card(active.Id)));
                continue;
            }

            Assert.Equal("yes", fixture.Question().Options.Select(option => option.Id).First());
            fixture.Answer("yes");
            var question = RoundTrip(fixture);
            Assert.All(question.Options, option => Assert.Equal(VCardCardKind.Vt, VCardEffectFixture.Catalogue.Require(IdOf(fixture, option)).Kind));
            fixture.Answer(question.Options[0].Id);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(hand - 2, fixture.Hand(fixture.Me).Count); // Geckos played, one VT discarded
            Assert.Equal(2, fixture.PowerLevel(fixture.Card(active.Id)));
        }
    }

    [Fact]
    public void ShotoLetsTheOpponentSearchTheSameSubtypeOnlyOnAFailedCrit()
    {
        var (failed, succeeded) = (false, false);
        for (ulong seed = 1; seed <= 24 && !(failed && succeeded); seed++)
        {
            var fixture = new VCardEffectFixture([Shoto, .. Deep(Water, CyanideChan, Harpoon)], Deep(Fire, CriticalCondition, CyanideChan, Harpoon), seed: seed);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Shoto).Accepted);
            var mine = fixture.Question();
            Assert.Equal(fixture.Me, mine.Player);
            var ally = mine.Options.First(option => IdOf(fixture, option) == CyanideChan);
            fixture.Answer(ally.Id);
            if (fixture.State.PendingDecisions.Count == 0)
            {
                succeeded = true; // a success: the opponent is not asked
                continue;
            }

            failed = true;
            var asked = RoundTrip(fixture);
            Assert.Equal(fixture.Opponent, asked.Player);
            fixture.Answer("yes");
            var search = fixture.Question();
            Assert.Equal(fixture.Opponent, search.Player);
            Assert.Contains(search.Options, option => IdOf(fixture, option) == CriticalCondition);
            Assert.DoesNotContain(search.Options, option => IdOf(fixture, option) == Harpoon); // another subtype
            fixture.Answer(search.Options.First(option => IdOf(fixture, option) == CriticalCondition).Id);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Contains(fixture.Hand(fixture.Opponent), id => fixture.State.Cards.GetDefinition(id).Id == CriticalCondition);
        }

        Assert.True(failed && succeeded, $"failed {failed}, succeeded {succeeded}");
    }

    [Fact]
    public void DreamscapePumpsTheEvolvedActiveVtOnlyForAWorldOfItsElement()
    {
        foreach (var same in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Monarch9, Dreamscape, Monarch8, .. Deep(Water, WaterWorld, ElectricWorld)], []);
            fixture.Place(fixture.Me, Monarch8, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Play(fixture.Me, Monarch9).Accepted); // evolves the Active VT
            VCardQuestions.AnswerAll(fixture.Engine);
            var active = fixture.Card(fixture.Zone(VCardRules.ActiveSpot(fixture.Me)).Last());
            var level = fixture.PowerLevel(active);

            Assert.True(fixture.Play(fixture.Me, Dreamscape).Accepted);
            var question = RoundTrip(fixture);
            var world = question.Options.First(option => IdOf(fixture, option) == (same ? WaterWorld : ElectricWorld));
            fixture.Answer(world.Id);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(level + (same ? 1 : 0), fixture.PowerLevel(fixture.Card(active.Id)));
        }
    }

    [Fact]
    public void FroggyLochDrawsOnlyWhenTheDiscardedWorldIsTheOpponents()
    {
        foreach (var theirs in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([FroggyLoch, WaterWorld], [WaterWorld]);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var froggy = fixture.Place(fixture.Me, FroggyLoch, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            for (var i = 0; i < 12; i++)
                fixture.Place(fixture.Me, Water, Pile(fixture.Me)); // Ash Self 12
            var world = fixture.Place(theirs ? fixture.Opponent : fixture.Me, WaterWorld, VCardRules.WorldSpot);
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Engine.Submit(LockOf(froggy)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(Pile(fixture.Card(world.Id).Owner), fixture.Card(world.Id).Zone);
            Assert.Equal(hand + (theirs ? 1 : 0), fixture.Hand(fixture.Me).Count);
            Assert.Equal(theirs ? 1 : 0, fixture.PowerLevel(fixture.Card(froggy.Id)));
        }
    }

    // ------------------------------------------------------------------------------------------ tokens and counts

    [Fact]
    public void TomaMovesEveryDecayTokenToAnotherOpposingBackstageVtThatMayHoldIt()
    {
        foreach (var decayed in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Toma], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var active = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var plain = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
            var exalted = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 1));
            var other = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 2));
            exalted.Counters.Add(new Counter(VCardTokens.Exalt, 1));
            if (decayed)
                active.Counters.Add(new Counter(VCardTokens.Decay, 2));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Toma).Accepted);
            if (!decayed)
            {
                Assert.Empty(fixture.State.PendingDecisions); // no Decay token: nothing to choose
                continue;
            }

            var question = RoundTrip(fixture); // the only source is taken; the receiver is asked
            Assert.Equal(fixture.Me, question.Player);
            Assert.Equal(new[] { plain, other }.Select(VCardEffectFixture.Option).Order(), question.Options.Select(option => option.Id).Order()); // 8.2.7.4
            fixture.Answer(VCardEffectFixture.Option(plain));
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(0, fixture.Card(active.Id).CounterTotal(VCardTokens.Decay));
            Assert.Equal(2, fixture.Card(plain.Id).CounterTotal(VCardTokens.Decay));
            Assert.Equal(0, fixture.Card(exalted.Id).CounterTotal(VCardTokens.Decay));
        }
    }

    [Fact]
    public void BanditAndAceRemovesOneBurnFromAChosenSpotAndHitsTheVtOnIt()
    {
        foreach (var accept in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([BanditAce], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var (theirSpot, mySpot) = (VCardTokens.SpotKey(VCardTokens.Burn, VCardRules.ActiveSpot(fixture.Opponent)),
                VCardTokens.SpotKey(VCardTokens.Burn, VCardRules.BackstageSlot(fixture.Me, 1)));
            fixture.State.Player(fixture.Opponent).Resources.Set(theirSpot, 2);
            fixture.State.Player(fixture.Me).Resources.Set(mySpot, 1);

            Assert.True(fixture.Play(fixture.Me, BanditAce).Accepted);
            fixture.Answer(accept ? "yes" : "no");
            if (!accept)
            {
                Assert.Empty(fixture.State.PendingDecisions);
                Assert.Equal(2, fixture.State.Player(fixture.Opponent).Resources[theirSpot]);
                continue;
            }

            var question = RoundTrip(fixture);
            Assert.Equal(["token-spot:own:backstage:1", "token-spot:opp:active"], question.Options.Select(option => option.Id)); // own empty spot first
            fixture.Answer("token-spot:opp:active");
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(1, fixture.State.Player(fixture.Opponent).Resources[theirSpot]); // one token (8.2.7.7)
            var spotOwner = fixture.State.Player(fixture.Opponent).DisplayName; // the same line for both players
            Assert.All(new[] { fixture.Me, fixture.Opponent }, reader => Assert.Contains($"Bandit & Ace removes a Burn token from {spotOwner}'s Active Spot.",
                fixture.Engine.ViewFor(reader).Log));
            Assert.Equal(1, fixture.State.Player(fixture.Me).Resources[mySpot]);
            Assert.Equal(-1, fixture.PowerLevel(fixture.Card(theirs.Id)));
        }
    }

    [Fact]
    public void EvilPupAsksHowManyToDiscardAndHitsOncePerPl9VtDiscarded()
    {
        foreach (var many in new[] { 3, 0 })
        {
            var fixture = new VCardEffectFixture([EvilPup, .. Deep(Water, Monarch9, Monarch9)], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var backs = Enumerable.Range(0, 2).Select(slot => fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, slot))).ToList();
            fixture.ToMain(fixture.Me);
            OnTop(fixture, fixture.Me, Water);
            OnTop(fixture, fixture.Me, Monarch9);
            OnTop(fixture, fixture.Me, Monarch9);
            var library = fixture.Zone(Library(fixture.Me)).Count;

            Assert.True(fixture.Play(fixture.Me, EvilPup).Accepted);
            var question = RoundTrip(fixture); // no Yes/No first: the number includes none
            Assert.Equal(["mill:3", "mill:2", "mill:1", "mill:0"], question.Options.Select(option => option.Id));
            fixture.Answer($"mill:{many}");
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(library - many, fixture.Zone(Library(fixture.Me)).Count);
            Assert.Equal(many == 3 ? -2 : 0, backs.Sum(vt => fixture.PowerLevel(fixture.Card(vt.Id)))); // two PL9 VTs among the three
        }
    }

    // ------------------------------------------------------------------------------------------ a Crit for each player

    [Fact]
    public void SansinFlipsTwoCoinsForEachPlayerAndEachDrawsItsOwnSuccesses()
    {
        var fixture = new VCardEffectFixture([Sansin], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var (mine, theirs) = (fixture.Hand(fixture.Me).Count, fixture.Hand(fixture.Opponent).Count);
        var lines = fixture.State.EventLines.Count;

        Assert.True(fixture.Play(fixture.Me, Sansin).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        var flips = fixture.State.EventLines.Skip(lines).Select(line => Regex.Match(line, @"Crit\(2\): (\d) success")).Where(match => match.Success)
            .Select(match => int.Parse(match.Groups[1].Value)).ToList();
        Assert.Equal(2, flips.Count); // one Crit(2) each
        Assert.Equal(mine - 1 + flips[0], fixture.Hand(fixture.Me).Count);
        Assert.Equal(theirs + flips[1], fixture.Hand(fixture.Opponent).Count);
    }

    // ------------------------------------------------------------------------------------------ the two soak-only cards of round 3

    [Fact]
    public void FroggyLochsBloomReturnsTheMascotOnlyOnASuccessAndOnlyWhenAccepted()
    {
        var (succeeded, failed) = (false, false);
        for (ulong seed = 1; seed <= 24 && !(succeeded && failed); seed++)
        {
            var fixture = new VCardEffectFixture([FroggyLoch9, FroggyLoch8, Pestonini], [], seed: seed);
            fixture.Place(fixture.Me, FroggyLoch8, VCardRules.ActiveSpot(fixture.Me));
            var mascot = fixture.Place(fixture.Me, Pestonini, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var lines = fixture.State.EventLines.Count;

            Assert.True(fixture.Play(fixture.Me, FroggyLoch9).Accepted); // evolves: Bloom
            var success = fixture.State.EventLines.Skip(lines).Any(line => line.Contains("Crit: success.", StringComparison.Ordinal));
            if (!success)
            {
                failed = true;
                Assert.Empty(fixture.State.PendingDecisions);
                Assert.Equal(VCardRules.MascotSpot(fixture.Me), fixture.Card(mascot.Id).Zone);
                continue;
            }

            succeeded = true;
            var question = RoundTrip(fixture);
            Assert.Equal(fixture.Me, question.Player);
            fixture.Answer("yes");
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(ZoneId.Of(ZoneKind.Hand, fixture.Me), fixture.Card(mascot.Id).Zone);
        }

        Assert.True(succeeded && failed, $"succeeded {succeeded}, failed {failed}");
    }

    [Fact]
    public void BatsardGeneratesAndSwapsWithANonElectricVtAndDoesNothingWithout()
    {
        foreach (var mixed in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Batsard, QuinnBenet, QuinnBenet, QuinnBenet], []);
            fixture.Place(fixture.Me, QuinnBenet, VCardRules.ActiveSpot(fixture.Me));                // prints Positive:
            var negative = fixture.Place(fixture.Me, QuinnBenet, VCardRules.BackstageSlot(fixture.Me, 0)); // prints Negative: - Circuit holds
            var other = fixture.Place(fixture.Me, mixed ? Water : QuinnBenet, VCardRules.BackstageSlot(fixture.Me, 1));
            var batsard = fixture.Place(fixture.Me, Batsard, VCardRules.MascotSpot(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var mana = Mana(fixture, fixture.Me);

            Assert.True(fixture.Engine.Submit(LockOf(batsard)).Accepted);
            if (!mixed)
            {
                Assert.Empty(fixture.State.PendingDecisions);
                Assert.Equal(mana, Mana(fixture, fixture.Me));
                continue;
            }

            var question = RoundTrip(fixture); // the swap: two of my VTs
            Assert.Equal(2, question.MaxSelections);
            fixture.Answer(VCardEffectFixture.Option(negative), VCardEffectFixture.Option(other));
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(mana + 1, Mana(fixture, fixture.Me));
            Assert.Equal(VCardRules.BackstageSlot(fixture.Me, 1), fixture.Card(negative.Id).Zone);
            Assert.Equal(VCardRules.BackstageSlot(fixture.Me, 0), fixture.Card(other.Id).Zone);
            Assert.Equal(0, fixture.PowerLevel(fixture.Card(theirs.Id))); // Surge: the opponent has no Point
        }
    }
}
