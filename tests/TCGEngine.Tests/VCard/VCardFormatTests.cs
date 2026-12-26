// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// What a VCard match is played with, checked against the printed rulebook.
/// </summary>
/// <remarks>
/// These are the numbers the rulebook fixes and a validator must not quietly relax: 50 cards, seven
/// in the opening hand, one Active and four Backstage Spots, six turns per round, three points to
/// win, at most two Elements, at least one PL8, three copies (two for Mascots). Each assertion cites
/// the paragraph it comes from, so a future edit that changes a number has to argue with the rule
/// rather than with a comment.
/// </remarks>
public sealed class VCardFormatTests
{
    [Fact]
    public void StandardCarriesEveryPrintedNumber()
    {
        var format = VCardFormat.Standard;

        Assert.Equal(50, format.DeckSize);                  // 5.1.0.1 "exactly 50 cards"
        Assert.Equal(7, format.StartingHandSize);           // 6.1.1.4a default starting hand size
        Assert.Equal(1, format.ActiveSlots);                // 3.1.2.1 one Active Spot
        Assert.Equal(4, format.BackstageSlots);             // 3.1.3.1 four Backstage Spots
        Assert.Equal(6, format.TurnsPerRound);              // 7.1.0.1 / 8.2.12.2 six turns
        Assert.Equal(3, format.PointsToWin);                // 2.1.0.1 reach 3 points
        Assert.Equal(2, format.MaxElementsPerDeck);         // 5.1.1.1 up to 2 unique Elements
        Assert.Equal(1, format.MinimumPowerLevel8Count);    // 5.1.0.2 at least one PL8 VTuber
        Assert.True(format.MulliganUntilPowerLevel8);       // 6.1.1.4b redraw until a PL8 is held
        Assert.Equal(3, format.MaxCopies);                  // 5.1.1.3 three copies of a VT/Support/World
        Assert.Equal(2, format.MaxMascotCopies);            // 5.1.1.4 two copies of a Mascot
    }

    [Fact]
    public void MascotsAreTheOnlyKindWithAForeignCopyLimit()
    {
        var format = VCardFormat.Standard;

        Assert.Equal(2, format.MaxCopiesFor(VCardCardKind.Mascot));
        Assert.Equal(3, format.MaxCopiesFor(VCardCardKind.Vt));
        Assert.Equal(3, format.MaxCopiesFor(VCardCardKind.Support));
        Assert.Equal(3, format.MaxCopiesFor(VCardCardKind.World));
    }

    [Theory]
    [InlineData("vcard-standard", "vcard-standard")]
    [InlineData("VCard-Standard", "vcard-standard")]
    [InlineData("  VCARD-QUICK  ", "vcard-quick")]
    [InlineData("vcard-marathon", "vcard-marathon")]
    public void ByNameResolvesNamesIgnoringCaseAndSurroundingSpace(string asked, string expected)
    {
        var format = VCardFormat.ByName(asked);

        Assert.NotNull(format);
        Assert.Equal(expected, format.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("commander")]
    // The unqualified names VCard first published: another game owns "standard", and a VCard that still
    // answered to it would claim another game's rooms.
    [InlineData("standard")]
    [InlineData("quick")]
    [InlineData("marathon")]
    public void UnknownFormatIsNullRatherThanASilentFallback(string? name)
    {
        // Playing a different game than the one a lobby asked for is the worst available way to
        // report a typo, so the module refuses to guess.
        Assert.Null(VCardFormat.ByName(name));
    }

    [Fact]
    public void ThePointVariantsDifferFromStandardInNothingButThePoints()
    {
        // A "quick" format that also shrank the deck or the board would be a different game wearing
        // a familiar name, and two replays would look identical while being different.
        foreach (var variant in new[] { VCardFormat.Quick, VCardFormat.Marathon })
        {
            Assert.Equal(VCardFormat.Standard.DeckSize, variant.DeckSize);
            Assert.Equal(VCardFormat.Standard.StartingHandSize, variant.StartingHandSize);
            Assert.Equal(VCardFormat.Standard.ActiveSlots, variant.ActiveSlots);
            Assert.Equal(VCardFormat.Standard.BackstageSlots, variant.BackstageSlots);
            Assert.Equal(VCardFormat.Standard.TurnsPerRound, variant.TurnsPerRound);
            Assert.Equal(VCardFormat.Standard.MaxElementsPerDeck, variant.MaxElementsPerDeck);
            Assert.Equal(VCardFormat.Standard.MinimumPowerLevel8Count, variant.MinimumPowerLevel8Count);
            Assert.Equal(VCardFormat.Standard.MaxCopies, variant.MaxCopies);
            Assert.Equal(VCardFormat.Standard.MaxMascotCopies, variant.MaxMascotCopies);
            Assert.NotEqual(VCardFormat.Standard.PointsToWin, variant.PointsToWin);
        }

        Assert.Equal(1, VCardFormat.Quick.PointsToWin);
        Assert.Equal(5, VCardFormat.Marathon.PointsToWin);
    }

    [Fact]
    public void EveryOfferedFormatHasAUniqueNameAndANonEmptyLabel()
    {
        var names = VCardFormat.All.Select(f => f.Name).ToList();

        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(VCardFormat.All, f => Assert.False(string.IsNullOrWhiteSpace(f.DisplayName)));
        Assert.Contains(VCardFormat.Standard, VCardFormat.All);
    }
}
