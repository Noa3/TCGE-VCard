// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The deck validator: one legal deck, and one deliberately broken deck per rule.
/// </summary>
/// <remarks>
/// <para>
/// <b>Broken decks are built by editing the pinned list, never by index arithmetic on the expanded
/// one.</b> A deck holds three copies of an identity, and <see cref="VCardCatalog.Require"/> hands out
/// the same instance each time - so <c>IndexOf</c> on two copies finds the same slot, and
/// <c>RemoveAt(Count - 2)</c> silently removes a different card than intended. Both mistakes produce
/// a deck that is legal for the wrong reason and a test that asserts nothing. Editing
/// (id, copies) pairs keeps every change explicit and countable.
/// </para>
/// <para>
/// <b>Each refusal test checks the paragraph number in the message.</b> "Illegal" is not an answer a
/// player can act on, and a test that only asserts "not null" would pass while the validator refused
/// for an unrelated reason.
/// </para>
/// <para>
/// <b>Supports carry no element in the catalogue.</b> Not an accident: rule 5.1.1.1 counts "Mascots,
/// VT's, and Worlds" towards the two-element limit and does not mention Supports, and rule 5.1.1.2
/// exempts Neutral cards. The legal deck therefore proves the exemption by holding twelve Support
/// cards and still reporting exactly one element.
/// </para>
/// </remarks>
public sealed class VCardDeckValidatorTests
{
    private static readonly Lazy<VCardCatalog> LazyCatalogue = new(VCardCatalog.Load);

    private static VCardCatalog Catalogue => LazyCatalogue.Value;

    /// <summary>
    /// The pinned legal deck: twelve Water PL8 VTubers at three copies (36), four Supports at three
    /// (12), one Water Mascot at two (2) - fifty cards, one element, a PL8 present.
    /// </summary>
    /// <remarks>
    /// Pinned by id rather than derived at runtime: a deck built by querying the catalogue would move
    /// with every data pull, and a validator test whose input moves reports on the data instead of on
    /// the validator.
    /// </remarks>
    private static readonly (string Id, int Count)[] LegalDeckList =
    [
        ("vcard:aw-001", 3), // CottontailVA · Vt PL8 · Water
        ("vcard:aw-005", 3), // CyYu (Shark Mode) · Vt PL8 · Water
        ("vcard:aw-009", 3), // Fream · Vt PL8 · Water
        ("vcard:aw-013", 3), // Captain Hannah · Vt PL8 · Water
        ("vcard:aw-017", 3), // Laimu · Vt PL8 · Water
        ("vcard:aw-021", 3), // Poseidon · Vt PL8 · Water
        ("vcard:aw-025", 3), // Rainhoe · Vt PL8 · Water
        ("vcard:aw-029", 3), // Spite · Vt PL8 · Water
        ("vcard:aw-033", 3), // Yenko · Vt PL8 · Water
        ("vcard:aw-037", 3), // Akumi · Vt PL8 · Water
        ("vcard:aw-041", 3), // Yuzu, Lady of the Lake · Vt PL8 · Water
        ("vcard:dc-001", 3), // Aquwa · Vt PL8 · Water
        ("vcard:aw-228", 3), // Press Your Luck · Support
        ("vcard:aw-229", 3), // Pyro Baddie · Support
        ("vcard:aw-230", 3), // Bibimbap · Support
        ("vcard:aw-231", 3), // Brick by Brick · Support
        ("vcard:aw-004", 2), // Fluffer · Mascot · Water
    ];

    private static List<(string Id, int Count)> DeckList() => [.. LegalDeckList];

    private static void Replace(List<(string Id, int Count)> list, string id, (string Id, int Count) replacement)
    {
        var index = list.FindIndex(entry => entry.Id == id);
        Assert.True(index >= 0, $"'{id}' is not part of the pinned deck - the fixture and the test disagree.");
        list[index] = replacement;
    }

    private static List<VCardCard> Expand(IEnumerable<(string Id, int Count)> list)
    {
        var deck = new List<VCardCard>();
        foreach (var (id, count) in list)
        {
            var card = Catalogue.Require(id);
            for (var copy = 0; copy < count; copy++)
                deck.Add(card);
        }
        return deck;
    }

    private static List<VCardCard> LegalDeck() => Expand(LegalDeckList);

    [Fact]
    public void ThePinnedDeckIsLegalAndHasTheShapeItsCommentsClaim()
    {
        var deck = LegalDeck();

        // Guard the fixture itself. If the pinned ids stopped adding up, every refusal test below
        // would be testing a deck that was already illegal for a different reason.
        Assert.Equal(50, deck.Count);
        Assert.Equal(12, deck.Count(c => c.Kind == VCardCardKind.Support));
        Assert.Equal(36, deck.Count(c => c.Kind == VCardCardKind.Vt && c.PowerLevel == 8));
        Assert.Equal(2, deck.Count(c => c.Kind == VCardCardKind.Mascot));

        Assert.Null(VCardDeckValidator.Validate(VCardFormat.Standard, deck));
        Assert.True(VCardDeckValidator.IsLegal(VCardFormat.Standard, deck));
    }

    [Fact]
    public void SupportsCarryNoElementAndSoDoNotSpendTheElementLimit()
    {
        var deck = LegalDeck();

        Assert.All(deck.Where(c => c.Kind == VCardCardKind.Support), card => Assert.Null(card.Element));

        var elements = deck.Select(c => c.Element).Where(e => e is not null).Distinct().ToArray();
        Assert.Single(elements);
        Assert.Equal("Water", elements[0]);
    }

    [Fact]
    public void OneCardTooFewIsRefusedByRuleFiveOneZeroOne()
    {
        var list = DeckList();
        Replace(list, "vcard:aw-004", ("vcard:aw-004", 1)); // mascot 2 -> 1

        var refusal = VCardDeckValidator.Validate(VCardFormat.Standard, Expand(list));

        Assert.NotNull(refusal);
        Assert.Contains("5.1.0.1", refusal);
        Assert.Contains("49", refusal);
    }

    [Fact]
    public void OneCardTooManyIsRefusedByRuleFiveOneZeroOne()
    {
        // The count check runs before the copy check, so this stays a statement about the size even
        // though the extra copy would also breach 5.1.1.3.
        var list = DeckList();
        Replace(list, "vcard:aw-004", ("vcard:aw-004", 3));

        var refusal = VCardDeckValidator.Validate(VCardFormat.Standard, Expand(list));

        Assert.NotNull(refusal);
        Assert.Contains("5.1.0.1", refusal);
        Assert.Contains("51", refusal);
    }

    [Fact]
    public void ADeckWithoutAPowerLevel8VtIsRefusedByRuleFiveOneZeroTwo()
    {
        // Demote every PL8 body to PL9 with a copy of the record: element, copies and playability are
        // inherited, so the only rule left broken is 5.1.0.2. Querying the catalogue for "playable
        // PL9 Water VTubers" would instead depend on how many of those exist - and if one were
        // unplayable, the playability check would fire first and answer a different question.
        var deck = LegalDeck()
            .Select(card => card.Kind == VCardCardKind.Vt && card.PowerLevel == 8
                ? card with { PowerLevel = 9 }
                : card)
            .ToList();

        Assert.Equal(50, deck.Count);
        Assert.DoesNotContain(deck, card => card.Kind == VCardCardKind.Vt && card.PowerLevel == 8);

        var refusal = VCardDeckValidator.Validate(VCardFormat.Standard, deck);

        Assert.NotNull(refusal);
        Assert.Contains("5.1.0.2", refusal);
    }

    [Fact]
    public void AThirdElementIsRefusedByRuleFiveOneOneOne()
    {
        // Two identities swapped for a Fire and a Grass body: fifty cards, copies unchanged, a PL8
        // still present - so the element limit is the only rule this breaks.
        var list = DeckList();
        Replace(list, "vcard:aw-001", ("vcard:aw-129", 3)); // Campfire Buffpup · Vt PL8 · Fire
        Replace(list, "vcard:aw-005", ("vcard:aw-085", 3)); // Spring Bao · Vt PL8 · Grass

        var deck = Expand(list);
        Assert.Equal(50, deck.Count);

        var refusal = VCardDeckValidator.Validate(VCardFormat.Standard, deck);

        Assert.NotNull(refusal);
        Assert.Contains("5.1.1.1", refusal);
        Assert.Contains("Fire", refusal);
        Assert.Contains("Grass", refusal);
    }

    [Fact]
    public void ANeutralWorldDoesNotSpendTheElementLimitByRuleFiveOneOneTwo()
    {
        // The workshop engineer's measured case: a Water deck with one Fire VTuber and the Neutral World Grand
        // Quarter. Two Elements (Water, Fire) and a Neutral card: legal, because 5.1.1.2 exempts Neutral cards.
        var list = DeckList();
        Replace(list, "vcard:aw-001", ("vcard:aw-129", 3)); // Campfire Buffpup · Vt PL8 · Fire
        Replace(list, "vcard:aw-005", ("vcard:aw-005", 2));
        list.Add(("vcard:aw-223", 1));                      // Grand Quarter · World · Neutral

        var deck = Expand(list);
        Assert.Equal(50, deck.Count);
        Assert.Equal("Neutral", Catalogue.Require("vcard:aw-223").Element);

        Assert.Null(VCardDeckValidator.Validate(VCardFormat.Standard, deck));
        Assert.Equal(["Fire", "Water"], VCardDeckValidator.CountedElements(deck).Order());
    }

    [Fact]
    public void ANeutralWorldDoesNotRescueAThirdRealElementAndIsNotListedInTheRefusal()
    {
        var list = DeckList();
        Replace(list, "vcard:aw-001", ("vcard:aw-129", 3)); // Fire
        Replace(list, "vcard:aw-005", ("vcard:aw-085", 2)); // Spring Bao · Vt PL8 · Grass
        list.Add(("vcard:aw-223", 1));                      // Grand Quarter · Neutral

        var refusal = VCardDeckValidator.Validate(VCardFormat.Standard, Expand(list));

        Assert.NotNull(refusal);
        Assert.Contains("5.1.1.1", refusal);
        Assert.Contains("3 Elements", refusal);
        Assert.DoesNotContain("Neutral", refusal);
    }

    [Fact]
    public void AFourthCopyOfAVtIsRefusedByRuleFiveOneOneThree()
    {
        var list = DeckList();
        Replace(list, "vcard:aw-001", ("vcard:aw-001", 4));
        Replace(list, "vcard:aw-013", ("vcard:aw-013", 2)); // keep the count at fifty

        var refusal = VCardDeckValidator.Validate(VCardFormat.Standard, Expand(list));

        Assert.NotNull(refusal);
        Assert.Contains("5.1.1.3", refusal);
        Assert.Contains("4 times", refusal);
    }

    [Fact]
    public void AThirdCopyOfAMascotIsRefusedByRuleFiveOneOneFour()
    {
        var list = DeckList();
        Replace(list, "vcard:aw-004", ("vcard:aw-004", 3)); // mascot 2 -> 3
        Replace(list, "vcard:aw-013", ("vcard:aw-013", 2)); // keep the count at fifty

        var refusal = VCardDeckValidator.Validate(VCardFormat.Standard, Expand(list));

        Assert.NotNull(refusal);
        Assert.Contains("5.1.1.4", refusal);
        Assert.Contains("3 times", refusal);
    }

    [Fact]
    public void ADeckOfAnUnplayablePrintingIsRefused()
    {
        // Every shipped identity has at least one playable printing, so this state is not expressible
        // from the catalogue: the check exists for a future import that breaks that promise, and a
        // hand-built card proves the validator answers instead of trusting the data.
        var deck = LegalDeck();
        deck[0] = deck[0] with { Playable = false };

        var refusal = VCardDeckValidator.Validate(VCardFormat.Standard, deck);

        Assert.NotNull(refusal);
        Assert.Contains("no playable printing", refusal);
    }
}
