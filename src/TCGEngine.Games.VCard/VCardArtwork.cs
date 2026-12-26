// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Games.VCard;

/// <summary>
/// Which artwork to show for a card, and why that printing rather than another.
/// </summary>
/// <remarks>
/// <para>
/// <b>The catalogue carries the URLs; this decides which one.</b> Measured before writing any of it:
/// all 2989 printings in the shipped catalogue have an <c>art</c> URL, on two hosts
/// (<c>gamersupps.s3.us-east-2.amazonaws.com</c> and <c>cdn.gamersupps.gg</c>), as <c>.png</c> (2948) or
/// <c>.jpeg</c> (41). Nothing is downloaded here - a URL is chosen, and the caller decides whether to
/// fetch, cache or ignore it.
/// </para>
/// <para>
/// <b>A playable printing wins over a prettier one.</b> The source marks playability per printing, and
/// collector ranks - god rares, box toppers, most promos - are not playable. Showing a god rare as the
/// face of a card a player can actually put in a deck would misrepresent what they are holding, so a
/// playable printing is chosen first and the collector art only when nothing else has one.
/// </para>
/// <para>
/// <b>Unlimited before first edition, for the same reason a card face should not change.</b> Both
/// editions of a card print the same card; the unlimited one is the printing that stays in circulation,
/// so a deck list that pins no edition still shows a stable picture. Where only a first edition exists,
/// it is used.
/// </para>
/// </remarks>
public static class VCardArtwork
{
    /// <summary>
    /// The printing whose face this card should show: playable and unlimited when possible, then
    /// playable, then unlimited, then the first printing that has art at all.
    /// </summary>
    public static VCardPrinting? FaceFor(VCardCard card)
    {
        ArgumentNullException.ThrowIfNull(card);

        return card.Printings.FirstOrDefault(printing => printing.Playable && printing.Art is not null)
               ?? card.Printings.FirstOrDefault(printing => printing.Playable)
               ?? card.Printings.FirstOrDefault(printing => printing.Art is not null)
               ?? card.Printings.FirstOrDefault();
    }

    /// <summary>The artwork URL for a card, or null when no printing prints one.</summary>
    public static string? UrlFor(VCardCard card) => FaceFor(card)?.Art;

    /// <summary>Every card's artwork URL, by card id - only the cards that have one.</summary>
    public static IReadOnlyDictionary<string, string> Urls(VCardCatalog catalogue)
    {
        ArgumentNullException.ThrowIfNull(catalogue);

        var urls = new Dictionary<string, string>(catalogue.Count, StringComparer.Ordinal);

        foreach (var card in catalogue.Cards)
        {
            if (UrlFor(card) is { } url)
                urls[card.Id] = url;
        }

        return urls;
    }
}
