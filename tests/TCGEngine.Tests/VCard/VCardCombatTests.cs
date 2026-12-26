// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Evolution, the round counter and combat: the first thing in this module that can decide a match.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why evolution comes before combat.</b> Rules 7.3.0.1 and 7.3.0.2 compare the two Power Levels and
/// award a point to the higher one, and 7.3.1.8a awards nothing on a complete tie. Rule 7.2.0.2 builds
/// that level from evolutions, PL counters, statuses, Mascot pairing, the Mascot elemental bonus, Allies
/// and Worlds - and of those only the <b>evolution</b> is structured data rather than printed prose. Two
/// decks of plain PL8 VTubers therefore tie forever under the rules as written, which is why the module
/// implements evolution first: it is the one honest source of a differing Power Level.
/// </para>
/// <para>
/// <b>Why the fixture deck holds three complete lines.</b> Only three copies of an identity are legal
/// (5.1.1.3), so a single line is nine cards out of fifty - and a test that needs "the PL9 for the PL8
/// in play" would fail on an unlucky opening hand. Three lines make a matching pair very likely, and the
/// helpers below <b>search</b> for a pair instead of assuming one, so an unlucky shuffle produces a clear
/// message rather than a confusing stack trace.
/// </para>
/// <para>
/// <b>What this proves and what it does not.</b> It proves a match can reach a winner through play. It
/// does not prove the Power Level total matches 7.2.0.2 in full: five of the seven terms are card text
/// and contribute nothing yet.
/// </para>
/// </remarks>
public sealed class VCardCombatTests
{
    private const ulong Seed = 90_909UL;

    private static int RoundLength => VCardFormat.Standard.TurnsPerRound;

    private static VCardCatalog Catalogue => VCardCatalog.Load();

    private static VCardCard CardOf(MatchState state, CardInstanceId id) =>
        Catalogue.Require(state.Cards.GetDefinition(id).Id);

    /// <summary>Three complete Water lines: PL8, PL9 and PL10 of the same three VTubers.</summary>
    private static readonly string[] EvolvingLines =
    [
        "vcard:rs-001", "vcard:rs-002", "vcard:rs-003",
        "vcard:rs-004", "vcard:rs-005", "vcard:rs-006",
        "vcard:rs-007", "vcard:rs-008", "vcard:rs-009",
    ];

    /// <summary>Three PL8 VTubers with no evolutions in the deck, so nothing can rise above eight. Not Ebiko (rs-007): since it
    /// is playable, its Snap returns the evolution the other seat made last turn.</summary>
    private static readonly string[] PlainLines = ["vcard:rs-004", "vcard:rs-001", "vcard:rs-010"];

    private static List<string> BuildDeck(IEnumerable<string> vtIds)
    {
        var deck = new List<string>();
        foreach (var id in vtIds)
        {
            for (var copy = 0; copy < 3; copy++)
                deck.Add(id);
        }

        // Filler has to be Supports: they carry no element in the catalogue, so they cannot spend the
        // two-element allowance (5.1.1.1), and they do not touch the Power Levels this file measures.
        var supports = Catalogue.Cards
            .Where(card => card.Playable && card.Kind == VCardCardKind.Support)
            .OrderBy(card => card.Id, StringComparer.Ordinal)
            .ToList();

        foreach (var support in supports)
        {
            for (var copy = 0; copy < 3 && deck.Count < VCardFormat.Standard.DeckSize; copy++)
                deck.Add(support.Id);
        }

        var refusal = VCardDeckValidator.Validate(
            VCardFormat.Standard, deck.Select(Catalogue.Require).ToList());
        Assert.True(refusal is null, $"The test fixture deck is illegal: {refusal}");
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

    // ------------------------------------------------------------------ driving the match

    private static void Pass(MatchEngine engine)
    {
        var mover = engine.State.ActivePlayer;
        var result = VCardQuestions.Submit(engine, new PassPriorityAction { Player = mover });
        Assert.True(result.Accepted, result.Error);
    }

    private static void AdvanceToMain(MatchEngine engine)
    {
        Pass(engine); // Start of Turn -> Draw
        Pass(engine); // Draw -> Main, and the one card is drawn here (6.2.1.2)
        Assert.Equal(VCardRules.PhaseMain, engine.State.Phase);
    }

    private static void FinishTurn(MatchEngine engine)
    {
        Pass(engine); // Main -> Turn End
        Pass(engine); // Turn End -> the next seat
    }

    /// <summary>
    /// Passes until <paramref name="condition"/> holds, and fails with a readable message if it never does.
    /// </summary>
    /// <remarks>
    /// Passing is how a seat draws cards, so "wait until the right card arrives" is a move a player can
    /// actually make. It also survives the turn order changing after a won combat, which a fixed
    /// eight-pass round trip would not.
    /// </remarks>
    private static void PassUntil(MatchEngine engine, Func<bool> condition, string what, int maxPasses = 600)
    {
        for (var pass = 0; pass < maxPasses && !condition() && engine.Outcome is null; pass++)
            Pass(engine);

        Assert.True(condition(), $"Never reached: {what}.");
    }

    private static bool IsMyMain(MatchEngine engine, PlayerId player) =>
        engine.State.ActivePlayer == player && engine.State.Phase == VCardRules.PhaseMain;

    private static List<CardInstanceId> Hand(MatchState state, PlayerId player) =>
        state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Order.ToList();

    /// <summary>A PL8 in hand together with its PL9 evolution, or null.</summary>
    private static (CardInstanceId Base, CardInstanceId Evolution)? FindEvolutionPair(
        MatchState state, PlayerId player)
    {
        var hand = Hand(state, player);

        foreach (var lowerId in hand)
        {
            var lower = CardOf(state, lowerId);
            if (lower.Kind != VCardCardKind.Vt || lower.PowerLevel != 8)
                continue;

            foreach (var higherId in hand)
            {
                var higher = CardOf(state, higherId);
                if (higher.PowerLevel == 9 && higher.EvolvesFrom == lower.Id)
                    return (lowerId, higherId);
            }
        }

        return null;
    }

    private static CardInstanceId Play(MatchEngine engine, PlayerId player, CardInstanceId card)
    {
        var result = VCardQuestions.Submit(engine, new PlayCardAction { Card = card, Player = player });
        Assert.True(result.Accepted, result.Error);
        return card;
    }

    /// <summary>
    /// The Power Level the rules compute, not the printed one.
    /// </summary>
    /// <remarks>
    /// An earlier version of this helper read the printed level straight out of the catalogue. That was
    /// the same number only while evolution was the single term: the moment a Mascot adds a point, a
    /// helper reading the printed level keeps saying 8 while the engine compares 9 - green tests that
    /// measure nothing. The computed total is what 7.3.0.1 actually compares.
    /// </remarks>
    private static int PowerLevelOfActive(MatchEngine engine, VCardRules rules, PlayerId player) =>
        rules.PowerLevelOf(engine.State, player).Total;

    /// <summary>The printed level of the Active VTuber, for contrast with the computed total.</summary>
    private static int PrintedPowerLevelOfActive(MatchState state, PlayerId player)
    {
        var active = state.Zone(VCardRules.ActiveSpot(player)).Order.FirstOrDefault();
        return active.IsValid ? CardOf(state, active).PowerLevel ?? 0 : 0;
    }

    private static int ScoreOf(MatchEngine engine, VCardRules rules, PlayerId player) =>
        rules.ScoreSystem.ScoreOf(engine.State, player);

    /// <summary>Gets a PL8 into the Active Spot of this seat and returns nothing else.</summary>
    private static void EstablishActive(MatchEngine engine, PlayerId player)
    {
        PassUntil(engine,
            () => IsMyMain(engine, player)
                  && Hand(engine.State, player).Any(id => CardOf(engine.State, id).PowerLevel == 8),
            $"{player} holds a PL8 in its Main Phase");

        var pl8 = Hand(engine.State, player)
            .First(id => CardOf(engine.State, id).PowerLevel == 8);

        Play(engine, player, pl8);
    }

    // ------------------------------------------------------------------ tests

    [Fact]
    public void EvolutionPutsTheHigherFormInPlayAndDrawsACard()
    {
        var (engine, rules) = CreateMatch(BuildDeck(EvolvingLines), BuildDeck(PlainLines));
        var state = engine.State;
        var first = state.ActivePlayer;

        PassUntil(engine, () => IsMyMain(engine, first) && FindEvolutionPair(state, first) is not null,
            "a PL8/PL9 pair in the opening hand");

        var pair = FindEvolutionPair(state, first)!.Value;

        Play(engine, first, pair.Base);
        Assert.Equal(8, PowerLevelOfActive(engine, rules, first));

        // Rule 4.1.1.5b: the PL8-to-PL9 evolution draws a card, so the hand keeps its size - one card
        // spent, one drawn - instead of shrinking by one.
        var handBefore = Hand(state, first).Count;

        Play(engine, first, pair.Evolution);

        Assert.Equal(9, PowerLevelOfActive(engine, rules, first));
        Assert.Equal(handBefore, Hand(state, first).Count);

        // The lower form left play (4.1.1.3b): one card in the Active Spot. Rules version 11 (4.1.1.3, 8.2.11.2): it lies
        // under the evolved VTuber, out of play, and reaches the discard pile only when the VTuber leaves the board.
        Assert.Single(state.Zone(VCardRules.ActiveSpot(first)).Order);
        Assert.Empty(state.Zone(ZoneId.Of(ZoneKind.Graveyard, first)).Order);
        Assert.Equal(pair.Base, Assert.Single(state.Zone(ZoneId.OfSlot(ZoneKind.OutsideTheGame, first, 0)).Order));
    }

    [Fact]
    public void APowerLevelNineCannotBePlayedOntoAnEmptyActiveSpot()
    {
        var (engine, _) = CreateMatch(BuildDeck(EvolvingLines), BuildDeck(PlainLines));
        var state = engine.State;
        var first = state.ActivePlayer;

        PassUntil(engine,
            () => IsMyMain(engine, first)
                  && Hand(state, first).Any(id => CardOf(state, id).PowerLevel == 9),
            "a PL9 in the hand while the Active Spot is still empty");

        var pl9 = Hand(state, first).First(id => CardOf(state, id).PowerLevel == 9);
        var refused = VCardQuestions.Submit(engine, new PlayCardAction { Card = pl9, Player = first });

        Assert.False(refused.Accepted);
        Assert.Contains("Evolution", refused.Error);
        Assert.Empty(state.Zone(VCardRules.ActiveSpot(first)).Order);
    }

    [Fact]
    public void AHigherPowerLevelWinsTheCombatAndScoresExactlyOnePoint()
    {
        var (engine, rules) = CreateMatch(BuildDeck(EvolvingLines), BuildDeck(PlainLines));
        var state = engine.State;
        var first = state.ActivePlayer;
        var second = state.Players.Select(player => player.Id).First(id => id != first);

        // A reaches Power Level 9 by evolving; B stays on a plain PL8.
        PassUntil(engine, () => IsMyMain(engine, first) && FindEvolutionPair(state, first) is not null,
            "a PL8/PL9 pair for the first seat");
        var pair = FindEvolutionPair(state, first)!.Value;
        Play(engine, first, pair.Base);
        Play(engine, first, pair.Evolution);

        EstablishActive(engine, second);

        // The levels combat will compare, read before it: since rules version 8 the After Combat Phase discards
        // both Active VTubers (7.4.1.1), so after the point there is nothing left in either Active Spot to read.
        Assert.Equal(9, PowerLevelOfActive(engine, rules, first));
        Assert.Equal(8, PowerLevelOfActive(engine, rules, second));
        var fought = new[] { first, second }.Select(player => state.Zone(VCardRules.ActiveSpot(player)).Order.Single()).ToList();

        PassUntil(engine, () => ScoreOf(engine, rules, first) > 0, "the first combat to be won");

        Assert.Equal(1, ScoreOf(engine, rules, first));
        Assert.Equal(0, ScoreOf(engine, rules, second));

        // 7.4.1.1: both fighters were discarded; neither seat had a Backstage VTuber to move up (7.4.1.2).
        Assert.All(fought, id => Assert.Equal(ZoneKind.Graveyard, state.Cards.Get(id).Zone.Kind));
        Assert.Empty(state.Zone(VCardRules.ActiveSpot(first)).Order);
        Assert.Empty(state.Zone(VCardRules.ActiveSpot(second)).Order);
    }

    [Fact]
    public void EqualPowerLevelsAwardNoPointBecauseTheTieIsComplete()
    {
        var (engine, rules) = CreateMatch(BuildDeck(PlainLines), BuildDeck(PlainLines));
        var state = engine.State;
        var first = state.ActivePlayer;
        var second = state.Players.Select(player => player.Id).First(id => id != first);

        EstablishActive(engine, first);
        EstablishActive(engine, second);

        // Two complete rounds: combat happens twice and awards nothing.
        //
        // The tiebreak of 7.3.1.1 is reachable since Backstage placement landed, so this is no longer
        // "a complete tie because nothing else can be compared" - it is a complete tie because both
        // Backstage boards are empty, so 7.3.1.2 adds zero to either side. Stated precisely, because
        // the weaker claim would still pass and would stop being true the moment a fixture fills a
        // Backstage spot.
        for (var pass = 0; pass < 8 * RoundLength * 2; pass++)
            Pass(engine);

        Assert.Equal(8, PowerLevelOfActive(engine, rules, first));
        Assert.Equal(8, PowerLevelOfActive(engine, rules, second));
        Assert.Equal(0, ScoreOf(engine, rules, first));
        Assert.Equal(0, ScoreOf(engine, rules, second));
        Assert.Null(engine.Outcome);
    }

    [Fact]
    public void ThreeRoundsOfWonCombatsEndTheMatchWithAWinner()
    {
        var (engine, rules) = CreateMatch(BuildDeck(EvolvingLines), BuildDeck(PlainLines));
        var state = engine.State;
        var first = state.ActivePlayer;
        var second = state.Players.Select(player => player.Id).First(id => id != first);

        PassUntil(engine, () => IsMyMain(engine, first) && FindEvolutionPair(state, first) is { } found
                                && Hand(state, first).Count(id => CardOf(state, id).PowerLevel == 8 && id != found.Base) >= 2,
            "a PL8/PL9 pair and two more PL8s for the first seat");
        var pair = FindEvolutionPair(state, first)!.Value;
        Play(engine, first, pair.Base);
        Play(engine, first, pair.Evolution);

        // Two more PL8s on A's Backstage: the After Combat Phase discards the Active VTuber (7.4.1.1) and moves a
        // Backstage one up (7.4.1.2), so A fields a VTuber in each of the three rounds while B, with no Backstage,
        // fights the later rounds with an empty Active Spot. Before rules version 8 the same two Active VTubers
        // fought every round.
        var backstage = Hand(state, first).Where(id => CardOf(state, id).PowerLevel == 8).Take(2).ToList();
        Assert.True(backstage.Count == 2, $"The first seat needs two more PL8s in hand: hand={Hand(state, first).Count}.");
        foreach (var id in backstage)
            Play(engine, first, id);

        EstablishActive(engine, second);

        PassUntil(engine, () => engine.Outcome is not null, "three points to be reached");

        // Rule 7.4.3.2: at the format's target the player is declared the winner and the game is over.
        Assert.Equal(VCardFormat.Standard.PointsToWin, ScoreOf(engine, rules, first));
        Assert.Equal(MatchOutcome.PlayerAWin, engine.Outcome);
    }
}
