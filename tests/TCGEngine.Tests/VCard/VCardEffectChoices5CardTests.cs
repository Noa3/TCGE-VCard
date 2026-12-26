// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223 (choices5): engine tests of their own for the admitted cards that ask a question or move cards between zones
/// and had only the soak - each on its real card in a real <see cref="MatchEngine"/>, with the case where nothing may happen.
/// </summary>
public sealed class VCardEffectChoices5CardTests
{
    private const string Saruei = "vcard:aw-205";     // Greed 1. Discard the top card of you and your Opp's deck.
    private const string Vienna = "vcard:aw-209";     // Lock: Remove a Bolster on a VT you control, +1 PL to that VT. Crit: +1 PL to this VT.
    private const string Guildies = "vcard:dc-164";   // Reveal the top 3 ... Your Opp. chooses one to discard, shuffle the rest back ... Generate(1).
    private const string Juniper = "vcard:fp-074";    // Lock: Discard 1 card from your hand, Burn any VT spot. Fuel: ...
    private const string DyaRikku = "vcard:fp-102";   // Lock: Reveal the top 3 ... Surge: Add X of the revealed cards to your hand. Return the rest ...
    private const string Apricot = "vcard:fp-162";    // Reveal the top 2 of your Opp's deck. Your Opp. may add 1 card to their hand, discard the rest. ...
    private const string Fufu = "vcard:fp-202";       // If your Active VT and the Active World are the same element, choose two: ...
    private const string PenaltyShot = "vcard:fp-255"; // Ally: Lock: +1 PL to an evolved VT you control, remove a status effect affecting that VT. ...
    private const string Yocci = "vcard:dc-077";      // Discard the top card of your deck. Swap the position of 2 of your VT's. If your Mascot is Paired, ...
    private const string Cimp = "vcard:dc-108";       // Draw 1 card. Your Opp. Crits(2): For each success, your Opp. draws 1 card. If both ..., Generate(2). ...
    private const string Spoof = "vcard:aw-072";      // Circuit: If the Active World is Electric, you may discard it to draw 2 cards.
    private const string QuinnBenet = "vcard:rs-088"; // Electric PL8 printing Positive: and Negative: - for Circuit
    private const string WaterWorld = "vcard:aw-214"; // Crystal Cove
    private const string ElectricWorld = "vcard:aw-215"; // Cosmic Lighthouse
    private const string Monarch9 = "vcard:rs-002";   // Water PL9 (evolved)
    private const string Pestonini = "vcard:rs-128";  // a Mascot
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

    private static int Mana(VCardEffectFixture fixture, PlayerId player) => fixture.State.Player(player).Resources[VCardTokens.Mana];

    [Fact]
    public void SarueiMillsBothDecksOncePerCardDiscardedToGreed()
    {
        foreach (var discard in new[] { 2, 0 })
        {
            var fixture = new VCardEffectFixture([Saruei], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var (mine, theirs) = (fixture.Zone(Library(fixture.Me)).Count, fixture.Zone(Library(fixture.Opponent)).Count);

            Assert.True(fixture.Play(fixture.Me, Saruei).Accepted);
            var greed = fixture.Question();
            Assert.Equal(fixture.Me, greed.Player);
            Assert.True(greed.Kind == DecisionKind.ChooseCard, $"{greed.Kind}: {string.Join(", ", greed.Options.Select(option => option.Id))}");
            fixture.Answer(greed.Options.Where(option => option.Enabled).Take(discard).Select(option => option.Id).ToArray());
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(mine - discard, fixture.Zone(Library(fixture.Me)).Count);
            Assert.Equal(theirs - discard, fixture.Zone(Library(fixture.Opponent)).Count);
        }
    }

    [Fact]
    public void ViennaRemovesABolsterFromItsOwnSideAndPumpsThatVt()
    {
        foreach (var bolstered in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Vienna], []);
            var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var vienna = fixture.Place(fixture.Me, Vienna, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (bolstered)
                active.Counters.Add(new Counter(VCardTokens.Bolster, 1));

            Assert.True(fixture.Engine.Submit(LockOf(vienna)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(0, fixture.Card(active.Id).CounterTotal(VCardTokens.Bolster));
            Assert.Equal(bolstered ? 1 : 0, fixture.PowerLevel(fixture.Card(active.Id)));
        }
    }

    [Fact]
    public void TheGuildiesLetTheOpponentDiscardOneRevealedCardAndShuffleTheRest()
    {
        var fixture = new VCardEffectFixture([Guildies, .. Deep(Water, Pestonini)], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var mascot = OnTop(fixture, fixture.Me, Pestonini);
        var library = fixture.Zone(Library(fixture.Me)).Count;

        Assert.True(fixture.Play(fixture.Me, Guildies).Accepted);
        var question = fixture.Question();
        Assert.Equal(fixture.Opponent, question.Player);
        Assert.Equal(3, question.Options.Count);
        fixture.Answer(VCardEffectFixture.Option(mascot));
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(Pile(fixture.Me), fixture.Card(mascot.Id).Zone);
        Assert.Equal(library - 1, fixture.Zone(Library(fixture.Me)).Count);
        Assert.Equal(1, Mana(fixture, fixture.Me));
    }

    [Fact]
    public void HuntersMoonJuniperDiscardsAHandCardAndBurnsASpotAndNothingWithAnEmptyHand()
    {
        foreach (var cards in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Juniper], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var juniper = fixture.Place(fixture.Me, Juniper, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (!cards)
            {
                foreach (var id in fixture.Hand(fixture.Me))
                    fixture.Engine.Runtime.MoveCard(id, Library(fixture.Me));
            }

            var (hand, pile) = (fixture.Hand(fixture.Me).Count, fixture.Zone(Pile(fixture.Me)).Count);
            Assert.True(fixture.Engine.Submit(LockOf(juniper)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(hand - (cards ? 1 : 0), fixture.Hand(fixture.Me).Count);
            Assert.Equal(pile + (cards ? 1 : 0), fixture.Zone(Pile(fixture.Me)).Count);
            var burn = VCardTokens.SpotKey(VCardTokens.Burn, VCardRules.ActiveSpot(fixture.Opponent));
            Assert.Equal(cards ? 1 : 0, fixture.State.Player(fixture.Opponent).Resources[burn]);
        }
    }

    [Fact]
    public void DyaRikkuAddsXRevealedCardsAndPutsTheRestBackOnTop()
    {
        foreach (var points in new[] { 1, 0 })
        {
            var fixture = new VCardEffectFixture([DyaRikku, .. Deep(Water, Pestonini)], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var rikku = fixture.Place(fixture.Me, DyaRikku, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var mascot = OnTop(fixture, fixture.Me, Pestonini);
            fixture.State.Player(fixture.Opponent).Life = points;
            var (hand, library) = (fixture.Hand(fixture.Me).Count, fixture.Zone(Library(fixture.Me)).Count);

            Assert.True(fixture.Engine.Submit(LockOf(rikku)).Accepted);
            if (points > 0)
                fixture.Answer(VCardEffectFixture.Option(mascot));
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(hand + points, fixture.Hand(fixture.Me).Count);
            Assert.Equal(library - points, fixture.Zone(Library(fixture.Me)).Count);
            Assert.Equal(points > 0 ? ZoneKind.Hand : ZoneKind.Library, fixture.Card(mascot.Id).Zone.Kind);
        }
    }

    [Fact]
    public void ApricotsOpponentMayTakeOneRevealedCardAndTheRestIsDiscarded()
    {
        foreach (var take in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Apricot], Deep(Fire, Pestonini));
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var mascot = OnTop(fixture, fixture.Opponent, Pestonini);
            var vt = OnTop(fixture, fixture.Opponent, Fire);

            Assert.True(fixture.Play(fixture.Me, Apricot).Accepted);
            var question = fixture.Question();
            Assert.Equal(fixture.Opponent, question.Player);
            fixture.Answer(take ? [VCardEffectFixture.Option(mascot)] : []);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(take ? ZoneId.Of(ZoneKind.Hand, fixture.Opponent) : Pile(fixture.Opponent), fixture.Card(mascot.Id).Zone);
            Assert.Equal(Pile(fixture.Opponent), fixture.Card(vt.Id).Zone);
        }
    }

    [Fact]
    public void FufuChoosesTwoAndNothingWhenItsActiveVtDoesNotMatchTheWorld()
    {
        foreach (var matching in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Fufu, WaterWorld, Fire], []);
            var active = fixture.Place(fixture.Me, matching ? Water : Fire, VCardRules.ActiveSpot(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.Place(fixture.Me, WaterWorld, VCardRules.WorldSpot);
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Fufu).Accepted);
            if (matching)
            {
                var question = fixture.Question();
                Assert.Equal(DecisionKind.ChooseMode, question.Kind);
                Assert.Equal(["choice:0", "choice:1", "choice:2"], question.Options.Select(option => option.Id)); // none of them costs the chooser
                fixture.Answer("choice:0", "choice:1");
            }

            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(matching ? 1 : 0, fixture.Card(theirs.Id).CounterTotal(VCardTokens.Exalt));
            Assert.Equal(matching ? 1 : 0, fixture.State.Cards.All().Where(card => card.Controller == fixture.Me).Sum(card => card.CounterTotal(VCardTokens.Bless)));
            Assert.Equal(0, fixture.Card(active.Id).CounterTotal(VCardTokens.Exalt));
        }
    }

    [Fact]
    public void PenaltyShotPumpsAnEvolvedVtAndRemovesItsStatusEffectAndNothingWithoutOne()
    {
        foreach (var evolved in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([PenaltyShot, Monarch9], []);
            var active = fixture.Place(fixture.Me, evolved ? Monarch9 : Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var shot = fixture.Place(fixture.Me, PenaltyShot, ZoneId.OfSlot(ZoneKind.AttachedSupport, fixture.Me, 0));
            shot.AttachedTo = active.Id;
            fixture.ToMain(fixture.Me);
            active.Counters.Add(new Counter(VCardTokens.Decay, 1));
            var before = fixture.PowerLevel(fixture.Card(active.Id));

            Assert.True(fixture.Engine.Submit(LockOf(shot)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(evolved ? 0 : 1, fixture.Card(active.Id).CounterTotal(VCardTokens.Decay));
            Assert.Equal(before + (evolved ? 1 : 0), fixture.PowerLevel(fixture.Card(active.Id)));
        }
    }

    [Fact]
    public void YocciMillsOneAndSwapsTwoVtsWithoutAPairedMascotNoBonus()
    {
        var fixture = new VCardEffectFixture([Yocci], []);
        var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var back = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var library = fixture.Zone(Library(fixture.Me)).Count;
        var (activeSpot, backSpot) = (active.Zone, back.Zone);

        Assert.True(fixture.Play(fixture.Me, Yocci).Accepted); // Yocci itself takes Backstage Spot 2
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(library - 1, fixture.Zone(Library(fixture.Me)).Count);
        var moved = (fixture.Card(active.Id).Zone != activeSpot ? 1 : 0) + (fixture.Card(back.Id).Zone != backSpot ? 1 : 0);
        Assert.True(moved >= 1); // two of its VTubers swapped places
        Assert.All(new[] { active, back }, card => Assert.Equal(0, fixture.PowerLevel(fixture.Card(card.Id))));
    }

    [Fact]
    public void CimpLetsTheOpponentFlipAndDrawPerSuccessAndGeneratesByTheOutcome()
    {
        var seen = new HashSet<bool>();
        for (var seed = 1UL; seed <= 16 && seen.Count < 2; seed++)
        {
            var fixture = new VCardEffectFixture([Cimp], [], seed: seed);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var (mine, theirs, lines) = (fixture.Hand(fixture.Me).Count, fixture.Hand(fixture.Opponent).Count, fixture.State.EventLines.Count);

            Assert.True(fixture.Play(fixture.Me, Cimp).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            var crit = fixture.State.EventLines.Skip(lines).Last(line => line.Contains("Crit(2)", StringComparison.Ordinal));
            var successes = int.Parse(System.Text.RegularExpressions.Regex.Match(crit, @"Crit\(2\): (?<s>\d+) success").Groups["s"].Value);
            seen.Add(successes == 2);
            Assert.Equal(mine, fixture.Hand(fixture.Me).Count); // -1 played, +1 drawn
            Assert.Equal(theirs + successes, fixture.Hand(fixture.Opponent).Count);
            Assert.Equal(successes == 2 ? 2 : 1, Mana(fixture, fixture.Me));
        }

        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void SpoofMayDiscardAnElectricWorldToDrawTwo()
    {
        foreach (var accept in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Spoof, QuinnBenet, QuinnBenet, ElectricWorld], []);
            fixture.Place(fixture.Me, QuinnBenet, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, QuinnBenet, VCardRules.BackstageSlot(fixture.Me, 0)); // Circuit
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.Place(fixture.Me, ElectricWorld, VCardRules.WorldSpot);
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Play(fixture.Me, Spoof).Accepted);
            fixture.Answer(accept ? "yes" : "no");
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(accept ? 0 : 1, fixture.State.Zone(VCardRules.WorldSpot).Count);
            Assert.Equal(hand - 1 + (accept ? 2 : 0), fixture.Hand(fixture.Me).Count);
        }
    }
}
