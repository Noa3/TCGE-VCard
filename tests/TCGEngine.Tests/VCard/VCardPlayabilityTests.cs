// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The measurement this repo calls "working": drive a whole match through <see cref="MatchEngine"/>
/// and see whether it reaches a result.
/// </summary>
/// <remarks>
/// <para>
/// <b>Modelled on <c>PlayableGameTests</c>, and it fails that standard on purpose.</b> That file's own
/// remarks say the bugs it guards were invisible to 696 passing tests and appeared only when somebody
/// played a whole game and counted. This file does the counting for VCard: how many turns actually
/// run, whether the round machine ever deadlocks, and whether an outcome is ever reached.
/// </para>
/// <para>
/// <b>The honest answer today is "no outcome", and the test asserts it.</b> Asserting the gap is not
/// giving up on it: a test that demanded a winner would be red until combat exists, and a red test
/// that everyone ignores proves nothing. When combat lands, this test is the one that flips - it is
/// written so that the flip is a one-line change with an obvious meaning.
/// </para>
/// </remarks>
public sealed class VCardPlayabilityTests
{
    private const ulong Seed = 70_707UL;
    private const int ActionCap = 600;

    private static List<string> Expand(IReadOnlyList<(string Id, int Count)> list)
    {
        var cards = new List<string>();
        foreach (var (id, count) in list)
            for (var copy = 0; copy < count; copy++)
                cards.Add(id);
        return cards;
    }

    private static VCardCatalog Catalogue => VCardCatalog.Load();

    private static readonly string[] EvolvingLines =
    [
        "vcard:rs-001", "vcard:rs-002", "vcard:rs-003",
        "vcard:rs-004", "vcard:rs-005", "vcard:rs-006",
        "vcard:rs-007", "vcard:rs-008", "vcard:rs-009",
    ];

    private static readonly string[] PlainLines = ["vcard:rs-004", "vcard:rs-007", "vcard:rs-010"];

    private static List<string> BuildDeck(IEnumerable<string> vtIds)
    {
        var deck = new List<string>();
        foreach (var id in vtIds)
        {
            for (var copy = 0; copy < 3; copy++)
                deck.Add(id);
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
        Assert.True(refusal is null, $"The playability fixture deck is illegal: {refusal}");

        return deck;
    }

    private static (MatchEngine Engine, VCardRules Rules) CreateMatch()
    {
        // Deliberately asymmetric: one side can evolve, the other cannot. Rule 7.3.1.8a awards nothing
        // on a complete tie, so two identical PL8 decks tie forever - correctly, by the rules as written.
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["A"] = BuildDeck(EvolvingLines),
            ["B"] = BuildDeck(PlainLines),
        };

        var config = new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = "Noa", DeckListId = "A" },
                new PlayerConfig { DisplayName = "Guest", DeckListId = "B" },
            ],
            RulesVersion = VCardRules.Version,
        };

        var rules = new VCardRules(Catalogue, decks);
        return (new MatchEngine(config, rules, decks, seed: Seed), rules);
    }

    /// <summary>
    /// Plays the first legal action until the cap, and reports what happened.
    /// </summary>
    /// <remarks>
    /// The policy is deliberately dumb - take the first offer the rules module makes - because this
    /// measures the machine, not the player. A cleverer policy would hide a deadlock behind a choice
    /// that happens to work.
    /// </remarks>
    private static (int Actions, int Turns, int CardsPlayed, MatchOutcome? Outcome) Play()
    {
        var (engine, _) = CreateMatch();
        var cardsPlayed = 0;
        var actions = 0;

        for (; actions < ActionCap && engine.Outcome is null; actions++)
        {
            // Questions an effect or the After Combat Phase asks are answered first (rules version 8); the probe
            // still takes the first offer it is given and nothing cleverer.
            VCardQuestions.AnswerAll(engine);
            if (engine.Outcome is not null)
                break;

            // The seat with priority acts: the active player, or the opponent while the Queue waits for a response (4.6.5).
            var legal = engine.Rules.GetLegalActions(engine.State, engine.State.PriorityPlayer);
            if (legal.Count == 0)
                break;

            // Prefer anything that is not a pass, so the board actually grows before the turn ends.
            var chosen = legal.FirstOrDefault(action => action.Action is not PassPriorityAction)
                         ?? legal[0];

            var result = engine.Submit(chosen.Action);
            Assert.True(result.Accepted, $"Action {actions} ('{chosen.Label}') was refused: {result.Error}");

            if (chosen.Action is PlayCardAction)
                cardsPlayed++;
        }

        return (actions, engine.State.TurnNumber, cardsPlayed, engine.Outcome);
    }

    [Fact]
    public void TheRoundMachineRunsForManyTurnsWithoutDeadlocking()
    {
        var (actions, turns, cardsPlayed, _) = Play();

        // A deadlock would show up as "no legal action at all" on turn one, and a broken phase walk as
        // a single turn that never hands over. Both are measured rather than assumed.
        Assert.True(turns > 20, $"Only {turns} turns ran in {actions} actions - the turn never hands over.");
        Assert.True(cardsPlayed > 0, "The match ran but no card was ever played.");
        Assert.True(actions <= ActionCap);
    }

    [Fact]
    public void TheMatchReachesAWinnerThroughCombat()
    {
        var (actions, turns, cardsPlayed, outcome) = Play();

        // THE SENTENCE THIS FILE EXISTS FOR. Before combat existed this asserted null, because no match
        // could end. Now the side that evolves holds the higher Power Level (7.3.0.1), takes the point
        // (7.3.0.2), and at the format's target the game is over (7.4.3.2).
        Assert.NotNull(outcome);
        Assert.Equal(MatchOutcome.PlayerAWin, outcome);

        // A result has to arrive with the board actually played, not by accident on turn one.
        Assert.True(turns > 20, $"Only {turns} turns ran - too few for combat to have decided this.");
        Assert.True(cardsPlayed > 0, "The match ended without a card being played.");
        Assert.True(actions < ActionCap, "The match only ended because the action cap was hit.");
    }

    [Fact]
    public void TheSameSeedAndTheSamePolicyProduceTheSameMatch()
    {
        var first = Play();
        var second = Play();

        // State belongs in the state: a match that differs between two identical runs is a match whose
        // replay cannot be trusted, and this is the cheapest place to notice.
        Assert.Equal(first.Actions, second.Actions);
        Assert.Equal(first.Turns, second.Turns);
        Assert.Equal(first.CardsPlayed, second.CardsPlayed);
        Assert.Equal(first.Outcome, second.Outcome);
    }
}
