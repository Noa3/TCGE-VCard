// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Rule 8.2.10.1: what happens when a deck runs out - and what the engine's contract actually means.
/// </summary>
/// <remarks>
/// <para>
/// <b>The contract is the point of this file.</b> <c>HandleEmptyLibrary</c> returning <c>true</c> does not
/// mean "handled"; the caller reads it as "the module shuffled its own deck, try again with a fresh card"
/// and immediately takes the top card of the library. A version of this module returned <c>true</c> with
/// an empty library and an empty discard, which is a <c>RemoveTop()</c> on an empty zone - a crash dressed
/// as a guard. Both halves are measured here.
/// </para>
/// <para>
/// <b>The reduction is a modifier on the card, not a number on the player.</b> 8.2.10.1 lowers the Power
/// Level of "all VTubers they control", so it belongs to the cards and is restored with them by a
/// snapshot; a player-level counter would survive a rollback that returned the board to an earlier state.
/// </para>
/// </remarks>
public sealed class VCardEmptyLibraryTests
{
    private const ulong Seed = 31_337UL;

    private static VCardCatalog Catalogue => VCardCatalog.Load();

    private static readonly string[] Lines =
    [
        "vcard:rs-001", "vcard:rs-002", "vcard:rs-003",
        "vcard:rs-004", "vcard:rs-005", "vcard:rs-006",
        "vcard:rs-007", "vcard:rs-008", "vcard:rs-009",
    ];

    private static List<string> BuildDeck()
    {
        var deck = new List<string>();
        foreach (var id in Lines)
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

        Assert.Equal(VCardFormat.Standard.DeckSize, deck.Count);
        return deck;
    }

    private static (MatchEngine Engine, VCardRules Rules) CreateMatch()
    {
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["A"] = BuildDeck(),
            ["B"] = BuildDeck(),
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

    /// <summary>
    /// Passes until <paramref name="condition"/> holds, and fails with a readable message if it never does.
    /// </summary>
    /// <remarks>
    /// A hand of seven is not guaranteed to hold two Power Level 8 bodies - only three of the fifty cards
    /// are one - so "wait until the second arrives" is a move a player can make and an assumption a test
    /// should not. Measured: the first version of the Backstage test failed with "Sequence contains no
    /// matching element" for exactly that reason.
    /// </remarks>
    private static void PassUntil(MatchEngine engine, Func<bool> condition, string what, int maxPasses = 400)
    {
        for (var pass = 0; pass < maxPasses && !condition() && engine.Outcome is null; pass++)
            Pass(engine);

        Assert.True(condition(), $"Never reached: {what}.");
    }

    private static bool HoldsPowerLevel8(MatchEngine engine, PlayerId player) =>
        engine.State.Zone(ZoneId.Of(ZoneKind.Hand, player)).Order.Any(card =>
            Catalogue.Require(engine.State.Cards.GetDefinition(card).Id) is
                { Kind: VCardCardKind.Vt, PowerLevel: 8 });

    private static bool IsMyMain(MatchEngine engine, PlayerId player) =>
        engine.State.ActivePlayer == player && engine.State.Phase == VCardRules.PhaseMain;

    /// <summary>Puts a PL8 VTuber into this seat's Active Spot so there is a body to reduce.</summary>
    /// <remarks>
    /// Only a Power Level 8 body: a PL9 or PL10 is an Evolution (4.1.1.3b) and is refused on an empty
    /// spot, which is exactly how the first version of this helper failed - it took the first VTuber in
    /// hand and happened to draw a PL10.
    /// </remarks>
    private static void EstablishActiveVt(MatchEngine engine, PlayerId player)
    {
        var state = engine.State;
        var vt = state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Order
            .First(card => Catalogue.Require(state.Cards.GetDefinition(card).Id) is
                { Kind: VCardCardKind.Vt, PowerLevel: 8 });

        var result = VCardQuestions.Submit(engine, new PlayCardAction { Card = vt, Player = player });
        Assert.True(result.Accepted, result.Error);
    }

    private static void EmptyLibraryInto(MatchEngine engine, PlayerId player, ZoneKind destination)
    {
        var library = ZoneId.Of(ZoneKind.Library, player);

        foreach (var id in engine.State.Zone(library).Order.ToList())
            engine.Runtime.MoveCard(id, ZoneId.Of(destination, player));

        Assert.True(engine.State.Zone(library).IsEmpty);
    }

    [Fact]
    public void AnEmptyLibraryReducesEveryVtuberByOneAndShufflesTheDiscardBack()
    {
        var (engine, rules) = CreateMatch();
        var state = engine.State;
        var first = state.ActivePlayer;

        AdvanceToMain(engine);
        EstablishActiveVt(engine, first);

        var levelBefore = rules.PowerLevelOf(state, first).Total;
        Assert.Equal(8, levelBefore);

        // Run the library out, then ask the module to handle it exactly as the engine would.
        EmptyLibraryInto(engine, first, ZoneKind.Graveyard);

        var handled = rules.HandleEmptyLibrary(state, engine.Runtime, first);

        Assert.True(handled);

        // 8.2.10.1: the discard is shuffled back in, so the library is playable again.
        Assert.False(state.Zone(ZoneId.Of(ZoneKind.Library, first)).IsEmpty);
        Assert.True(state.Zone(ZoneId.Of(ZoneKind.Graveyard, first)).IsEmpty);

        // 8.2.10.1: every VTuber they control drops by one Power Level - the Active one included.
        Assert.Equal(levelBefore - 1, rules.PowerLevelOf(state, first).Total);
        Assert.Equal(7, rules.PowerLevelOf(state, first).ValueOf("Evolution"));
    }

    [Fact]
    public void TheReductionReachesBackstageVtubersToo()
    {
        var (engine, rules) = CreateMatch();
        var state = engine.State;
        var first = state.ActivePlayer;

        AdvanceToMain(engine);
        EstablishActiveVt(engine, first);

        // A second VTuber goes to the leftmost Backstage spot (3.1.3.1) - drawing until one is in hand,
        // because the opening seven do not guarantee a second Power Level 8 body.
        //
        // Waiting can pass a combat, and since rules version 8 the After Combat Phase discards the Active VTuber
        // (7.4.1.1): then the Active Spot is refilled first, so the second body still lands on the Backstage.
        int Pl8InHand() => state.Zone(ZoneId.Of(ZoneKind.Hand, first)).Order
            .Count(card => Catalogue.Require(state.Cards.GetDefinition(card).Id) is { Kind: VCardCardKind.Vt, PowerLevel: 8 });
        PassUntil(engine, () => IsMyMain(engine, first)
                                && Pl8InHand() >= (state.Zone(VCardRules.ActiveSpot(first)).Count == 0 ? 2 : 1),
            "a second PL8 in the first seat's hand");

        if (state.Zone(VCardRules.ActiveSpot(first)).Count == 0)
            EstablishActiveVt(engine, first);

        var backstage = state.Zone(ZoneId.Of(ZoneKind.Hand, first)).Order
            .First(card => Catalogue.Require(state.Cards.GetDefinition(card).Id) is
                { Kind: VCardCardKind.Vt, PowerLevel: 8 });

        Assert.True(VCardQuestions.Submit(engine, new PlayCardAction { Card = backstage, Player = first }).Accepted);
        Assert.Single(state.Zone(VCardRules.BackstageSlot(first, 0)).Order);

        EmptyLibraryInto(engine, first, ZoneKind.Graveyard);
        Assert.True(rules.HandleEmptyLibrary(state, engine.Runtime, first));

        // "all VTubers they control" - not only the Active one. Read through the same modifier the rules
        // module writes, so this checks the card that was actually reduced rather than a copy of the rule.
        var backstageInstance = state.Cards.Get(state.Zone(VCardRules.BackstageSlot(first, 0)).Order.First());
        var printed = Catalogue.Require(backstageInstance.DefinitionId).PowerLevel;

        Assert.Equal(8, printed);
        Assert.Equal(
            -1,
            backstageInstance.StatModifiers
                .Where(modifier => modifier.Stat == "powerLevel")
                .Sum(modifier => modifier.Delta));
    }

    [Fact]
    public void AnEmptyLibraryAndAnEmptyDiscardAnswersFalseInsteadOfThrowing()
    {
        var (engine, rules) = CreateMatch();
        var state = engine.State;
        var first = state.ActivePlayer;

        AdvanceToMain(engine);
        EstablishActiveVt(engine, first);

        // Send the library somewhere that is not the discard, so there is nothing to shuffle back.
        EmptyLibraryInto(engine, first, ZoneKind.Exile);
        Assert.True(state.Zone(ZoneId.Of(ZoneKind.Graveyard, first)).IsEmpty);

        // The contract cannot say "handled, but no card available". True would make the caller call
        // RemoveTop() on an empty library, so false is the only answer that leaves a running match.
        var handled = rules.HandleEmptyLibrary(state, engine.Runtime, first);

        Assert.False(handled);
        Assert.True(state.Zone(ZoneId.Of(ZoneKind.Library, first)).IsEmpty);
    }
}
