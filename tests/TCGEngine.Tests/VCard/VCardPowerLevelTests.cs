// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The Power Level as a itemised list: which terms of rule 7.2.0.2 contribute, and which merely exist.
/// </summary>
/// <remarks>
/// <para>
/// <b>These tests exist because "five of the seven terms contribute nothing" is a claim, not a
/// measurement.</b> As a bare total it could not be checked - a term that is missing and a term that is
/// zero look identical. As a list, the composition is testable: evolution carries the printed level, the
/// Mascot element bonus carries its point, and the rest say <c>Implemented = false</c> in the open.
/// </para>
/// <para>
/// <b>Why the Mascot element bonus is computable and the Paired bonus is not.</b> Rule 4.1.2.5 is a
/// fixed rule value - "+1 PL ... if they are the same element" - and both fields are always present
/// (measured: 212/212 Mascots and 636/636 VTubers carry an element). Rule 4.1.2.6a pairs a Mascot
/// through "the VTuber shown in the top right of the card", and the catalogue carries no such field, so
/// that term stays unimplemented rather than guessed from the card name.
/// </para>
/// </remarks>
public sealed class VCardPowerLevelTests
{
    private const ulong Seed = 51_051UL;

    private static VCardCatalog Catalogue => VCardCatalog.Load();

    private static VCardCard CardOf(MatchState state, CardInstanceId id) =>
        Catalogue.Require(state.Cards.GetDefinition(id).Id);

    /// <summary>One Water line for the active VTuber, plus four Mascots: two Water, two Fire.</summary>
    /// <remarks>
    /// Four Mascots rather than two because the opening hand is not guaranteed to hold one, and a test
    /// that needs "a Water Mascot" should not depend on a lucky shuffle. Water and Fire keep the deck at
    /// two elements (5.1.1.1), and Mascots are capped at two copies each (5.1.1.4).
    /// </remarks>
    private static List<string> MascotDeck()
    {
        var water = Catalogue.Cards
            .Where(card => card.Playable && card.Kind == VCardCardKind.Mascot && card.Element == "Water")
            .OrderBy(card => card.Id, StringComparer.Ordinal)
            .Take(2)
            .ToList();

        var fire = Catalogue.Cards
            .Where(card => card.Playable && card.Kind == VCardCardKind.Mascot && card.Element == "Fire")
            .OrderBy(card => card.Id, StringComparer.Ordinal)
            .Take(2)
            .ToList();

        Assert.Equal(2, water.Count);
        Assert.Equal(2, fire.Count);

        var deck = new List<string>();
        for (var copy = 0; copy < 3; copy++)
            deck.Add("vcard:rs-001"); // Monarch · Vt PL8 · Water

        foreach (var mascot in water.Concat(fire))
        {
            for (var copy = 0; copy < 2; copy++)
                deck.Add(mascot.Id);
        }

        foreach (var support in Catalogue.Cards
                     .Where(card => card.Playable && card.Kind == VCardCardKind.Support)
                     .OrderBy(card => card.Id, StringComparer.Ordinal))
        {
            for (var copy = 0; copy < 3 && deck.Count < VCardFormat.Standard.DeckSize; copy++)
                deck.Add(support.Id);
        }

        var refusal = VCardDeckValidator.Validate(
            VCardFormat.Standard, deck.Select(Catalogue.Require).ToList());
        Assert.True(refusal is null, $"The Mascot fixture deck is illegal: {refusal}");
        Assert.Equal(VCardFormat.Standard.DeckSize, deck.Count);

        return deck;
    }

    private static (MatchEngine Engine, VCardRules Rules) CreateMatch(List<string> deckA, List<string> deckB)
    {
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["A"] = deckA,
            ["B"] = deckB,
        };

        var config = new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = "Noa", DeckListId = "A" },
                new PlayerConfig { DisplayName = "Guest", DeckListId = "B" },
            ],
            // A fixture of later rules: rules version 9's start (no Board Setup, seat 0 first), VCardRules.OpenStartKey.
            Options = new Dictionary<string, string>(StringComparer.Ordinal) { [VCardRules.OpenStartKey] = "true" },
            RulesVersion = VCardRules.Version,
        };

        var rules = new VCardRules(Catalogue, decks);
        return (new MatchEngine(config, rules, decks, seed: Seed), rules);
    }

    private static void Pass(MatchEngine engine)
    {
        var mover = engine.State.ActivePlayer;
        var result = VCardQuestions.Submit(engine, new PassPriorityAction { Player = mover });
        Assert.True(result.Accepted, result.Error);
    }

    private static void AdvanceToMain(MatchEngine engine)
    {
        Pass(engine);
        Pass(engine);
        Assert.Equal(VCardRules.PhaseMain, engine.State.Phase);
    }

    private static List<CardInstanceId> Hand(MatchState state, PlayerId player) =>
        state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Order.ToList();

    private static void PassUntil(MatchEngine engine, Func<bool> condition, string what, int maxPasses = 400)
    {
        for (var pass = 0; pass < maxPasses && !condition() && engine.Outcome is null; pass++)
            Pass(engine);

        Assert.True(condition(), $"Never reached: {what}.");
    }

    private static bool IsMyMain(MatchEngine engine, PlayerId player) =>
        engine.State.ActivePlayer == player && engine.State.Phase == VCardRules.PhaseMain;

    /// <summary>Puts the PL8 into the Active Spot and returns nothing a caller has to track.</summary>
    private static void EstablishActiveVt(MatchEngine engine, PlayerId player)
    {
        PassUntil(engine,
            () => IsMyMain(engine, player)
                  && Hand(engine.State, player).Any(id => CardOf(engine.State, id).PowerLevel == 8),
            $"{player} holds a PL8 in its Main Phase");

        var pl8 = Hand(engine.State, player).First(id => CardOf(engine.State, id).PowerLevel == 8);
        var result = VCardQuestions.Submit(engine, new PlayCardAction { Card = pl8, Player = player });
        Assert.True(result.Accepted, result.Error);
    }

    /// <summary>
    /// Puts a PL8 back into an Active Spot that combat emptied while the fixture waited for a card: since rules
    /// version 8 the After Combat Phase discards the Active VTuber (7.4.1.1). The bonus under test is then read
    /// from a VTuber that is actually in play, as before.
    /// </summary>
    private static void RefillActive(MatchEngine engine, PlayerId player)
    {
        if (engine.State.Zone(VCardRules.ActiveSpot(player)).Count == 0)
            EstablishActiveVt(engine, player);
    }

    /// <summary>Plays a Mascot of the requested element onto this seat's Mascot Spot.</summary>
    private static void PlayMascot(MatchEngine engine, PlayerId player, string element)
    {
        PassUntil(engine,
            () => IsMyMain(engine, player)
                  && Hand(engine.State, player).Any(id =>
                      CardOf(engine.State, id).Kind == VCardCardKind.Mascot
                      && CardOf(engine.State, id).Element == element),
            $"{player} holds a {element} Mascot in its Main Phase");

        var mascot = Hand(engine.State, player).First(id =>
            CardOf(engine.State, id).Kind == VCardCardKind.Mascot
            && CardOf(engine.State, id).Element == element);

        var result = VCardQuestions.Submit(engine, new PlayCardAction { Card = mascot, Player = player });
        Assert.True(result.Accepted, result.Error);
        RefillActive(engine, player);
    }

    [Fact]
    public void TheBreakdownNamesEveryTermOfRuleSevenTwoZeroTwo()
    {
        var (engine, rules) = CreateMatch(MascotDeck(), MascotDeck());
        var state = engine.State;

        var breakdown = rules.PowerLevelOf(state, state.ActivePlayer);

        // All seven, in the rule's own terms - not six, and not a silently missing one.
        Assert.Equal(
            [
                "Evolution", "PowerLevelCounters", "StatusEffects", "MascotPairing",
                "MascotElementBonus", "Allies", "Worlds",

                // 4.4.1.5, since rules version 9: the conditional-ongoing Passive effects of VTubers and Mascots on
                // either side ("+1 PL to this VT for each ...").
                "Passives",

                // 4.3.1.2, an eighth item since rules version 8: Elemental Advantage on the 4.3.1.1 ring (VD15).
                "ElementalAdvantage",
            ],
            breakdown.Terms.Select(term => term.Name));

        // All seven are computed since rules version 8: PL counters and Food, the Burn status, printed Ally bonuses
        // and the Active World's bonus come from the card effects the reader runs. A card whose text is refused
        // contributes nothing, which is now a reader verdict visible on the card, not a missing term.
        Assert.Empty(breakdown.UnimplementedTerms);

        Assert.True(breakdown.IsImplemented("Evolution"));
        Assert.True(breakdown.IsImplemented("MascotPairing"));
        Assert.True(breakdown.IsImplemented("MascotElementBonus"));
        Assert.True(breakdown.IsImplemented("Allies"));
        Assert.True(breakdown.IsImplemented("PowerLevelCounters"));
        Assert.True(breakdown.IsImplemented("StatusEffects"));
        Assert.True(breakdown.IsImplemented("Worlds"));

        // The total is the sum of the terms, so no term can be dropped on the way to the comparison.
        Assert.Equal(breakdown.Terms.Sum(term => term.Value), breakdown.Total);
    }

    [Fact]
    public void AMascotOfTheSameElementAddsExactlyOnePowerLevel()
    {
        var (engine, rules) = CreateMatch(MascotDeck(), MascotDeck());
        var state = engine.State;
        var first = state.ActivePlayer;

        EstablishActiveVt(engine, first);
        Assert.Equal(8, PrintedPrintedLevel(state, first));

        // This deck's Mascots come from another set than the VTuber, so the rule 4.1.2.5 element bonus
        // applies while rule 4.1.2.6 pairing cannot (4.1.2.6b needs the same set). That is why the total
        // moves by exactly one here - and the paired case is proved separately below, on purpose, so a
        // broken pairing cannot hide behind this test's number.
        PlayMascot(engine, first, "Water");

        var breakdown = rules.PowerLevelOf(state, first);

        Assert.Equal(8, breakdown.ValueOf("Evolution"));
        Assert.Equal(1, breakdown.ValueOf("MascotElementBonus"));
        Assert.Equal(0, breakdown.ValueOf("MascotPairing"));
        Assert.Equal(9, breakdown.Total);
        Assert.Equal(8, PrintedPrintedLevel(state, first));
    }

    [Fact]
    public void AMascotOfADifferentElementAddsNothing()
    {
        var (engine, rules) = CreateMatch(MascotDeck(), MascotDeck());
        var state = engine.State;
        var first = state.ActivePlayer;

        EstablishActiveVt(engine, first);
        PlayMascot(engine, first, "Fire");

        var breakdown = rules.PowerLevelOf(state, first);

        Assert.Equal(0, breakdown.ValueOf("MascotElementBonus"));
        Assert.Equal(8, breakdown.Total);
    }

    [Fact]
    public void NoMascotAddsNothing()
    {
        var (engine, rules) = CreateMatch(MascotDeck(), MascotDeck());
        var state = engine.State;
        var first = state.ActivePlayer;

        EstablishActiveVt(engine, first);

        var breakdown = rules.PowerLevelOf(state, first);

        Assert.Equal(0, breakdown.ValueOf("MascotElementBonus"));
        Assert.Equal(8, breakdown.Total);
    }

    [Fact]
    public void TheMascotBonusBelongsToItsOwnSideOnly()
    {
        var (engine, rules) = CreateMatch(MascotDeck(), MascotDeck());
        var state = engine.State;
        var first = state.ActivePlayer;
        var second = state.Players.Select(player => player.Id).First(id => id != first);

        EstablishActiveVt(engine, first);
        PlayMascot(engine, first, "Water");

        // The other seat has nothing in play, so its total is zero - the bonus did not leak across.
        Assert.Equal(9, rules.PowerLevelOf(state, first).Total);
        Assert.Equal(0, rules.PowerLevelOf(state, second).Total);
    }

    /// <summary>
    /// Three Water Mascots from Rising Stars: <c>rs-127</c> shares Monarch's personality, <c>rs-128</c>
    /// does not. Same set and same element for both, so the pair differs in exactly one thing.
    /// </summary>
    private static List<string> PairingDeck()
    {
        var deck = new List<string>();
        for (var copy = 0; copy < 3; copy++)
            deck.Add("vcard:rs-001"); // Monarch · Vt PL8 · Water · RS · personality 1074706f

        foreach (var mascot in new[] { "vcard:rs-127", "vcard:rs-128" })
        {
            for (var copy = 0; copy < 2; copy++)
                deck.Add(mascot);
        }

        foreach (var support in Catalogue.Cards
                     .Where(card => card.Playable && card.Kind == VCardCardKind.Support)
                     .OrderBy(card => card.Id, StringComparer.Ordinal))
        {
            for (var copy = 0; copy < 3 && deck.Count < VCardFormat.Standard.DeckSize; copy++)
                deck.Add(support.Id);
        }

        var refusal = VCardDeckValidator.Validate(
            VCardFormat.Standard, deck.Select(Catalogue.Require).ToList());
        Assert.True(refusal is null, $"The pairing fixture deck is illegal: {refusal}");

        return deck;
    }

    /// <summary>Plays one specific Mascot by id, waiting for it to be drawn.</summary>
    private static void PlayMascotById(MatchEngine engine, PlayerId player, string id)
    {
        PassUntil(engine,
            () => IsMyMain(engine, player) && Hand(engine.State, player).Any(card =>
                string.Equals(engine.State.Cards.GetDefinition(card).Id, id, StringComparison.Ordinal)),
            $"{player} holds {id} in its Main Phase");

        var mascot = Hand(engine.State, player).First(card =>
            string.Equals(engine.State.Cards.GetDefinition(card).Id, id, StringComparison.Ordinal));

        var result = VCardQuestions.Submit(engine, new PlayCardAction { Card = mascot, Player = player });
        Assert.True(result.Accepted, result.Error);
        RefillActive(engine, player);
    }

    [Fact]
    public void APairedMascotOfTheSameElementContributesBothBonuses()
    {
        var (engine, rules) = CreateMatch(PairingDeck(), PairingDeck());
        var state = engine.State;
        var first = state.ActivePlayer;

        EstablishActiveVt(engine, first);

        // The other seat needs a body too, or the first seat wins every combat and the match ends
        // before the Mascot is drawn - measured: "Never reached: P0 holds vcard:rs-127", because a
        // one-sided board decides combat on turn twelve. With both sides on a plain PL8 the round is a
        // complete tie (7.3.1.8a) and the game keeps going long enough to draw the card.
        var second = state.Players.Select(player => player.Id).First(id => id != first);
        EstablishActiveVt(engine, second);

        PlayMascotById(engine, first, "vcard:rs-127"); // Monarch Messenger Clone · same person, same set

        var breakdown = rules.PowerLevelOf(state, first);

        // Rule 4.1.2.5 (+1, same element) and 4.1.2.6c (+1, Paired) are separate paragraphs with
        // separate conditions, and no paragraph says one replaces the other - so both apply. That is a
        // reading, stated here rather than hidden in a total of 10.
        Assert.Equal(8, breakdown.ValueOf("Evolution"));
        Assert.Equal(1, breakdown.ValueOf("MascotElementBonus"));
        Assert.Equal(1, breakdown.ValueOf("MascotPairing"));
        Assert.Equal(10, breakdown.Total);
    }

    [Fact]
    public void AMascotOfAnotherPersonalityAddsOnlyTheElementBonus()
    {
        var (engine, rules) = CreateMatch(PairingDeck(), PairingDeck());
        var state = engine.State;
        var first = state.ActivePlayer;

        EstablishActiveVt(engine, first);
        PlayMascotById(engine, first, "vcard:rs-128"); // Pestonini · same set and element, another person

        var breakdown = rules.PowerLevelOf(state, first);

        // Same set, same element, different personality: the element bonus stands, pairing does not.
        // This is the test that keeps the two terms from being one term with two names.
        Assert.Equal(1, breakdown.ValueOf("MascotElementBonus"));
        Assert.Equal(0, breakdown.ValueOf("MascotPairing"));
        Assert.Equal(9, breakdown.Total);
    }

    /// <summary>
    /// The view carries the numbers a player compares: the live VTuber fights with the itemised total,
    /// and every VTuber shows its own level beside it. Before <c>GetCardStatsForView</c> each VTuber reached
    /// the table as 0/0, because the printed level travels in <c>CardStats.Extra</c>, which no view holds.
    /// </summary>
    [Fact]
    public void TheViewShowsTheLevelCombatComparesAndTheCardsOwnLevel()
    {
        var (engine, rules) = CreateMatch(PairingDeck(), PairingDeck());
        var state = engine.State;
        var first = state.ActivePlayer;

        EstablishActiveVt(engine, first);
        var second = state.Players.Select(player => player.Id).First(id => id != first);
        EstablishActiveVt(engine, second);
        PlayMascotById(engine, first, "vcard:rs-127"); // paired, same element: +1 and +1

        var active = state.Zone(VCardRules.ActiveSpot(first)).Order.Single();
        var mascot = state.Zone(VCardRules.MascotSpot(first)).Order.Single();
        var total = rules.PowerLevelOf(state, first).Total;
        Assert.Equal(10, total); // the composition the two tests above pin

        foreach (var viewer in new[] { first, second })
        {
            // Both seats see the board card the same way: it is public, and so is the level it fights with.
            var view = engine.ViewFor(viewer);
            var shown = view.AllKnownCards.Single(card => card.Id == active);
            Assert.Equal(total, shown.Power);
            Assert.Equal(8, shown.Toughness);

            // A Mascot never fights, so it keeps the generic projection (no level of its own).
            var pedestal = view.AllKnownCards.Single(card => card.Id == mascot);
            Assert.Equal(0, pedestal.Power);
            Assert.Equal(0, pedestal.Toughness);
        }

        // Off the Active Spot a VTuber fights with its own level (plus pairing on a Backstage spot, 7.3.1.3)
        // and shows that level beside it; in a hand or a discard pile it is only itself. The fixture's hand
        // holds no VTuber by now (measured: 27 Supports and Mascots), so every other disclosed VTuber is used.
        var elsewhere = new[] { first, second }
            .SelectMany(viewer => engine.ViewFor(viewer).AllKnownCards)
            .Where(card => card.Id != active && card.Types.Contains("Vt"))
            .DistinctBy(card => card.Id)
            .ToList();
        Assert.True(elsewhere.Count > 0, "No VTuber off the Active Spot was disclosed to either seat.");
        Assert.Contains(elsewhere, card => state.Cards.Get(card.Id).Zone.Kind != ZoneKind.ActiveSpot);
        foreach (var card in elsewhere)
        {
            var own = CardOf(state, card.Id).PowerLevel ?? -1;
            var zone = state.Cards.Get(card.Id).Zone.Kind;
            Assert.Equal(own, card.Toughness);
            if (zone == ZoneKind.Backstage)
                Assert.InRange(card.Power, own, own + 1);
            else if (zone != ZoneKind.ActiveSpot)
                Assert.Equal(own, card.Power);
        }
    }

    /// <summary>
    /// The Backstage branch of the view: a Backstage VTuber shows the level it would fight with under rule
    /// 7.3.1.3 - its own level plus pairing (4.1.2.6d), without the element bonus that belongs to the Active
    /// Spot - and its own level beside it.
    /// </summary>
    [Fact]
    public void ABackstageVTuberShowsThePairingItWouldFightWith()
    {
        var (engine, _) = CreateMatch(PairingDeck(), PairingDeck());
        var state = engine.State;
        var first = state.ActivePlayer;
        var second = state.Players.Select(player => player.Id).First(id => id != first);

        EstablishActiveVt(engine, first);
        EstablishActiveVt(engine, second);
        EstablishActiveVt(engine, first); // the Active Spot is taken, so this Monarch goes Backstage (7.4.2.2)
        PlayMascotById(engine, first, "vcard:rs-127"); // shares Monarch's personality: Paired

        var backstage = Enumerable.Range(0, VCardRules.BackstageSlots)
            .SelectMany(slot => state.Zone(VCardRules.BackstageSlot(first, slot)).Order)
            .ToList();
        var waiting = Assert.Single(backstage);
        var instance = state.Cards.Get(waiting);
        var own = Math.Max(0, (CardOf(state, waiting).PowerLevel ?? 0)
            + instance.StatModifiers.Where(modifier => modifier.Stat == "powerLevel").Sum(modifier => modifier.Delta));

        var shown = engine.ViewFor(second).AllKnownCards.Single(card => card.Id == waiting);
        Assert.Equal(own, shown.Toughness);
        Assert.Equal(own + 1, shown.Power); // pairing counted on Backstage; the element bonus is not
    }

    /// <summary>The printed level, read independently of the rules module.</summary>
    private static int PrintedPrintedLevel(MatchState state, PlayerId player)
    {
        var active = state.Zone(VCardRules.ActiveSpot(player)).Order.FirstOrDefault();
        return active.IsValid ? CardOf(state, active).PowerLevel ?? 0 : 0;
    }
}
