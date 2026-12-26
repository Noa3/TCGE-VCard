// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The embedded VCard catalogue: what it must contain, and what it must refuse.
/// </summary>
/// <remarks>
/// <para>
/// Two kinds of test live here. The first kind checks the shipped data's invariants — the things a
/// rules module needs in order to play and that a bad re-import would break silently. The second
/// kind feeds <see cref="VCardCatalog.Parse"/> deliberately broken documents and asserts that each
/// one is refused. Refusing loudly is the whole contract: a Mascot with a power level, or a VT
/// without one, would surface at the table as a card that cannot be reasoned about.
/// </para>
/// <para>
/// <b>Counts are pinned on purpose.</b> <see cref="TheShippedCatalogueMatchesItsDataVersion"/> names
/// the <c>dataVersion</c> it was written against, so a catalogue that loses cards without a new
/// version fails here instead of shrinking quietly.
/// </para>
/// </remarks>
public sealed class VCardCatalogTests
{
    // Lazy rather than a static field initialized inline: a data error then surfaces as the
    // InvalidDataException that names the card, on each test, instead of one
    // TypeInitializationException that turns every test in the class red and hides the cause.
    private static readonly Lazy<VCardCatalog> LazyCatalogue = new(VCardCatalog.Load);

    private static VCardCatalog Catalogue => LazyCatalogue.Value;

    [Fact]
    public void TheShippedCatalogueMatchesItsDataVersion()
    {
        // Pinned to vcard-ffe98de25d2e (2026-12-05). Updating this hash is part of reviewing a
        // corpus pull, not a way to silence a red test: a re-pull that changes the data must change
        // the version, and a version that changes without a review is exactly what this catches.
        Assert.Equal("vcard-ffe98de25d2e", Catalogue.DataVersion);
        Assert.Equal(972, Catalogue.Count);
        Assert.Equal(47, Catalogue.UnattachedPrintings.Count);
        Assert.Equal("vcard-rules-2026-01-15", Catalogue.RulesVersion);
        Assert.False(string.IsNullOrWhiteSpace(Catalogue.SourceFetchDate));
    }

    [Fact]
    public void EverySetOfThePinnedSnapshotIsPresent()
    {
        Assert.Equal(190, Catalogue.BySet("RS").Count);
        Assert.Equal(250, Catalogue.BySet("AW").Count);
        Assert.Equal(271, Catalogue.BySet("DC").Count);
        Assert.Equal(261, Catalogue.BySet("FP").Count);
    }

    [Fact]
    public void IdsAreUniqueAndEveryCardIsFindableByItsOwnId()
    {
        var ids = Catalogue.Cards.Select(c => c.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.All(Catalogue.Cards, c => Assert.Same(c, Catalogue.Find(c.Id)));
        Assert.All(Catalogue.Cards, c => Assert.False(string.IsNullOrWhiteSpace(c.Id)));
        Assert.All(Catalogue.Cards, c => Assert.False(string.IsNullOrWhiteSpace(c.Name)));
    }

    [Fact]
    public void AVtCarriesAPrintedPowerLevelAndTheOtherKindsCarryNone()
    {
        foreach (var card in Catalogue.Cards)
        {
            if (card.Kind == VCardCardKind.Vt)
                Assert.Contains(card.PowerLevel, new int?[] { 8, 9, 10 });
            else
                Assert.Null(card.PowerLevel);
        }
    }

    [Fact]
    public void EveryCardHasAPrintingWithAnArtUrlAndAPlayableOne()
    {
        foreach (var card in Catalogue.Cards)
        {
            Assert.NotEmpty(card.Printings);
            Assert.Contains(card.Printings, p => Uri.TryCreate(p.Art, UriKind.Absolute, out var uri)
                                                 && uri.Scheme == Uri.UriSchemeHttps);
            Assert.True(card.Playable, $"'{card.Id}' has no playable printing.");
            Assert.Contains(card.Printings, p => p.Playable);
        }
    }

    [Fact]
    public void TheCanonicalPrintingPrefersTheUnlimitedEdition()
    {
        var withBoth = Catalogue.Cards.First(c => c.Printings.Any(p => p.Edition == "unlimited")
                                                  && c.Printings.Any(p => p.Edition == "firstEdition"));

        Assert.Equal("unlimited", withBoth.CanonicalPrinting.Edition);

        // And a card that only shipped as a first edition still resolves to something.
        var onlyFirst = Catalogue.Cards.FirstOrDefault(c => c.Printings.All(p => p.Edition == "firstEdition"));
        if (onlyFirst is not null)
            Assert.Equal("firstEdition", onlyFirst.CanonicalPrinting.Edition);
    }

    [Fact]
    public void OnlyRuleTextIsMarkedAsRuleAndItIsAlwaysPresent()
    {
        foreach (var card in Catalogue.Cards)
        {
            if (card.TextKind == VCardTextKind.Rule)
                Assert.False(string.IsNullOrWhiteSpace(card.Text), $"'{card.Id}' claims Rule text but has none.");
            if (card.Text is null)
                Assert.Equal(VCardTextKind.None, card.TextKind);
        }
    }

    [Fact]
    public void EvolutionLinksStayInsideTheirSetAndGoUpward()
    {
        var byId = Catalogue.Cards.ToDictionary(c => c.Id, StringComparer.Ordinal);
        var linked = Catalogue.Cards.Where(c => c.EvolvesFrom is not null).ToList();

        Assert.NotEmpty(linked);
        foreach (var card in linked)
        {
            var stage = byId[card.EvolvesFrom!];
            Assert.Equal(card.SetCode, stage.SetCode);
            Assert.True((stage.PowerLevel ?? 0) < (card.PowerLevel ?? 0));
        }
    }

    [Fact]
    public void APl8VtNeverEvolvesFromAnything()
    {
        Assert.All(Catalogue.Cards.Where(c => c.Kind == VCardCardKind.Vt && c.PowerLevel == 8),
            c => Assert.Null(c.EvolvesFrom));
    }

    [Fact]
    public void RequireNamesTheMissingIdInsteadOfReturningNull()
    {
        Assert.Throws<KeyNotFoundException>(() => Catalogue.Require("vcard:does-not-exist"));
        Assert.NotNull(Catalogue.Require(Catalogue.Cards[0].Id));
    }

    // ---- refusals: the loader must not accept a document that contradicts itself ----

    [Theory]
    [InlineData("""{"dataVersion":"vcard-x","rulesVersion":"r","cards":[]}""")]
    [InlineData("""{"dataVersion":"","rulesVersion":"r","cards":[{"id":"a","kind":"Vt","textKind":"None","powerLevel":8,"playable":true,"printings":[{"edition":"unlimited","rarity":"UNCOMMON","art":"https://x/a.png","playable":true,"collectible":true}]}]}""")]
    [InlineData("""{"dataVersion":"vcard-x","rulesVersion":"","cards":[{"id":"a","kind":"Vt","textKind":"None","powerLevel":8,"playable":true,"printings":[{"edition":"unlimited","rarity":"UNCOMMON","art":"https://x/a.png","playable":true,"collectible":true}]}]}""")]
    [InlineData("""{"dataVersion":"vcard-x","rulesVersion":"r","cards":[{"id":"a","kind":"Slime","textKind":"None","powerLevel":8,"playable":true,"printings":[{"edition":"unlimited","rarity":"UNCOMMON","art":"https://x/a.png","playable":true,"collectible":true}]}]}""")]
    [InlineData("""{"dataVersion":"vcard-x","rulesVersion":"r","cards":[{"id":"a","kind":"Mascot","textKind":"None","powerLevel":9,"playable":true,"printings":[{"edition":"unlimited","rarity":"MASCOT","art":"https://x/a.png","playable":true,"collectible":true}]}]}""")]
    [InlineData("""{"dataVersion":"vcard-x","rulesVersion":"r","cards":[{"id":"a","kind":"Vt","textKind":"None","powerLevel":11,"playable":true,"printings":[{"edition":"unlimited","rarity":"UNCOMMON","art":"https://x/a.png","playable":true,"collectible":true}]}]}""")]
    [InlineData("""{"dataVersion":"vcard-x","rulesVersion":"r","cards":[{"id":"a","kind":"Vt","textKind":"Rule","text":"Snap: draw 1.","powerLevel":8,"playable":true,"printings":[{"edition":"unlimited","rarity":"UNCOMMON","art":"https://x/a.png","playable":true,"collectible":true}]},{"id":"a","kind":"Vt","textKind":"None","powerLevel":8,"playable":true,"printings":[{"edition":"unlimited","rarity":"UNCOMMON","art":"https://x/a.png","playable":true,"collectible":true}]}]}""")]
    [InlineData("""{"dataVersion":"vcard-x","rulesVersion":"r","cards":[{"id":"a","kind":"Vt","textKind":"Rule","powerLevel":8,"playable":true,"printings":[{"edition":"unlimited","rarity":"UNCOMMON","art":"https://x/a.png","playable":true,"collectible":true}]}]}""")]
    [InlineData("""{"dataVersion":"vcard-x","rulesVersion":"r","cards":[{"id":"a","kind":"Vt","textKind":"None","powerLevel":8,"playable":true,"printings":[]}]}""")]
    [InlineData("""{"dataVersion":"vcard-x","rulesVersion":"r","cards":[{"id":"a","kind":"Vt","textKind":"None","powerLevel":9,"evolvesFrom":"missing","playable":true,"printings":[{"edition":"unlimited","rarity":"RARE","art":"https://x/a.png","playable":true,"collectible":true}]}]}""")]
    [InlineData("""not json at all""")]
    public void ContradictoryOrUnreadableDocumentsAreRefused(string json)
    {
        Assert.Throws<InvalidDataException>(() => VCardCatalog.Parse(json));
    }

    [Fact]
    public void AnEvolutionAcrossSetsIsRefused()
    {
        const string json = """
        {"dataVersion":"vcard-x","rulesVersion":"r","cards":[
          {"id":"a","kind":"Vt","textKind":"None","setCode":"RS","powerLevel":8,"playable":true,
           "printings":[{"edition":"unlimited","rarity":"UNCOMMON","art":"https://x/a.png","playable":true,"collectible":true}]},
          {"id":"b","kind":"Vt","textKind":"None","setCode":"AW","powerLevel":9,"evolvesFrom":"a","playable":true,
           "printings":[{"edition":"unlimited","rarity":"RARE","art":"https://x/b.png","playable":true,"collectible":true}]}]}
        """;

        Assert.Throws<InvalidDataException>(() => VCardCatalog.Parse(json));
    }
}
