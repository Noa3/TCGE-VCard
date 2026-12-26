// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The reader and engine families of rules version 10 (round 4), each run through <see cref="MatchEngine"/> with real
/// catalogue cards and submitted actions, each with a case where it must not happen; questions are answered in the
/// test. Cards are named by id only here, never in the module.
/// </summary>
public sealed class VCardEffectRound4Tests
{
    private static ActivateAbilityAction LockOf(CardInstance card) =>
        new() { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = card.Controller };

    private static ZoneId Graveyard(PlayerId player) => ZoneId.Of(ZoneKind.Graveyard, player);

    private static ZoneId Library(PlayerId player) => ZoneId.Of(ZoneKind.Library, player);

    private static ZoneId Hand(PlayerId player) => ZoneId.Of(ZoneKind.Hand, player);

    // ------------------------------------------------------------------ the fixture's own shape

    [Fact]
    public void TheFixtureFillersAreBlankBodies()
    {
        // Every fixture of the effect tests relies on its fillers doing nothing: a PL8 of the right element with no effect the
        // reader runs. The fixture's own catalogue copy sees to that, so a family may admit either printed card.
        var fixture = new VCardEffectFixture([], []);
        foreach (var (filler, element) in new[] { (VCardEffectFixture.WaterFiller, "Water"), (VCardEffectFixture.FireFiller, "Fire") })
        {
            var card = VCardEffectFixture.Catalogue.Require(filler);
            Assert.Equal((VCardCardKind.Vt, 8, element), (card.Kind, card.PowerLevel ?? 0, card.Element));
            var reading = fixture.Rules.ReadingOf(filler);
            Assert.False(reading.Supported, $"{filler} ({card.Name}) runs its effect now; choose another filler.");
        }
    }

    // ------------------------------------------------------------------ reviewed maybe-rule cards (data decision)

    private const string DyaRikku = "vcard:rs-103";       // Vt Lock: Coin Pile twice. (maybe-rule, reviewed: rule)
    private const string HuntersMoon = "vcard:fp-076";    // Vt PL10: a quotation (maybe-rule, reviewed: flavour)
    private const string BaoTheWhale = "vcard:rs-004";    // Vt Lock: Undertow 1. (maybe-rule, reviewed: rule)

    [Fact]
    public void AMaybeRuleCardReviewedAsARuleRunsAndOneReviewedAsFlavourCarriesNoEffect()
    {
        var fixture = new VCardEffectFixture([DyaRikku, HuntersMoon], []);
        var dya = fixture.Place(fixture.Me, DyaRikku, VCardRules.ActiveSpot(fixture.Me));
        fixture.ToMain(fixture.Me);

        Assert.Contains(VCardRules.SupportedTag, fixture.Rules.GetCardKeywordsForView(fixture.State, dya)!);
        Assert.True(fixture.Engine.Submit(LockOf(dya)).Accepted);
        Assert.Equal(2, fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins]); // "Coin Pile twice."

        // The quotation is flavour text (4.5.3): [v1, the lead's decision r1223] nothing to execute, so it is read as an empty
        // program; the view tags it like any flavour text - with nothing at all, neither supported nor refused.
        Assert.True(fixture.Rules.ReadingOf(HuntersMoon).Supported);
        Assert.Empty(fixture.Rules.ReadingOf(HuntersMoon).Program!.Abilities);
        var quote = fixture.Card(fixture.InHand(fixture.Me, HuntersMoon));
        Assert.DoesNotContain(fixture.Rules.GetCardKeywordsForView(fixture.State, quote)!,
            tag => tag == VCardRules.SupportedTag || tag.StartsWith(VCardRules.RefusedTagPrefix, StringComparison.Ordinal));
        Assert.True(fixture.Rules.ReadingOf(BaoTheWhale).Supported);
    }

    // ------------------------------------------------------------------ Unity counts cards, not names (8.1)

    private const string Geega8 = "vcard:fp-206";  // Vt PL8 Snap: Unity(2): -1 PL to up to 2 Backstage VT's your Opp. controls. Unity(3): ...
    private const string Geega9 = "vcard:fp-207";  // the PL9 of the same VTuber: another card with the same name

    [Fact]
    public void UnityCountsUniqueCardsSoTwoCardsWithOneNameCountTwiceAndTwoCopiesOnce()
    {
        // PL9 Templar GEEGA in the Active Spot (it keeps its PL8's Unity, 4.1.1.3g) and a PL8 Templar GEEGA played:
        // two different cards with Unity that share a name - Unity(2) holds. The opponent has an Active VTuber, so their
        // Backstage VTubers stay where they are (1.1.0.5 would move one up into an empty Active Spot, rules 10).
        var fixture = new VCardEffectFixture([Geega8, Geega9], []);
        fixture.Place(fixture.Me, Geega9, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        var left = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(fixture.Opponent, 0));
        var right = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(fixture.Opponent, 1));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, Geega8).Accepted);
        var question = fixture.Question();
        Assert.Contains("-1 PL to up to 2 Backstage VT", question.Prompt);
        fixture.Answer(VCardEffectFixture.Option(left), VCardEffectFixture.Option(right));
        Assert.Equal((-1, -1), (fixture.PowerLevel(left), fixture.PowerLevel(right)));
        Assert.Equal(0, left.CounterTotal(VCardTokens.Exalt)); // Unity(3) does not hold with two unique cards

        // Two copies of the same card satisfy a single Unity condition: nothing happens.
        var copies = new VCardEffectFixture([Geega8, Geega8], []);
        copies.Place(copies.Me, Geega8, VCardRules.ActiveSpot(copies.Me));
        copies.Place(copies.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(copies.Opponent));
        var other = copies.Place(copies.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(copies.Opponent, 0));
        copies.ToMain(copies.Me);
        Assert.True(copies.Play(copies.Me, Geega8).Accepted);
        Assert.Empty(copies.State.PendingDecisions);
        Assert.Equal(ZoneKind.Backstage, other.Zone.Kind); // a target was there: Unity(2) is what did not hold
        Assert.Equal(0, copies.PowerLevel(other));
    }

    // ------------------------------------------------------------------ composed targets and conditions

    private const string Meathead = "vcard:rs-139";   // Mascot Lock: +1 PL to VT's you control with Food.
    private const string Cleo = "vcard:fp-061";       // Mascot Lock: -1 PL to a VT your Opp. controls. If that VT is Buffed, draw 2 cards.

    [Fact]
    public void AComposedTargetNamesOnlyTheVtubersInItsState()
    {
        var fixture = new VCardEffectFixture([Meathead], []);
        var fed = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        var hungry = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, 0));
        var mascot = fixture.Place(fixture.Me, Meathead, VCardRules.MascotSpot(fixture.Me));
        fed.Counters.Add(new Counter(VCardTokens.Food, 1));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Engine.Submit(LockOf(mascot)).Accepted);

        // "+1 PL to VT's you control with Food": the fed VTuber only, nobody is asked (a fixed target).
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal((1, 0), (fixture.PowerLevel(fed), fixture.PowerLevel(hungry)));
    }

    [Fact]
    public void AConditionOnThatVtReadsTheVtuberTheInstructionBeforeItHit()
    {
        foreach (var buffed in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Cleo], []);
            var mascot = fixture.Place(fixture.Me, Cleo, VCardRules.MascotSpot(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
            if (buffed)
                theirs.Counters.Add(new Counter(VCardTokens.Food, 1)); // Food is a Buff (8.2.6)
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Engine.Submit(LockOf(mascot)).Accepted);

            // "-1 PL to a VT your Opp. controls. If that VT is Buffed, draw 2 cards."
            Assert.Equal(-1, fixture.PowerLevel(theirs));
            Assert.Equal(buffed ? hand + 2 : hand, fixture.Hand(fixture.Me).Count);
        }
    }

    // ------------------------------------------------------------------ Worlds: "a player's turn", "players" (8.3.3.3)

    private const string StreamRoom = "vcard:dc-248"; // World: At the start of a player's turn, that player discards 1 card from their hand and draws 1 card.
    private const string HolyGrail = "vcard:dc-246";  // World: At the end of a player's turn, if that player has more than 8 cards ... discard down to 8 cards.
    private const string Lab = "vcard:fp-237";        // World: start: +1 PL to that player's Active VT; end: if they did not play 2 Supports, -1 PL.

    [Fact]
    public void AWorldsStartOfTurnEffectIsEveryPlayersAndTheirHandIsTheirs()
    {
        var fixture = new VCardEffectFixture([StreamRoom], []);
        fixture.Place(fixture.Me, StreamRoom, VCardRules.WorldSpot);
        fixture.ToMain(fixture.Me);
        var theirHand = fixture.Hand(fixture.Opponent).Count;
        var theirPile = fixture.Zone(Graveyard(fixture.Opponent)).Count;

        // The opponent's turn: "that player" is the Active Player (8.3.3.3) - they discard one and draw one, then
        // draw their card for the turn.
        fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent && fixture.State.Phase == VCardRules.PhaseMain, "their Main");
        Assert.Equal(theirPile + 1, fixture.Zone(Graveyard(fixture.Opponent)).Count);
        Assert.Equal(theirHand + 1, fixture.Hand(fixture.Opponent).Count);

        // Without a card to discard, the comma chain (4.5.2.2) draws nothing either.
        foreach (var id in fixture.Hand(fixture.Me))
            fixture.Engine.Runtime.MoveCard(id, Graveyard(fixture.Me));
        var library = fixture.Zone(Library(fixture.Me)).Count;
        fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Me && fixture.State.Phase == VCardRules.PhaseMain, "my next Main");
        Assert.Equal(library - 1, fixture.Zone(Library(fixture.Me)).Count); // the Draw Phase's card only
        Assert.Single(fixture.Hand(fixture.Me));
    }

    [Fact]
    public void AWorldsEndOfTurnEffectDiscardsDownToItsNumberOnlyAboveIt()
    {
        var fixture = new VCardEffectFixture([HolyGrail], []);
        fixture.Place(fixture.Me, HolyGrail, VCardRules.WorldSpot);
        fixture.ToMain(fixture.Me);
        foreach (var id in fixture.Zone(Library(fixture.Me)).Take(10 - fixture.Hand(fixture.Me).Count))
            fixture.Engine.Runtime.MoveCard(id, Hand(fixture.Me));
        Assert.Equal(10, fixture.Hand(fixture.Me).Count);

        Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.Me }).Accepted);
        var question = fixture.Question();
        Assert.Equal((DecisionKind.ChooseCard, 2, 2), (question.Kind, question.MinSelections, question.MaxSelections));
        fixture.Answer(question.Options[0].Id, question.Options[1].Id);
        Assert.Equal(8, fixture.Hand(fixture.Me).Count);

        // The opponent ends their turn with eight cards (seven and one drawn): nothing is discarded, nobody is asked.
        fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent && fixture.State.Phase == VCardRules.PhaseTurnEnd, "their End");
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(8, fixture.Hand(fixture.Opponent).Count);
    }

    [Fact]
    public void AWorldWithTwoHeadsRunsEachOnItsOwnEvent()
    {
        var fixture = new VCardEffectFixture([Lab], []);
        var mine = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        var theirs = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.Place(fixture.Me, Lab, VCardRules.WorldSpot);
        fixture.ToMain(fixture.Me);

        // My turn ends without two Supports: -1 PL to my Active VT; the opponent's turn starts: +1 PL to theirs.
        fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent && fixture.State.Phase == VCardRules.PhaseDraw, "their Draw");
        Assert.Equal(-1, fixture.PowerLevel(mine));
        Assert.Equal(1, fixture.PowerLevel(theirs));
    }

    // ------------------------------------------------------------------ "X or Y", an Ally attached to the opponent

    private const string Bradley = "vcard:rs-144";  // Mascot Snap: Ash Self 12. Burn any VT spot or draw 1 card.
    private const string Smolcci = "vcard:rs-147";  // Mascot Snap: Discard an Ally attached to one of your Opp's VT.
    private const string PlusOneAlly = "vcard:aw-245"; // Support Ally: +1 PL. Lock: ...

    [Fact]
    public void XOrYLetsTheResolvingPlayerChooseAndItsGateStillHolds()
    {
        var fixture = new VCardEffectFixture([Bradley, Bradley], []);
        fixture.ToMain(fixture.Me);
        var hand = fixture.Hand(fixture.Me).Count;

        // Ash Self 12 does not hold yet: nothing is asked.
        Assert.True(fixture.Play(fixture.Me, Bradley).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(hand - 1, fixture.Hand(fixture.Me).Count);

        foreach (var id in fixture.Zone(Library(fixture.Me)).Take(12))
            fixture.Engine.Runtime.MoveCard(id, Graveyard(fixture.Me));
        fixture.Engine.Submit(new PassPriorityAction { Player = fixture.Me });
        fixture.ToMain(fixture.Me);
        hand = fixture.Hand(fixture.Me).Count;
        Assert.True(fixture.Play(fixture.Me, Bradley).Accepted);
        var question = fixture.Question();
        Assert.Equal(DecisionKind.ChooseOne, question.Kind);
        Assert.Equal(fixture.Me, question.Player);
        Assert.Equal(["\"Burn any VT spot\"", "\"draw 1 card\""], question.Options.Select(option => option.Label)); // quoted: the card's words
        fixture.Answer("choice:1");
        Assert.Equal(hand, fixture.Hand(fixture.Me).Count); // one played, one drawn
    }

    [Fact]
    public void AnAllyAttachedToTheOpponentIsDiscardedAndWithoutOneNothingHappens()
    {
        var fixture = new VCardEffectFixture([Smolcci, Smolcci], [PlusOneAlly]);
        fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        var ally = fixture.Place(fixture.Opponent, PlusOneAlly, ZoneId.OfSlot(ZoneKind.AttachedSupport, fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, Smolcci).Accepted);
        Assert.Equal(ZoneKind.Graveyard, ally.Zone.Kind);

        // No Ally left: nothing to discard, no question.
        fixture.Engine.Submit(new PassPriorityAction { Player = fixture.Me });
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, Smolcci).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
    }

    // ------------------------------------------------------------------ conditions on the turn's history and the board

    private const string Camila = "vcard:fp-098";     // Vt Snap: Jolt: If you Locked 2 or more VT's this turn, +2 PL to a VT you control.
    private const string Yuzu = "vcard:rs-070";       // Vt Lock: If Opp. has a Burn, draw 1 card.
    private const string Benson = "vcard:dc-144";     // Mascot Snap: -1 PL to all VT's that are Fractured. If this affected 2 or more VT's, draw 1 card.
    private const string Cosmic = "vcard:fp-248";     // Support Boost: If your Active VT and the Active World are the same Element, Generate(1).
    private const string Gary = "vcard:fp-201";       // Mascot Passive: At the end of your turn, +1 PL to your Active VT if you Generated this turn.
    private const string CrystalCove = "vcard:aw-214"; // World, Water (its text is refused: a blank World here)
    private const string Crimson = "vcard:aw-220";    // World, Fire (Strombolian Cradle: its evolve rule never acts here; Crimson Festival runs since final6)
    private const string Nyanners = "vcard:fp-110";   // Vt Lock: If your Opp. Locked an Ally or Mascot last turn, you may search ... Crit: Swap ...
    private const string Vienna = "vcard:dc-185";     // Vt Lock: -1 PL to a VT. If that VT has less than 9 PL, Bless a VT you control.
    private const string Guumi = "vcard:aw-152";      // Mascot Lock: If you triggered Fuel this turn, +2 PL to that VT.
    private const string Dreamer = "vcard:dc-184";    // Vt: Discard 1 card from your hand, Bless a VT you control, +1 PL to that VT.

    [Fact]
    public void ATurnHistoryConditionCountsTheVtubersLockedThisTurn()
    {
        foreach (var locks in new[] { 2, 1 })
        {
            var fixture = new VCardEffectFixture([Camila, Yuzu, Yuzu], []);
            var lockable = new[]
            {
                fixture.Place(fixture.Me, Yuzu, VCardRules.ActiveSpot(fixture.Me)),
                fixture.Place(fixture.Me, Yuzu, VCardRules.BackstageSlot(fixture.Me, 0)),
            };
            fixture.ToMain(fixture.Me);
            foreach (var vt in lockable.Take(locks))
                Assert.True(fixture.Engine.Submit(LockOf(vt)).Accepted);
            Assert.Empty(fixture.State.PendingDecisions); // Yuzu: the opponent has no Burn, nothing happens

            // Camila is the first card played (Jolt); "If you Locked 2 or more VT's this turn, +2 PL to a VT you control."
            Assert.True(fixture.Play(fixture.Me, Camila).Accepted);
            if (locks == 2)
            {
                var question = fixture.Question();
                Assert.Contains(VCardEffectFixture.Option(lockable[0]), question.Options.Select(option => option.Id));
                fixture.Answer(VCardEffectFixture.Option(lockable[0]));
                Assert.Equal(2, fixture.PowerLevel(lockable[0]));
            }
            else
            {
                Assert.Empty(fixture.State.PendingDecisions);
                Assert.All(lockable, vt => Assert.Equal(0, fixture.PowerLevel(vt)));
            }
        }
    }

    [Fact]
    public void AConditionOnTheOpponentsBoardReadsTheirBurnsAndTheVtubersASentenceChanged()
    {
        // Yuzu: "If Opp. has a Burn, draw 1 card." - a Burn on the opponent's Active spot, then none.
        foreach (var burned in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Yuzu], []);
            var yuzu = fixture.Place(fixture.Me, Yuzu, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
            if (burned)
                fixture.State.Player(fixture.Opponent).Resources.Add(VCardTokens.SpotKey(VCardTokens.Burn, VCardRules.ActiveSpot(fixture.Opponent)), 1);
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;
            Assert.True(fixture.Engine.Submit(LockOf(yuzu)).Accepted);
            Assert.Equal(burned ? hand + 1 : hand, fixture.Hand(fixture.Me).Count);
        }

        // Benson: "-1 PL to all VT's that are Fractured. If this affected 2 or more VT's, draw 1 card."
        foreach (var fractured in new[] { 2, 1 })
        {
            var fixture = new VCardEffectFixture([Benson], []);
            var spots = new[] { VCardRules.ActiveSpot(fixture.Opponent), VCardRules.BackstageSlot(fixture.Opponent, 0) };
            var theirs = spots.Select(spot => fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, spot)).ToList();
            foreach (var spot in spots.Take(fractured))
                fixture.State.Player(fixture.Opponent).Resources.Add(VCardTokens.SpotKey(VCardTokens.Fracture, spot), 1);
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Play(fixture.Me, Benson).Accepted);
            Assert.Equal(fractured == 2 ? new[] { -1, -1 } : new[] { -1, 0 }, theirs.Select(fixture.PowerLevel).ToArray());
            Assert.Equal(fractured == 2 ? hand : hand - 1, fixture.Hand(fixture.Me).Count); // played, and drawn only for 2
        }
    }

    [Fact]
    public void TheActiveWorldsElementDecidesAMatchAndAnEndOfTurnConditionReadsTheGenerate()
    {
        foreach (var (world, matches) in new[] { (CrystalCove, true), (Crimson, false) })
        {
            var fixture = new VCardEffectFixture([Cosmic, Gary, world], []);
            var active = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, Gary, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Me, world, VCardRules.WorldSpot);
            fixture.ToMain(fixture.Me);
            var mana = fixture.State.Player(fixture.Me).Resources[VCardTokens.Mana];

            // Cosmic Influence: "If your Active VT and the Active World are the same Element, Generate(1)."
            Assert.True(fixture.Play(fixture.Me, Cosmic).Accepted);
            Assert.Equal(matches ? mana + 1 : mana, fixture.State.Player(fixture.Me).Resources[VCardTokens.Mana]);

            // Gary: "At the end of your turn, +1 PL to your Active VT if you Generated this turn."
            fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent, "their turn");
            Assert.Equal(matches ? 1 : 0, fixture.PowerLevel(active));
        }
    }

    [Fact]
    public void LastTurnIsTheOpponentsTurnBeforeThisOne()
    {
        foreach (var theyLocked in new[] { true, false })
        {
            // A World deep in my deck, below the opening hand and the draws: the search has a card to find either way.
            var fixture = new VCardEffectFixture([Nyanners, .. Enumerable.Repeat(VCardEffectFixture.WaterFiller, 15), CrystalCove], [Meathead]);
            var nyanners = fixture.Place(fixture.Me, Nyanners, VCardRules.ActiveSpot(fixture.Me));
            var theirMascot = fixture.Place(fixture.Opponent, Meathead, VCardRules.MascotSpot(fixture.Opponent));
            fixture.ToMain(fixture.Opponent);
            if (theyLocked)
                Assert.True(fixture.Engine.Submit(LockOf(theirMascot)).Accepted); // Meathead: no VT with Food, nothing else
            fixture.ToMain(fixture.Me);

            // "If your Opp. Locked an Ally or Mascot last turn, you may search your deck for a World or Reinforcement."
            Assert.Contains(fixture.Zone(Library(fixture.Me)), id => fixture.State.Cards.GetDefinition(id).Id == CrystalCove);
            Assert.True(fixture.Engine.Submit(LockOf(nyanners)).Accepted);
            if (theyLocked)
            {
                var question = fixture.Question();
                Assert.Equal(DecisionKind.YesNo, question.Kind);
                fixture.Answer("no");
            }

            // "Crit: Swap the position of 2 of your VT's." - one VTuber: nothing to swap whatever the coin says.
            Assert.Empty(fixture.State.PendingDecisions);
        }
    }

    [Fact]
    public void AConditionOnThatVtReadsItsPowerLevelAfterTheInstructionBeforeIt()
    {
        // Dreamer Vienna: "-1 PL to a VT. If that VT has less than 9 PL, Bless a VT you control."
        foreach (var strong in new[] { false, true })
        {
            var fixture = new VCardEffectFixture([Vienna], []);
            var vienna = fixture.Place(fixture.Me, Vienna, VCardRules.ActiveSpot(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
            if (strong)
                theirs.Counters.Add(new Counter(VCardTokens.PowerLevel, 3)); // PL 11, 10 after the -1
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Engine.Submit(LockOf(vienna)).Accepted);
            fixture.Answer(VCardEffectFixture.Option(theirs));
            Assert.Equal(strong ? 2 : -1, fixture.PowerLevel(theirs));
            Assert.Equal(strong ? 0 : 1, vienna.CounterTotal(VCardTokens.Bless)); // the only VT I control: no question
        }
    }

    [Fact]
    public void ThatVtWithNothingBeforeItToNameIsRefusedRatherThanRunEmpty()
    {
        var rules = new VCardRules(VCardEffectFixture.Catalogue);

        // Guumi: "If you triggered Fuel this turn, +2 PL to that VT." - [v1, the lead's reading r1223] the turn ledger now keeps
        // the VTuber whose Fuel it was, and the line first names it: never an instruction without its VTuber.
        var guumi = rules.ReadingOf(Guumi);
        Assert.True(guumi.Supported);
        Assert.Equal(VCardInstructionKind.ChooseFueledVt, guumi.Program!.Abilities.Single().Lines.Single().Steps[0].Kind);

        // "Bless a VT you control, +1 PL to that VT": the instruction before it names the VTuber.
        Assert.True(rules.ReadingOf(Dreamer).Supported);
    }

    // ------------------------------------------------------------------ "Choose one:", the opponent's hand, the World's owner

    private const string FireGuardian = "vcard:rs-174"; // Support Boost: Choose one: Search your deck for a Fire VT that evolves from one on your Backstage, OR ... a Fire PL8 VT.
    private const string Trickywi8 = "vcard:rs-064";    // Fire PL8 (placed, not played)
    private const string Trickywi9 = "vcard:rs-065";    // its PL9 (flavour text)
    private const string FeFe9 = "vcard:rs-050";        // a Fire PL9 whose PL8 is not on the Backstage (flavour text)
    private const string MassiveLegend = "vcard:aw-241"; // Support Boost: If your Opp. has more than 7 cards in their hand, they discard back down to 7.
    private const string Demoknight = "vcard:fp-145";   // Mascot Echo: If the Active World was played by your Opp., Bolster a VT you control, +1 PL to a different VT you control.

    [Fact]
    public void ChooseOneOffersEachAlternativeAndTheEvolutionSearchFindsOnlyTheBackstagesNextForms()
    {
        foreach (var pick in new[] { 0, 1 })
        {
            var fixture = new VCardEffectFixture(
                [FireGuardian, Trickywi8, VCardEffectFixture.FireFiller, .. Enumerable.Repeat(VCardEffectFixture.WaterFiller, 15), Trickywi9, FeFe9, Trickywi8], []);
            fixture.Place(fixture.Me, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, Trickywi8, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, FireGuardian).Accepted);
            var choose = fixture.Question();
            Assert.Equal((DecisionKind.ChooseOne, fixture.Me), (choose.Kind, choose.Player));
            Assert.Equal(
                ["\"Search your deck for a Fire VT that evolves from one on your Backstage\"", "\"Search your deck for a Fire PL8 VT\""],
                choose.Options.Select(option => option.Label));
            fixture.Answer($"choice:{pick}");

            // The one card each alternative may find: the PL9 of the Backstage PL8 (not FeFe's PL9), or the Fire PL8.
            var expected = pick == 0 ? Trickywi9 : Trickywi8;
            if (fixture.State.PendingDecisions.Count > 0)
            {
                var search = fixture.Question();
                Assert.All(search.Options, option =>
                    Assert.Equal(expected, fixture.State.Cards.GetDefinition(new CardInstanceId(long.Parse(option.Id[5..]))).Id));
                fixture.Answer(search.Options[0].Id);
            }

            Assert.Contains(fixture.Hand(fixture.Me), id => fixture.State.Cards.GetDefinition(id).Id == expected);
            Assert.DoesNotContain(fixture.Hand(fixture.Me), id => fixture.State.Cards.GetDefinition(id).Id == FeFe9);
        }
    }

    [Fact]
    public void TheOpponentDiscardsBackDownToSevenOnlyAboveSeven()
    {
        foreach (var extra in new[] { 2, 0 })
        {
            var fixture = new VCardEffectFixture([MassiveLegend], []);
            fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
            fixture.ToMain(fixture.Me);
            var theirs = fixture.Hand(fixture.Opponent);
            foreach (var id in fixture.Zone(Library(fixture.Opponent)).Take(7 + extra - theirs.Count))
                fixture.Engine.Runtime.MoveCard(id, Hand(fixture.Opponent));
            foreach (var id in fixture.Hand(fixture.Opponent).Skip(7 + extra))
                fixture.Engine.Runtime.MoveCard(id, Library(fixture.Opponent));
            Assert.Equal(7 + extra, fixture.Hand(fixture.Opponent).Count);

            Assert.True(fixture.Play(fixture.Me, MassiveLegend).Accepted);
            if (extra > 0)
            {
                // "they discard back down to 7": the opponent chooses which.
                var question = fixture.Question();
                Assert.Equal((fixture.Opponent, DecisionKind.ChooseCard, extra, extra),
                    (question.Player, question.Kind, question.MinSelections, question.MaxSelections));
                fixture.Answer(question.Options.Take(extra).Select(option => option.Id).ToArray());
            }

            Assert.Empty(fixture.State.PendingDecisions);
            Assert.Equal(7, fixture.Hand(fixture.Opponent).Count);
        }
    }

    [Fact]
    public void TheWorldsOwnerDecidesAndADifferentVtIsDifferentFromTheOneBefore()
    {
        foreach (var theirWorld in new[] { true, false })
        {
            var fixture = theirWorld
                ? new VCardEffectFixture([Demoknight], [Crimson])
                : new VCardEffectFixture([Demoknight, Crimson], []);
            var first = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
            var second = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(theirWorld ? fixture.Opponent : fixture.Me, Crimson, VCardRules.WorldSpot);
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Demoknight).Accepted);
            if (!theirWorld)
            {
                Assert.Empty(fixture.State.PendingDecisions);
                Assert.Equal((0, 0), (first.CounterTotal(VCardTokens.Bolster), fixture.PowerLevel(second)));
                continue;
            }

            // "Bolster a VT you control, +1 PL to a different VT you control": the second is not the Bolstered one.
            fixture.Answer(VCardEffectFixture.Option(first));
            Assert.Empty(fixture.State.PendingDecisions);
            Assert.Equal((1, 0, 0, 1),
                (first.CounterTotal(VCardTokens.Bolster), fixture.PowerLevel(first), second.CounterTotal(VCardTokens.Bolster), fixture.PowerLevel(second)));
        }
    }

    // ------------------------------------------------------------------ after combat / winning combat on the Backstage, named Allies, statics

    private const string Buffpup = "vcard:rs-025";     // Vt Passive: If this is on your Backstage after combat, +1 PL to 2 of your VT.
    private const string Megalodon = "vcard:rs-016";   // Vt Passive: If this is on your Backstage when you win combat, your Opp. discards a Support from their hand.
    private const string Cyanide = "vcard:rs-181";     // Support Ally: +1 PL. Lock: If Happiness-Chan is attached to this VT, discard the top card of your Opp's deck.
    private const string Happiness = "vcard:rs-182";   // Support Ally: +1 PL. Lock: If Cyanide-Chan is attached to this VT, draw 1 card.
    private const string Arielle = "vcard:dc-065";     // Vt Passive: While your Opp's Backstage is full, -2 PL to your Opp's Active VT.

    private static void PlayOneRound(VCardEffectFixture fixture) =>
        fixture.PassUntil(() => fixture.State.TurnNumber == 1 + 2 * VCardFormat.Standard.TurnsPerRound, "the second round");

    [Fact]
    public void AnAfterCombatHeadOnTheBackstageRunsOnceTheActiveVtubersLeft()
    {
        foreach (var onBackstage in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Buffpup], []);
            var spots = onBackstage
                ? new[] { VCardRules.ActiveSpot(fixture.Me), VCardRules.BackstageSlot(fixture.Me, 1) }
                : new[] { VCardRules.BackstageSlot(fixture.Me, 0), VCardRules.BackstageSlot(fixture.Me, 1) };
            var buffpup = fixture.Place(fixture.Me, Buffpup, onBackstage ? VCardRules.BackstageSlot(fixture.Me, 0) : VCardRules.ActiveSpot(fixture.Me));
            var others = spots.Select(spot => fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, spot)).ToList();
            var riser = others[1];
            riser.Counters.Add(new Counter(VCardTokens.PowerLevel, 2)); // the strongest Backstage VT moves up (7.4.1.2)
            (onBackstage ? others[0] : buffpup).Counters.Add(new Counter(VCardTokens.PowerLevel, 5)); // my Active wins: no tie
            fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);

            PlayOneRound(fixture);

            // On the Backstage after the Active VTubers left: +1 PL to my two VTubers (the one that moved up and
            // Buffpup); as the Active VTuber it left with combat and nothing happens.
            Assert.Equal(ZoneKind.ActiveSpot, riser.Zone.Kind);
            Assert.Equal(onBackstage ? 3 : 2, fixture.PowerLevel(riser));
            if (onBackstage)
                Assert.Equal(1, fixture.PowerLevel(buffpup));
        }
    }

    [Fact]
    public void AWinCombatHeadRunsOnlyForTheWinner()
    {
        foreach (var iWin in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Megalodon], [MassiveLegend]);
            var mine = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, Megalodon, VCardRules.BackstageSlot(fixture.Me, 0));
            var theirs = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
            (iWin ? mine : theirs).Counters.Add(new Counter(VCardTokens.PowerLevel, 10));
            fixture.ToMain(fixture.Me);
            var support = fixture.InHand(fixture.Opponent, MassiveLegend);
            foreach (var id in fixture.Hand(fixture.Opponent).Where(id => id != support))
                fixture.Engine.Runtime.MoveCard(id, Library(fixture.Opponent)); // their hand stays under the limit of 7

            PlayOneRound(fixture);

            // "your Opp. discards a Support from their hand": their only Support, when I won.
            Assert.Equal(iWin ? ZoneKind.Graveyard : ZoneKind.Hand, fixture.Card(support).Zone.Kind);
        }
    }

    [Fact]
    public void ANamedAllyConditionReadsTheAlliesOnTheSameVtuber()
    {
        foreach (var both in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Happiness, Cyanide], []);
            fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
            var happiness = fixture.Place(fixture.Me, Happiness, ZoneId.OfSlot(ZoneKind.AttachedSupport, fixture.Me, 0));
            if (both)
                fixture.Place(fixture.Me, Cyanide, ZoneId.OfSlot(ZoneKind.AttachedSupport, fixture.Me, 0)); // one attached zone holds both
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;

            // Happiness-Chan: "Lock: If Cyanide-Chan is attached to this VT, draw 1 card."
            Assert.True(fixture.Engine.Submit(LockOf(happiness)).Accepted);
            Assert.Equal(both ? hand + 1 : hand, fixture.Hand(fixture.Me).Count);
        }
    }

    [Fact]
    public void AWhileStaticReadsTheOpponentsBoardForTheirActiveVtsLevel()
    {
        foreach (var full in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Arielle], []);
            fixture.Place(fixture.Me, Arielle, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
            foreach (var slot in Enumerable.Range(0, full ? 4 : 3))
                fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(fixture.Opponent, slot));
            fixture.ToMain(fixture.Me);

            // "While your Opp's Backstage is full, -2 PL to your Opp's Active VT": Layna's 8, less 2 while all four spots hold one.
            Assert.Equal(full ? 6 : 8, fixture.Rules.PowerLevelOf(fixture.State, fixture.Opponent).Total);
        }
    }

    // ------------------------------------------------------------------ counts, a discarded card back into the deck, two targets

    private const string Astro = "vcard:aw-104";     // Mascot Echo: -1 PL to up to 3 VT's you control. Draw 1 card for each VT you targeted this way.
    private const string HotPot = "vcard:aw-239";    // Support Ally: Passive: +1 PL for each Backstage VT you control. -1 PL for each Backstage VT your Opp. controls.
    private const string FeetFeet = "vcard:aw-052";  // Mascot Snap: Shuffle 1 VT from your discard pile into your deck.
    private const string Rainhoe = "vcard:rs-091";   // Vt Lock: Positive: Unlock a card you control. Negative: +1 PL to this and a Backstage VT.
    private const string Droid = "vcard:rs-157";     // Mascot Snap: Circuit: +1 PL to your Active VT and a Backstage VT.
    private const string PlusMinus = "vcard:rs-085";  // Vt Lock with Positive: and Negative: heads (Circuit counts them)

    [Fact]
    public void ACountOfTheVtubersTargetedThisWayReadsTheInstructionBefore()
    {
        foreach (var picked in new[] { 2, 0 })
        {
            var fixture = new VCardEffectFixture([Astro], []);
            var mine = new[] { VCardRules.ActiveSpot(fixture.Me), VCardRules.BackstageSlot(fixture.Me, 0), VCardRules.BackstageSlot(fixture.Me, 1) }
                .Select(spot => fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, spot)).ToList();
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Play(fixture.Me, Astro).Accepted);
            var question = fixture.Question();
            Assert.Equal((0, 3), (question.MinSelections, question.MaxSelections));
            fixture.Answer(mine.Take(picked).Select(VCardEffectFixture.Option).ToArray());

            // One drawn per VTuber the -1 PL went to; Astro itself left the hand.
            Assert.Equal(hand - 1 + picked, fixture.Hand(fixture.Me).Count);
            Assert.Equal(picked, mine.Count(vt => fixture.PowerLevel(vt) == -1));
        }
    }

    [Fact]
    public void AnAllysCountedBonusFollowsBothBackstages()
    {
        foreach (var (mineBack, theirBack) in new[] { (2, 1), (1, 3) })
        {
            var fixture = new VCardEffectFixture([HotPot], []);
            fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, HotPot, ZoneId.OfSlot(ZoneKind.AttachedSupport, fixture.Me, 0));
            foreach (var slot in Enumerable.Range(0, mineBack))
                fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, slot));
            // The opponent's Active Spot is taken, so none of their Backstage VTubers moves up into it (1.1.0.5, rules 10).
            fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
            foreach (var slot in Enumerable.Range(0, theirBack))
                fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(fixture.Opponent, slot));
            fixture.ToMain(fixture.Me);

            // "+1 PL for each Backstage VT you control. -1 PL for each Backstage VT your Opp. controls."
            Assert.Equal(mineBack - theirBack, fixture.Rules.PowerLevelOf(fixture.State, fixture.Me).ValueOf("Allies"));
        }
    }

    [Fact]
    public void ShuffleFromTheDiscardPileTakesOnlyACardOfItsKind()
    {
        foreach (var vtInPile in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([FeetFeet, MassiveLegend], []);
            fixture.ToMain(fixture.Me);
            var discarded = vtInPile
                ? fixture.Zone(Library(fixture.Me)).First(id => fixture.State.Cards.GetDefinition(id).Id == VCardEffectFixture.WaterFiller)
                : fixture.InHand(fixture.Me, MassiveLegend);
            fixture.Engine.Runtime.MoveCard(discarded, Graveyard(fixture.Me));
            var library = fixture.Zone(Library(fixture.Me)).Count;

            // "Shuffle 1 VT from your discard pile into your deck": the only VT goes back; a Support stays where it is.
            Assert.True(fixture.Play(fixture.Me, FeetFeet).Accepted);
            Assert.Empty(fixture.State.PendingDecisions);
            Assert.Equal(vtInPile ? ZoneKind.Library : ZoneKind.Graveyard, fixture.Card(discarded).Zone.Kind);
            Assert.Equal(vtInPile ? library + 1 : library, fixture.Zone(Library(fixture.Me)).Count);
        }
    }

    [Fact]
    public void YourActiveVtAndABackstageVtAreTwoTargetsAndALockThatUnlocksItselfIsRefused()
    {
        foreach (var circuit in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Droid, PlusMinus, PlusMinus], []);
            var active = fixture.Place(fixture.Me, PlusMinus, VCardRules.ActiveSpot(fixture.Me));
            var backstage = fixture.Place(fixture.Me, circuit ? PlusMinus : VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.ToMain(fixture.Me);

            // Circuit (a Positive VT Active, a Negative VT Backstage): "+1 PL to your Active VT and a Backstage VT".
            Assert.True(fixture.Play(fixture.Me, Droid).Accepted);
            Assert.Empty(fixture.State.PendingDecisions); // one Backstage VT: no choice
            Assert.Equal(circuit ? (1, 1) : (0, 0), (fixture.PowerLevel(active), fixture.PowerLevel(backstage)));
        }

        // Rainhoe: "Positive: Unlock a card you control." on a Lock VT could Unlock itself and be Locked again, forever. Since
        // r1223 round 5 its printed clarification ("The Positive effect of Rainhoe cannot target herself.") is read: another card.
        var rainhoe = new VCardRules(VCardEffectFixture.Catalogue).ReadingOf(Rainhoe);
        Assert.True(rainhoe.Supported, rainhoe.Sentence);
        Assert.Contains(rainhoe.Program!.Abilities.SelectMany(ability => ability.Lines).SelectMany(line => line.Steps),
            step => step is { Kind: VCardInstructionKind.Unlock, Target.Other: true });
    }

    // ------------------------------------------------------------------ Revive, and the event heads of round 4

    private const string Maiden = "vcard:dc-205";      // Vt Lock: -1 PL to a different VT you control. Generate(1). Revive this VT.
    private const string Spoof = "vcard:dc-168";       // Mascot Passive: When a World is played, Crit: +1 PL to your Active VT.
    private const string ChainBot = "vcard:rs-167";    // Mascot Passive: When you activate a Chain, +1 PL to that VT.
    private const string PlatinumChain = "vcard:fp-142"; // Platinum PL8 Snap: Chain: +1 PL to your Active VT.
    private const string Generator = "vcard:fp-221";   // Mascot Passive: When you Generate, Crit: On success, +1 PL to a Backstage VT you control.
    private const string Aftershocker = "vcard:rs-085"; // Vt Lock: Positive: Aftershock: Look at the top 3 cards of your Opp's deck, ... Negative: ...
    private const string AfterAftershock = "vcard:aw-080"; // Mascot Passive: After you trigger an Aftershock, Crit: Draw 1 card.
    private const string FirstNine = "vcard:dc-025";   // Vt Passive: The first time you evolve a VT to a PL9 VT each turn, +1 PL to this VT.
    private const string Trickywi10 = "vcard:rs-066";

    private static int Tosses(VCardEffectFixture fixture, string text) =>
        fixture.State.EventLines.Count(line => line.Contains($"tosses for {text}", StringComparison.Ordinal));

    [Fact]
    public void ReviveReturnsThisVtToTheDeckAndDiscardsWhatIsAttachedToIt()
    {
        foreach (var active in new[] { false, true })
        {
            var fixture = new VCardEffectFixture([Maiden, PlusOneAlly], []);
            var maiden = fixture.Place(fixture.Me, Maiden, active ? VCardRules.ActiveSpot(fixture.Me) : VCardRules.BackstageSlot(fixture.Me, 0));
            var other = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, active ? VCardRules.BackstageSlot(fixture.Me, 0) : VCardRules.ActiveSpot(fixture.Me));
            var ally = active ? fixture.Place(fixture.Me, PlusOneAlly, ZoneId.OfSlot(ZoneKind.AttachedSupport, fixture.Me, 0)) : null;
            maiden.Counters.Add(new Counter(VCardTokens.Food, 1));
            fixture.ToMain(fixture.Me);
            var mana = fixture.State.Player(fixture.Me).Resources[VCardTokens.Mana];

            Assert.True(fixture.Engine.Submit(LockOf(maiden)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);

            // "-1 PL to a different VT you control. Generate(1). Revive this VT.": the other VT, one Mana, Maiden into the deck
            // without its token; an Ally attached to it (as the Active VT) goes to the discard pile, not with it.
            Assert.Equal(-1, fixture.PowerLevel(other));
            Assert.Equal(mana + 1, fixture.State.Player(fixture.Me).Resources[VCardTokens.Mana]);
            Assert.Equal(ZoneKind.Library, maiden.Zone.Kind);
            Assert.Empty(maiden.Counters);
            Assert.NotEqual(ZoneKind.Library, other.Zone.Kind);
            if (ally is not null)
                Assert.Equal(ZoneKind.Graveyard, ally.Zone.Kind);
        }
    }

    [Fact]
    public void AWorldPlayedByEitherPlayerTriggersAndAnotherKindDoesNot()
    {
        var fixture = new VCardEffectFixture([Spoof, MassiveLegend, CrystalCove], [Crimson]);
        fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Me, Spoof, VCardRules.MascotSpot(fixture.Me));
        fixture.ToMain(fixture.Me);
        const string text = "Crit: +1 PL to your Active VT.";

        Assert.True(fixture.Play(fixture.Me, MassiveLegend).Accepted); // a Support: no toss
        Assert.Equal(0, Tosses(fixture, text));
        Assert.True(fixture.Play(fixture.Me, CrystalCove).Accepted); // my World
        Assert.Equal(1, Tosses(fixture, text));

        fixture.ToMain(fixture.Opponent);
        Assert.True(fixture.Play(fixture.Opponent, Crimson).Accepted); // their World
        Assert.Equal(2, Tosses(fixture, text));
    }

    [Fact]
    public void ActivatingAChainNamesItsVtuberAndNoChainNamesNone()
    {
        foreach (var adjacent in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([PlatinumChain, PlatinumChain, ChainBot], []);
            var active = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, ChainBot, VCardRules.MascotSpot(fixture.Me));
            var neighbour = fixture.Place(fixture.Me, adjacent ? PlatinumChain : VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, 1));
            fixture.ToMain(fixture.Me);

            // Played onto Backstage spot 0, next to a Platinum VTuber or not: "Chain: +1 PL to your Active VT", then the Mascot's
            // "When you activate a Chain, +1 PL to that VT" for the VTuber whose Chain it was.
            var played = fixture.Card(fixture.InHand(fixture.Me, PlatinumChain));
            Assert.True(fixture.Play(fixture.Me, PlatinumChain).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(ZoneKind.Backstage, played.Zone.Kind);
            Assert.Equal(adjacent ? (1, 1, 0) : (0, 0, 0), (fixture.PowerLevel(active), fixture.PowerLevel(played), fixture.PowerLevel(neighbour)));
        }
    }

    [Fact]
    public void GeneratingTriggersTheWatcherAndNoGenerateDoesNot()
    {
        foreach (var (world, generates) in new[] { (CrystalCove, true), (Crimson, false) })
        {
            var fixture = new VCardEffectFixture([Cosmic, world, Generator], []);
            fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, Generator, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Me, world, VCardRules.WorldSpot);
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Cosmic).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(generates ? 1 : 0, Tosses(fixture, "Crit: On success, +1 PL to a Backstage VT you control."));
        }
    }

    [Fact]
    public void AnAftershockThatRunsAtTheEndOfTheTurnTriggersItsWatcher()
    {
        foreach (var positive in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Aftershocker, AfterAftershock], []);
            var vt = fixture.Place(fixture.Me, Aftershocker, positive ? VCardRules.ActiveSpot(fixture.Me) : VCardRules.BackstageSlot(fixture.Me, 0));
            // On the Backstage it needs an Active VTuber beside it, or it moves up into the empty Active Spot (1.1.0.5, rules 10).
            if (!positive)
                fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, AfterAftershock, VCardRules.MascotSpot(fixture.Me));
            fixture.ToMain(fixture.Me);
            Assert.Equal(positive ? ZoneKind.ActiveSpot : ZoneKind.Backstage, vt.Zone.Kind);

            Assert.True(fixture.Engine.Submit(LockOf(vt)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(0, Tosses(fixture, "Crit: Draw 1 card."));

            // Positive: "Aftershock: ..." waits for the end of my next turn (8.1, as the engine schedules it); when it runs,
            // "After you trigger an Aftershock, Crit: Draw 1 card." Negative (Backstage): no Aftershock, no toss.
            var start = fixture.State.TurnNumber;
            fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent && fixture.State.TurnNumber >= start + 3, "their second turn");
            Assert.Equal(positive ? 1 : 0, Tosses(fixture, "Crit: Draw 1 card."));
        }
    }

    [Fact]
    public void TheFirstEvolutionToAPl9EachTurnTriggersAndOneToAPl10DoesNot()
    {
        foreach (var toNine in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([FirstNine, Trickywi8, Trickywi9, Trickywi10], []);
            var watcher = fixture.Place(fixture.Me, FirstNine, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Me, toNine ? Trickywi8 : Trickywi9, VCardRules.ActiveSpot(fixture.Me));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, toNine ? Trickywi9 : Trickywi10).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(toNine ? 1 : 0, fixture.PowerLevel(watcher));
        }
    }

    // ------------------------------------------------------------------ "trigger Jolt on a VT", "trigger your Active VT's Negative effect"

    private const string JoltTrigger = "vcard:aw-068";   // Mascot Echo: Trigger Jolt on a VT you control.
    private const string JoltAdjacent = "vcard:rs-079";  // Vt Snap: Jolt: +1 PL to Adjacent VT's.
    private const string NegativeTrigger = "vcard:rs-155"; // Mascot Lock: You may trigger your Active VT's Negative effect.

    [Fact]
    public void TriggeringAKeywordRunsThatVtsLineAsIfItsConditionHeld()
    {
        foreach (var withJolt in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([JoltTrigger, JoltAdjacent], []);
            fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, withJolt ? JoltAdjacent : VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, 0));
            var neighbour = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, 1));
            fixture.ToMain(fixture.Me);

            // "Trigger Jolt on a VT you control": the only VTuber printing Jolt runs "Jolt: +1 PL to Adjacent VT's" although
            // it was not the first card played this turn; without one nothing happens and nobody is asked.
            Assert.True(fixture.Play(fixture.Me, JoltTrigger).Accepted);
            Assert.Empty(fixture.State.PendingDecisions);
            Assert.Equal(withJolt ? 1 : 0, fixture.PowerLevel(neighbour));
        }

        foreach (var negativeActive in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([NegativeTrigger, PlusMinus], []);
            fixture.Place(fixture.Me, negativeActive ? PlusMinus : VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
            var mascot = fixture.Place(fixture.Me, NegativeTrigger, VCardRules.MascotSpot(fixture.Me));
            fixture.ToMain(fixture.Me);
            var theirDeck = fixture.Zone(Library(fixture.Opponent)).Count;

            // "You may trigger your Active VT's Negative effect": the Active VTuber's "Negative: Discard the top card of your
            // Opp's deck" runs although it is not on the Backstage; an Active VTuber without Negative: nothing to ask.
            Assert.True(fixture.Engine.Submit(LockOf(mascot)).Accepted);
            if (negativeActive)
            {
                Assert.Equal(DecisionKind.YesNo, fixture.Question().Kind);
                fixture.Answer("yes");
            }

            Assert.Empty(fixture.State.PendingDecisions);
            Assert.Equal(negativeActive ? theirDeck - 1 : theirDeck, fixture.Zone(Library(fixture.Opponent)).Count);
        }
    }

    // ------------------------------------------------------------------ Greed[X] (8.1)

    private const string GreedNumi = "vcard:aw-197"; // Platinum PL8 Snap: Greed 2. -1 PL to this VT, +1 PL to another VT.

    [Fact]
    public void GreedTriggersOncePerXCardsDiscardedAndNotBelowX()
    {
        foreach (var discards in new[] { 4, 1 })
        {
            var fixture = new VCardEffectFixture([GreedNumi], []);
            var active = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
            fixture.ToMain(fixture.Me);
            var numi = fixture.Card(fixture.InHand(fixture.Me, GreedNumi));
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Play(fixture.Me, GreedNumi).Accepted);
            var question = fixture.Question();
            Assert.Equal((fixture.Me, DecisionKind.ChooseCard, 0, hand - 1), (question.Player, question.Kind, question.MinSelections, question.MaxSelections));
            Assert.Contains("Greed(2)", question.Prompt, StringComparison.Ordinal);
            fixture.Answer(question.Options.Take(discards).Select(option => option.Id).ToArray());
            VCardQuestions.AnswerAll(fixture.Engine);

            // Four discarded: the effect twice - -2 PL to Numi, +1 PL twice to the only other VT. One: below Greed 2, no trigger.
            var times = discards / 2;
            Assert.Equal(hand - 1 - discards, fixture.Hand(fixture.Me).Count);
            Assert.Equal((-times, times), (fixture.PowerLevel(numi), fixture.PowerLevel(active)));
        }
    }
}
