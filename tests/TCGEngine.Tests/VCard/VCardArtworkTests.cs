// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Which artwork a card shows: the choice between printings, measured against the shipped catalogue.
/// </summary>
/// <remarks>
/// <para>
/// <b>No network in these tests.</b> The catalogue carries URLs and this module only chooses between
/// them; downloading is the caller's business. A test that fetched a picture would fail when the host
/// is unreachable and pass when it is, which measures the internet rather than the code.
/// </para>
/// <para>
/// <b>The measured facts the assertions rest on.</b> All 2989 printings in the catalogue have an
/// <c>art</c> URL, so "every card resolves one" is a claim about this data version, not a hope - and if
/// a future pull ships a card without art, this test says so instead of a client showing a blank face.
/// </para>
/// </remarks>
public sealed class VCardArtworkTests
{
    private static readonly Lazy<VCardCatalog> LazyCatalogue = new(VCardCatalog.Load);

    private static VCardCatalog Catalogue => LazyCatalogue.Value;

    [Fact]
    public void EveryCardInTheShippedCatalogueResolvesAnArtworkUrl()
    {
        var urls = VCardArtwork.Urls(Catalogue);

        // 972 cards, every one with a face. A number, so a shrinking catalogue is visible.
        Assert.Equal(972, urls.Count);
        Assert.Equal(Catalogue.Count, urls.Count);
    }

    [Fact]
    public void EveryUrlIsAbsoluteHttpsAndPointsAtTheSourcesCdn()
    {
        // The two hosts the source actually uses. A third one appearing is worth a look, not a silent
        // pass: an artwork URL that moved would break every client at once.
        string[] hosts = ["gamersupps.s3.us-east-2.amazonaws.com", "cdn.gamersupps.gg"];

        foreach (var (cardId, url) in VCardArtwork.Urls(Catalogue))
        {
            Assert.StartsWith("https://", url);

            var host = new Uri(url).Host;
            Assert.True(hosts.Contains(host), $"{cardId} points at an unexpected host: {host}");

            var extension = Path.GetExtension(new Uri(url).AbsolutePath).ToLowerInvariant();
            Assert.True(extension is ".png" or ".jpeg", $"{cardId} has an unexpected extension: {extension}");
        }
    }

    [Fact]
    public void APlayablePrintingIsPreferredOverACollectorOnlyOne()
    {
        // A god rare is prettier and unplayable. The face of a card a player can deck must be the one
        // they can actually hold, so the playable printing wins even when it is listed second.
        var collector = new VCardPrinting("unlimited", "GOD_RARE", "https://cdn.gamersupps.gg/collector.png", false, true);
        var playable = new VCardPrinting("unlimited", "COMMON", "https://cdn.gamersupps.gg/playable.png", true, true);

        var card = Catalogue.Require("vcard:rs-001") with { Printings = [collector, playable] };

        Assert.Equal("https://cdn.gamersupps.gg/playable.png", VCardArtwork.UrlFor(card));
    }

    [Fact]
    public void ACollectorPrintingIsStillUsedWhenNothingPlayableHasArt()
    {
        var collector = new VCardPrinting("unlimited", "BOX_TOPPER", "https://cdn.gamersupps.gg/only.png", false, true);

        var card = Catalogue.Require("vcard:rs-001") with { Printings = [collector] };

        // Better a picture of the card than a blank face: the preference is an order, not a filter.
        Assert.Equal("https://cdn.gamersupps.gg/only.png", VCardArtwork.UrlFor(card));
    }

    [Fact]
    public void ACardWithoutArtworkResolvesNothingInsteadOfAnEmptyString()
    {
        var bare = new VCardPrinting("unlimited", "PROMO", null, true, true);
        var card = Catalogue.Require("vcard:rs-001") with { Printings = [bare] };

        Assert.Null(VCardArtwork.UrlFor(card));
    }

    [Fact]
    public void TheChosenFaceOfARealCardIsItsPlayableUnlimitedPrinting()
    {
        // Monarch is a plain card with both editions; the unlimited one is the stable face.
        var face = VCardArtwork.FaceFor(Catalogue.Require("vcard:rs-001"));

        Assert.NotNull(face);
        Assert.True(face!.Playable);
        Assert.Equal("unlimited", face.Edition);
        Assert.EndsWith("/Monarch.png", face.Art);
    }
}
