// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The card pool: what it offers, what it refuses, and whether its definitions are complete.
/// </summary>
/// <remarks>
/// <para>
/// <b>The pool is tested as an object, not through a match.</b> It is deliberately not registered in
/// <c>SpielRegistry</c>, so nothing else in the suite enumerates it; every promise it makes has to be
/// checked here or not at all.
/// </para>
/// <para>
/// <b>The important test is the last one.</b> Anyone can write a list of fifty ids; the question is
/// whether the pool would notice if that list were illegal. A test that only builds the shipped pool
/// would pass for a pool that never validated anything, so one deck is made deliberately short and
/// the constructor is required to throw.
/// </para>
/// </remarks>
public sealed class VCardPoolTests
{
    private static readonly Lazy<VCardCatalog> LazyCatalogue = new(VCardCatalog.Load);

    private static VCardCatalog Catalogue => LazyCatalogue.Value;

    private static VCardPool ShippedPool() => new(Catalogue, VCardStarterDecks.Decks());

    private static VCardPool PoolWith(params (string DeckId, IReadOnlyList<(string Id, int Count)> List)[] decks) =>
        new(Catalogue, decks.ToDictionary(d => d.DeckId, d => d.List, StringComparer.Ordinal));

    [Fact]
    public void TheShippedPoolOffersBothStarterDecksAndBuildsAtAll()
    {
        var pool = ShippedPool();

        // The four starters and the two first lists, which stay loadable by id (VCardStarterDecks).
        Assert.Equal([VCardStarterDecks.DivineAscensionId, VCardStarterDecks.FireId, VCardStarterDecks.FireWildfireId,
            VCardStarterDecks.GrassOvergrowthId, VCardStarterDecks.WaterId, VCardStarterDecks.WaterTideId], pool.DeckIds);
    }

    [Fact]
    public void EveryOfferedDeckIsFiftyCardsAndSatisfiesTheFormat()
    {
        var pool = ShippedPool();

        foreach (var deckId in pool.DeckIds)
        {
            var ids = pool.GetDeckById(deckId);
            Assert.Equal(VCardFormat.Standard.DeckSize, ids.Count);

            // The pool validated this already; resolving the ids back through the catalogue proves
            // that the list it published is the list it checked, not a differently built one.
            var cards = ids.Select(id => Catalogue.Require(id)).ToList();
            Assert.Null(VCardDeckValidator.Validate(VCardFormat.Standard, cards));
        }
    }

    [Fact]
    public void EachStarterDeckIsSingleElementAndDiffersFromTheOther()
    {
        var pool = ShippedPool();

        string ElementOf(string deckId) =>
            pool.GetDeckById(deckId)
                .Select(id => Catalogue.Require(id))
                .Select(card => card.Element)
                .Where(element => element is not null)
                .Distinct()
                .Single()!;

        Assert.Equal("Water", ElementOf(VCardStarterDecks.WaterId));
        Assert.Equal("Fire", ElementOf(VCardStarterDecks.FireId));
    }

    [Fact]
    public void GetDeckByIdThrowsForAnUnknownIdAndNamesTheOnesItKnows()
    {
        var pool = ShippedPool();

        var error = Assert.Throws<KeyNotFoundException>(() => pool.GetDeckById("no-such-deck"));

        Assert.Contains("no-such-deck", error.Message);
        Assert.Contains(VCardStarterDecks.WaterId, error.Message);
        Assert.Contains(VCardStarterDecks.FireId, error.Message);
    }

    [Fact]
    public void DefinitionsCoverEveryIdAnyDeckCanDeal()
    {
        var pool = ShippedPool();

        var dealable = pool.DeckIds
            .SelectMany(pool.GetDeckById)
            .ToHashSet(StringComparer.Ordinal);
        var defined = pool.Definitions.Select(definition => definition.Id).ToHashSet(StringComparer.Ordinal);

        // A pool that deals an id its definitions do not carry produces a match whose first turn
        // shows an unreadable card - the failure this contract exists to prevent.
        Assert.Empty(dealable.Except(defined));
        Assert.Empty(defined.Except(dealable));
    }

    [Fact]
    public void DefinitionsKeepProseOutOfRulesText()
    {
        var pool = ShippedPool();

        foreach (var definition in pool.Definitions)
        {
            var card = Catalogue.Require(definition.Id);

            Assert.Equal(card.Text ?? string.Empty, definition.OracleText);
            if (card.TextKind == VCardTextKind.Rule)
                Assert.Equal(card.Text ?? string.Empty, definition.RulesText);
            else
                Assert.Empty(definition.RulesText);
        }
    }

    [Fact]
    public void DefinitionsCarryThePowerLevelOfAVtAndNoneForTheOtherKinds()
    {
        var pool = ShippedPool();

        foreach (var definition in pool.Definitions)
        {
            var card = Catalogue.Require(definition.Id);
            if (card.PowerLevel is { } level)
            {
                Assert.True(definition.Stats.Extra.ContainsKey("powerLevel"), $"{card.Id} lost its level.");
                Assert.Equal(level, definition.Stats.Extra["powerLevel"]);
            }
            else
            {
                Assert.False(definition.Stats.Extra.ContainsKey("powerLevel"), $"{card.Id} gained a level.");
            }
        }
    }

    [Fact]
    public void AnIllegalDeckIsRefusedWhenThePoolIsBuilt()
    {
        // One Mascot copy removed: the only rule this breaks is the deck size, so the message must
        // name 5.1.0.1 and not something the test stumbled into on the way.
        var oneCardShort = VCardStarterDecks.Water()
            .Select(entry => entry.Id == "vcard:aw-004" ? (entry.Id, Count: 1) : entry)
            .ToList();

        var error = Assert.Throws<InvalidOperationException>(
            () => PoolWith(("almost-water", oneCardShort)));

        Assert.Contains("almost-water", error.Message);
        Assert.Contains("5.1.0.1", error.Message);
    }

    [Fact]
    public void AnUnknownCardIdIsRefusedWhenThePoolIsBuiltAndTheMessageNamesIt()
    {
        var bogus = new List<(string Id, int Count)> { ("vcard:zz-999", 50) };

        var error = Assert.Throws<InvalidOperationException>(
            () => PoolWith(("bogus-deck", bogus)));

        Assert.Contains("vcard:zz-999", error.Message);
        Assert.Contains("bogus-deck", error.Message);
    }
}
